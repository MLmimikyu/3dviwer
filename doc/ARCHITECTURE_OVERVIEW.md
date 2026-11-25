# ■ Architecture Overview

[Project home](../README.md) · [User guide](USER_GUIDE.md) · [Detailed architecture](ARCHITECTURE.md)

This document outlines the current code structure as trees. Formulas and analysis algorithms are covered in the [detailed architecture](ARCHITECTURE.md).

## Runtime structure

In the integrated app, every feature runs inside the single `ControlCenter.exe` process. The three feature `MainForm` user controls sit in a hidden panel, and the integrated UI draws everything the user sees. Features exchange values through method calls and C# events.

```text
ControlCenter.exe (.NET 8 WinForms, x64, one process)
├── Integrated UI · ControlCenter.MainForm
│   ├── Target window (대상 창)            passes the chosen window's HWND to every feature
│   ├── Enable All (전체 ON/OFF)           turns display, mouse, and FOV corrections on or off together
│   ├── Tabs
│   │   ├── Corrections (통합보정)          display, mouse, and FOV settings, per-section reset, scrolling
│   │   ├── Recording (녹화)               target window recording controls
│   │   ├── Auto-fit (자동맞춤)             settings from analysis results, HEX import and export
│   │   ├── Data (데이터)                  analyze existing video, open and save analysis and settings JSON
│   │   └── History (기록)                 values at switch-on and settings changed while on
│   ├── Status refresh timer              400 ms
│   ├── Settings history timer            250 ms
│   └── Developer graph                   opened with `, samples every 250 ms, keeps 30 minutes in memory
│
├── Display correction · CalmFilter.MainForm (hidden panel)
│   ├── Scene analysis                    PrintWindow capture every 300 ms → background calculation
│   └── OverlayForm                       transparent window over the target, follows it every 50 ms, blends color every 16 ms
│
├── Mouse correction · MouseSmootherWindows.MainForm (hidden panel)
│   └── MouseSmootherEngine
│       ├── RawMouseInputListener         receives physical mouse movement (Raw Input)
│       └── Output thread                 targets 240 Hz, cancels and replays movement with SendInput
│
├── Recording · WindowRecorder.MainForm (hidden panel)
│   ├── ScreenRecorderLib                 target window → H.264 MP4
│   ├── InputEventMonitor                 keyboard and mouse hooks, speed aggregated per 40 ms
│   └── VideoAnalyzer                     background task, OpenCV motion, rotation, and shake analysis
│
└── Modules\FovCorrection.dll (loaded at startup)
    └── FovModule
        ├── FovView                       settings view placed in the Corrections FOV slot
        └── FovEngine                     16 ms timer
            ├── MotionSensor              low-level mouse hook + movement key state
            └── VignetteOverlay           vignette window drawn with UpdateLayeredWindow
