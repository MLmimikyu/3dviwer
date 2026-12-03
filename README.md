# ■ MOTION SICKNESS

**English** · [한국어](doc/README.ko.md)

**3D Viewer · Windows Control Center**

Adjust a game window's brightness, color, and mouse response. Analyze recorded or imported video to estimate 3D motion sickness risk, then use saved reports to tune your settings.

[Run](#run) · [Corrections](#corrections) · [Recording](#recording) · [Auto-fit](#auto-fit) · [Data](#data) · [Documentation](#documentation)

```mermaid
flowchart LR
    capture["Record or open video"] --> analysis["Local analysis"]
    analysis --> report["JSON report"]
    report --> fit["Auto-fit"]
    classDef panel fill:#1b293f,stroke:#53708f,color:#dfebf9;
    classDef accent fill:#4fe7c2,stroke:#4fe7c2,color:#101b2d;
    class capture,analysis,report panel;
    class fit accent;
    linkStyle default stroke:#53708f,stroke-width:2px;
```

## Run

On **Windows** with the **.NET 8 x64 SDK**, open `src/Run-ControlCenter.cmd`. The script builds and starts Control Center. The first build restores NuGet packages.

```powershell
.\src\Run-ControlCenter.cmd
```

## Corrections

Select a **Target Window (대상 창)** and use **Enable All (전체 켜기)** to turn on corrections. Open the **Corrections (통합보정)** tab to adjust each setting individually.

| Correction | Adjustable settings |
| --- | --- |
| Display | Brightness correction strength, brightness threshold, color mode, center marker |
| Mouse | Absolute speed limit, absolute sensitivity, smoothing |
| FOV | Center enlargement with edge compression, sharpness, and dynamic vignette |

## Recording

Use the **Recording (녹화)** tab to capture the selected window as an MP4. When you stop recording, the app analyzes motion, rotation, shake, and brightness changes and displays a risk timeline. It saves input timestamps and mouse speed samples as JSON next to the video.

## Auto-fit

In **Auto-fit (자동맞춤)**, use **Add Analysis JSON Files (분석 JSON 여러 개 추가)** to combine reports. The app counts each unique result once, even when copies have different filenames. It tunes brightness, color, mouse settings, and the FOV field-size setting when the report contains a reliable FOV estimate. Share your current settings as a hex string.

## Data

Use **Analyze Existing Video (기존 영상 분석)** in the **Data (데이터)** tab to analyze a video and save a JSON report. The app reuses the report when the video and input logs at the same path still match and the analysis version is the same. You can also open and save analysis reports and correction settings from this tab.

| File | Location |
| --- | --- |
| Recording MP4, `.inputs.json`, `.mouse-speed.json` | Folder selected when recording |
| Automatically saved analysis reports | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\reports` |
| Current correction settings | `%LOCALAPPDATA%\MotionSicknessDetector\settings\current.json` |

## Documentation

| Topic | Guide |
| --- | --- |
| Getting started | [Korean README](doc/README.ko.md) · [User guide](doc/USER_GUIDE.md) |
| Control Center | [Integrated UI and modules](doc/guides/CONTROL_CENTER.md) |
| Corrections | [Display](doc/guides/CALM_FILTER.md) · [Mouse](doc/guides/MOUSE_SMOOTHER.md) · [FOV](doc/guides/FOV_CORRECTION.md) |
| Recording and data | [Window Recorder](doc/guides/WINDOW_RECORDER.md) · [Privacy Storage](doc/guides/PRIVACY_STORAGE.md) |
| Design | [Architecture](doc/ARCHITECTURE.md) · [Auto-fit options](doc/AUTO_FIT_OPTIONS.md) · [Calm Filter diagram](doc/calmfilter_architecture.svg) |
| FOV development | [Handoff](doc/FOV_HANDOFF.md) · [Experiment report](doc/FOV_EXPERIMENT_REPORT.md) |
| Requirements | [Calm Filter specification (PDF)](doc/report/Calm_Filter_CSE406.pdf) · [Documentation index](doc/README.md) |

The runnable projects are in [`src/`](src/), and the sample recordings are in [`test-videos/`](test-videos/).
