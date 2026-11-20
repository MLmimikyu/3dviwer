# ■ MOTION SICKNESS

**English** · [한국어](README.ko.md)

**3D Viewer · Windows Control Center**

Adjust a game window's brightness, color, and mouse response. Analyze recorded or imported video to estimate 3D motion sickness risk, then use saved reports to tune your settings.

[Run](#run)　·　[Corrections](#corrections)　·　[Recording](#recording)　·　[Auto-fit](#auto-fit)　·　[Data](#data)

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

Run the following command from the repository root on **Windows x64** with the **.NET 8 SDK**. The first build restores NuGet packages.

```powershell
dotnet run --project .\ControlCenter\ControlCenter.csproj -p:Platform=x64
```

## Corrections

Select a **Target Window (대상 창)** and use **Enable All (전체 ON)** to turn on corrections. Open the **Corrections (통합보정)** tab to adjust each setting individually.

| Correction | Adjustable settings |
| --- | --- |
| Display | Brightness correction strength, brightness threshold, color mode, center marker |
| Mouse | Absolute speed limit, absolute sensitivity, smoothing |

## Recording

Use the **Recording (녹화)** tab to capture the selected window as an MP4. When you stop recording, the app analyzes motion, rotation, shake, and brightness changes and displays a risk timeline. It saves input timestamps and mouse speed samples as JSON next to the video.

## Auto-fit

In **Auto-fit (자동맞춤)**, use **Add Analysis JSON Files (분석 JSON 여러 개 추가)** to combine reports. The app counts each unique result once, even when copies have different filenames, and gives each result equal weight when tuning brightness, color, and mouse settings. Share your current settings as a hex string.

## Data

Use **Analyze Existing Video (기존 영상 분석)** in the **Data (데이터)** tab to analyze a video and save a JSON report. The app reuses the report when the video and input logs at the same path still match and the analysis version is the same. You can also open and save analysis reports and correction settings from this tab.

| File | Location |
| --- | --- |
| Recording MP4, `.inputs.json`, `.mouse-speed.json` | Folder selected when recording |
| Automatically saved analysis reports | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\reports` |
| Current correction settings | `%LOCALAPPDATA%\MotionSicknessDetector\settings\current.json` |

New reports currently use **Normal (보통) · 0** for FOV. When a saved report includes an FOV result, the app reads that value.

## Developer docs (Korean)

[App architecture and analysis workflow](ARCHITECTURE.md) · [Control Center and modules](ControlCenter/README.md) · [Cumulative auto-fit design](ControlCenter/AUTO_FIT_OPTIONS.md)