```

The three feature projects also run on their own. Each then shows the same control in its own window and process, and registers its standalone hotkeys (F7 for the display correction, an emergency release key for the mouse correction).

## Projects and references

```text
src/
├── ControlCenter/            executable · integrated app
│   ├── references → CalmFilter, MouseSmootherWindows, WindowRecorder
│   └── includes source → Shared/WindowChoice, WindowChoiceList
├── CalmFilter/               executable · display correction
│   └── includes source → Shared/WindowCatalog, WindowChoice, WindowChoiceList, BrightnessMetrics
├── MouseSmootherWindows/     executable · mouse correction
│   └── includes source → Shared/WindowCatalog, WindowChoice, WindowChoiceList, RawMouseInputListener
├── WindowRecorder/           executable · recording and video analysis
│   ├── packages → ScreenRecorderLib 7.0.1, OpenCvSharp4.Windows 4.13
│   └── includes source → Shared/WindowCatalog, WindowChoice, WindowChoiceList, RawMouseInputListener, BrightnessMetrics
├── FovCorrection/            DLL · FOV module
│   ├── references → ControlCenter (module contracts only, not copied to output)
│   └── after build → copied to Modules/ in the ControlCenter output folder
├── Shared/                   shared source (no project of its own)
│   ├── WindowCatalog.cs          visible top-level windows with a title
│   ├── WindowChoice*.cs          window list items, keeps the selection when the list refreshes
│   ├── RawMouseInputListener.cs  physical relative mouse movement, filters out the app's own input
│   └── BrightnessMetrics.cs      brightness math shared by the display correction and video analysis
├── PrivacyStorage/           profile, consent, and retention code (not connected to any project yet)
└── Run-ControlCenter.cmd     builds FovCorrection → starts the integrated app
```

## Inside the integrated app

```text
ControlCenter/
├── Program.cs                   entry point → Application.Run(new MainForm())
├── MainForm.cs                  creates the controls, passes the target window, Enable All, shutdown
├── MainForm.Layout.cs           tab buttons, Corrections cards and reset buttons, Recording and Data views, wheel scrolling
├── MainForm.Accordion.cs        collapsing and expanding Corrections sections
├── MainForm.Drawer.cs           drawer window that opens below the tabs
├── MainForm.Settings.cs         auto-fit, HEX, settings JSON save and load
├── MainForm.Modules.cs          loads Modules/*.dll, places module views
├── MainForm.History.cs          detects setting changes, History tab
├── MainForm.Developer.cs        developer graph
├── CorrectionSettings.cs        the 7 display and mouse settings: defaults, range checks, auto-fit math, JSON and HEX
├── CorrectionHistory.cs         writes, reads, and deletes history files
└── Modules/
    └── IControlCenterModule.cs  module contracts
        ├── IControlCenterModule            required · Id "fov" → FOV slot, "auto-fit" → slot under Auto-fit
        ├── IControlCenterCorrectionModule  optional · connects to Enable All
        └── IControlCenterMetricsModule     optional · reports setting values to the History tab
```

`FovModule` is the only module today, and it implements all three contracts. No module fills the `auto-fit` slot yet.

## Real-time correction data flow

```text
Target window chosen (HWND)
├──→ Display correction ── PrintWindow capture → brightness and color analysis → tint and opacity → OverlayForm → drawn over the target
├──→ Mouse correction ── physical movement (Raw Input) → sensitivity, speed cap, smoothing → SendInput → target
│                        └── same physical movement ──→ recording input log (RawMouseMoved event)
├──→ Recording ── target window frames → MP4
└──→ FOV module ── mouse speed and movement keys → restriction amount → vignette window → drawn over the target

Corrections sliders
├──→ Display correction  strength, threshold, color mode, reference point      SetIntegratedOptions
├──→ Mouse correction    speed cap, sensitivity, smoothing                     SetMaximumSpeed · SetSensitivity · SetSmoothing
└──→ FOV engine          max restriction, full-effect speed, base vignette, movement keys
                         shared settings object, saved to file on every change
```

In the integrated app, the recorder does not register Raw Input itself; it receives the input the mouse correction already got. Both only accept input from real devices, so movement sent by remote-control or automation tools is not counted.

## From recording to auto-fit

```text
Recording tab · start recording
└── stop recording
    ├── game.mp4 + input timestamps JSON + mouse speed JSON   (folder the user chose)
    └── analysis request
        ├── cache check · key from path, file sizes, modified times, and analysis version
        │   ├── result for the same key exists → read the saved result JSON
        │   └── no result → analyze with VideoAnalyzer
        │       ├── save result JSON → analysis/reports/
        │       └── register cache reference → analysis/cache/
        └── AnalysisForm · risk graph and statistics

Data tab · analyze existing video → same flow, starting at the cache check
Data tab · open analysis JSON → restores AnalysisForm (graph from the JSON alone, playback needs the source video)

Auto-fit tab
├── pick a result from analysis/reports/ or combine several (duplicates counted once)
├── CorrectionSettings.FitTo → brightness threshold, filter strength, color mode, mouse sensitivity, speed cap
└── applied to the Corrections sliders
```

## Settings and history

```text
Settings
├── Display correction (CorrectionSettings)
│   ├── Brightness strength 0–100%           default 55%
│   ├── Brightness threshold 0–255           default 75
│   ├── Color mode                           default Auto balance (자동 균형)
│   └── Center reference point               default shown
├── Mouse correction (CorrectionSettings)
│   ├── Absolute speed cap 50–20,000         default 5,000
│   ├── Absolute sensitivity 10–300%         default 100%
│   └── Smoothing 0–100%                     default 0%
└── FOV correction (FovSettings)
    ├── Max view restriction 0–60%           default 35%
    ├── Full-effect speed 300–6,000 px/s     default 1,800 px/s
    ├── Base vignette 0–30%                  default 0%
    ├── React to movement keys               default on
    └── Monitor size · viewing distance      default 27 in · 60 cm (for the FOV recommendation, not reset)

Ways a setting changes
├── moving a slider
├── Reset button (기본값으로), per section
├── applying auto-fit
├── HEX import                   display and mouse settings only (no FOV)
└── loading settings JSON        display and mouse settings only

How settings persist
├── Display and mouse   start at defaults; saved to and loaded from current.json manually in the Data tab
└── FOV                 saved to fov-settings.json on every change, restored on the next start

Settings history (checked every 250 ms)
├── correction switched on     one line with all of its settings
├── changed while on           once the value rests for 1 s: "old → new (difference)", stamped when the change began
└── not recorded
    ├── values changed while off    they appear in the next switch-on line
    ├── switching a correction off
    ├── values present at app start
    └── the correction amount actually shown on screen
```

## Storage locations

```text
<recording folder chosen by the user>/
├── game.mp4
├── game.mp4.inputs.json
└── game.mp4.mouse-speed.json

%LOCALAPPDATA%/MotionSicknessDetector/
├── fov-settings.json                   FOV settings, saved on every change
├── history/                            settings history (one file per day)
│   └── history-2026-11-26.jsonl
├── analysis/
│   ├── reports/                        analysis results listed by auto-fit
│   │   ├── game.<16-char key>.analysis.json
│   │   └── game.analysis.json          example of a manually saved name
│   └── cache/                          references used when a video is reopened (up to 100)
│       └── <path hash>.analysis.json
└── settings/
    └── current.json                    display and mouse settings, saved manually in the Data tab

%LOCALAPPDATA%/CalmFilter/
└── settings.json                       settings of the standalone display correction

<ControlCenter executable folder>/
├── ControlCenter.exe
└── Modules/
    └── FovCorrection.dll               copied at build time, loaded at startup
```

[Integrated app](../src/ControlCenter/MainForm.cs) · [Module contracts](../src/ControlCenter/Modules/IControlCenterModule.cs) · [Settings](../src/ControlCenter/CorrectionSettings.cs) · [Settings history](guides/CORRECTION_HISTORY.md) · [Launcher](../src/Run-ControlCenter.cmd)
