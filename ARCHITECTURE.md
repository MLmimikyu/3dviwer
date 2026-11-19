# 3dviwer Windows 앱 아키텍처

`ControlCenter`는 .NET 8 WinForms 통합 실행 앱입니다. 화면 보정, 마우스 보정, 녹화 프로젝트를 참조하고, 선택한 Windows 창을 세 기능에 연결합니다. 실행 중에는 Windows의 창·입력 기능을 호출하며, 녹화 이후에는 로컬 디스크의 영상과 JSON으로 분석 결과를 교환합니다. [프로젝트 참조](ControlCenter/ControlCenter.csproj) · [대상 창 연결](ControlCenter/MainForm.cs#L269)

## ControlCenter가 세 기능을 실행하는 방식

`ControlCenter.exe`가 시작되면 `Program.Main → Application.Run(new MainForm())`으로 들어갑니다. `MainForm`은 세 프로젝트의 `MainForm` 클래스가 제공하는 `UserControl`을 `IntegratedMode`로 생성하고, 숨겨진 호스트 패널에 넣습니다. 화면에 보이는 통합 UI의 버튼과 슬라이더가 이 객체의 메서드를 직접 호출합니다. 세 프로젝트를 단독 실행하면 각 프로젝트의 `Program.cs`가 같은 컨트롤을 각자의 창에 띄웁니다. [통합 진입점](ControlCenter/Program.cs) · [통합 컨트롤 생성](ControlCenter/MainForm.cs#L34) · [호스트 연결](ControlCenter/MainForm.cs#L119) · [단독 실행 예시](WindowRecorder/Program.cs)

```mermaid
flowchart TB
    start[ControlCenter.exe 시작] --> host[WinForms MainForm]
    subgraph app ["같은 ControlCenter 프로세스"]
        host --> color[CalmFilter UserControl]
        host --> mouse[MouseSmootherWindows UserControl]
        host --> record[WindowRecorder UserControl]
        mouse --> output[마우스 출력 스레드]
        color --> capture[백그라운드 화면 캡처]
        record --> analyze[백그라운드 영상 분석]
    end
    target["목록에서 고른 외부 창의 HWND"] --> host
    mouse -->|공유 Raw Input| record
```

대상 목록은 Win32 `EnumWindows`로 보이는 제목 있는 최상위 창을 모아서 만듭니다. 목록을 갱신할 때는 가능한 한 기존 `HWND`를 유지합니다. 새 창을 선택하면 통합 `MainForm`이 같은 핸들을 세 컨트롤에 전달합니다. UI 상태는 WinForms 타이머로 갱신합니다. `Modules`의 선택적 DLL도 앱과 같은 프로세스에 로드되어 지정된 인터페이스로 화면을 제공합니다. [창 목록](Shared/WindowCatalog.cs) · [기존 선택 유지](Shared/WindowChoiceList.cs) · [이벤트와 대상 전달](ControlCenter/MainForm.cs#L133) · [로컬 모듈 로더](ControlCenter/MainForm.Modules.cs#L35)

## 이 프로젝트에서 C#을 선택할 이유

현재 코드에서 확인되는 가장 큰 이유는 **독립 실행 가능한 세 기능을 WinForms 통합 UI에 재사용하면서, 필요한 Windows 네이티브 기능까지 같은 앱에서 호출할 수 있다는 점**입니다. 아래 판단은 현재 구현을 근거로 한 기술적 평가입니다. [통합 프로젝트의 참조](ControlCenter/ControlCenter.csproj#L17) · [WinForms 개요](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/overview/)

| 이 프로젝트의 요구 | C#과 .NET으로 구현한 방식 |
| --- | --- |
| 기능을 따로 개발하고 단독 실행 | `CalmFilter`, `MouseSmootherWindows`, `WindowRecorder`가 각각 `.csproj`와 실행 진입점을 가집니다. 통합 앱은 `ProjectReference`로 세 프로젝트를 빌드에 연결합니다. 창 목록, 밝기 계산, Raw Input처럼 함께 쓰는 코드는 필요한 프로젝트가 `Shared`에서 소스로 가져옵니다. [통합 참조](ControlCenter/ControlCenter.csproj#L17) · [공유 소스 연결](WindowRecorder/WindowRecorder.csproj#L17) |
| 통합 UI와 단독 UI에서 같은 기능 실행 | 세 프로젝트의 `UserControl`을 각자의 단독 `Form`에 올리거나 `ControlCenter`가 같은 클래스의 인스턴스를 호스트에 넣습니다. WinForms의 버튼, 이벤트, 타이머, 파일 선택 창을 같은 방식으로 사용합니다. 통합 앱은 메서드 호출과 이벤트로 대상 변경·설정 적용·입력을 전달합니다. [단독 실행의 컨트롤 배치](WindowRecorder/Program.cs) · [통합 호스트](ControlCenter/MainForm.cs#L119) · [WinForms 개요](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/overview/) |
| 창 탐색, 화면 캡처, 물리 입력 처리 | `DllImport`를 통한 **P/Invoke**로 Windows 네이티브 DLL을 호출합니다. 예를 들어 화면 보정은 `PrintWindow`, 마우스 보정은 Raw Input과 `SendInput`을 사용합니다. C#의 이벤트와 상태 관리 코드가 이 호출을 조율합니다. [캡처 호출 선언](CalmFilter/NativeMethods.cs) · [입력 호출 선언](MouseSmootherWindows/NativeMethods.cs) · [P/Invoke](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/pinvoke) |
| 기존 녹화와 영상 라이브러리 활용 | `WindowRecorder`는 ScreenRecorderLib로 대상 창을 녹화하고, OpenCvSharp로 네이티브 OpenCV의 프레임 읽기와 특징점 추적을 사용합니다. C#은 UI, 작업 실행, 점수 계산, 보고서와 캐시 저장을 연결합니다. [패키지 참조](WindowRecorder/WindowRecorder.csproj#L22) · [OpenCvSharp 네이티브 바인딩](https://github.com/shimat/opencvsharp/blob/main/packaging/nuget/README.runtime.md) |

### 네임스페이스, 빌드 경계, 프로세스 경계

| 구분 | 이 저장소에서 하는 역할 |
| --- | --- |
| 디렉터리 | `CalmFilter/`, `MouseSmootherWindows/`, `WindowRecorder/` 등의 소스와 설정 파일을 기능별로 배치합니다. `Shared/`는 여러 프로젝트가 소스를 가져오는 폴더입니다. |
| 네임스페이스 | `CalmFilter.MainForm`과 `WindowRecorder.MainForm`처럼 같은 클래스명을 구분합니다. C#과 C++ 모두 네임스페이스로 이름 범위를 구성할 수 있습니다. [세 컨트롤을 구분하는 코드](ControlCenter/MainForm.cs#L35) · [C++ 네임스페이스](https://learn.microsoft.com/en-us/cpp/cpp/namespaces-cpp) |
| 프로젝트와 어셈블리 | `.csproj`가 어떤 소스를 컴파일하고 어떤 결과물을 참조하는지 정합니다. 통합 앱이 세 기능을 빌드 결과물로 참조하고, 각 프로젝트의 진입점은 단독 실행을 제공합니다. [프로젝트 참조](ControlCenter/ControlCenter.csproj#L17) · [단독 실행 진입점](WindowRecorder/Program.cs) |
| 프로세스 | 통합 실행에서 세 컨트롤은 `ControlCenter.exe`의 프로세스에 함께 있습니다. 직접 호출과 이벤트 공유가 간단해지는 대신, 프로세스 수준의 장애 격리는 없습니다. 개별 실행 파일을 실행하면 각자의 프로세스에서 동작합니다. |

이 프로젝트에 쓰인 일반적인 .NET 빌드에서는 C#이 중간 언어(CIL)와 메타데이터로 컴파일되고 런타임의 JIT가 기계어로 변환합니다. **네이티브 OpenCV와 그 바인딩**은 이 앱이 C++ 코드와 연결되는 대표적인 지점입니다. Windows 앱 UI는 **WinForms**에서 가져옵니다. C++로도 Win32 창과 메시지 루프를 구현할 수 있습니다. 이 저장소에서 C#을 선택할 구체적인 이점은 **WinForms 컨트롤과 .NET 라이브러리를 단독·통합 실행에서 함께 재사용할 수 있다는 점**입니다. [관리 코드 실행 과정](https://learn.microsoft.com/en-us/dotnet/standard/managed-execution-process) · [C++ Win32 창 예제](https://learn.microsoft.com/en-us/windows/win32/learnwin32/creating-a-window)

`4.py`도 GUI와 마우스 제어를 구현한 사례입니다. 현재 저장소의 스크립트는 Tkinter 화면과 macOS Quartz·CoreFoundation을 사용합니다. 이를 Windows 통합 앱으로 이어가려면 창 조회·입력 처리·캡처를 Windows용으로 연결하고, 녹화와 분석 모듈을 별도로 통합해야 합니다. 현재 WinForms와 Win32 호출, `win-x64` 패키지 조합은 Windows x64를 배포 대상으로 삼습니다. [macOS 프로토타입](4.py) · [Windows 타깃과 배포 설정](ControlCenter/ControlCenter.csproj#L3)

## 실행 파일과 데이터가 저장되는 위치

**원본 녹화 영상은 Windows의 `동영상` 폴더에서 시작하는 저장 창에서 사용자가 지정한 경로에 저장됩니다.** 예를 들어 기본 이름으로 저장하면 `동영상\녹화_2026-11-20_14-30-00.mp4`가 됩니다. 녹화와 관련된 입력 JSON 3개는 실제로 저장한 MP4 옆에 붙습니다. 분석 결과와 캐시 참조는 `%LOCALAPPDATA%\MotionSicknessDetector\analysis` 아래의 서로 다른 폴더에 저장됩니다. [영상 저장 위치](WindowRecorder/MainForm.cs#L178) · [입력 기록 경로](WindowRecorder/RecordingSidecars.cs#L19) · [결과 폴더](WindowRecorder/VideoAnalysisFile.cs#L17) · [캐시 폴더](WindowRecorder/VideoAnalysisCache.cs#L15)

| 데이터 | 기본 위치와 파일명 | 경로를 결정하는 곳 |
| --- | --- | --- |
| 원본 창 녹화 | Windows 동영상 폴더(`MyVideos`), `녹화_yyyy-MM-dd_HH-mm-ss.mp4` | 녹화 시작 시 저장 창에서 확정. Windows에서 동영상 폴더를 옮겼다면 그 위치 사용 |
| 입력 시각·마우스 속도·마우스 방향 | `<영상의 전체 경로>.inputs.json`, `.mouse-speed.json`, `.look-input.json` | MP4가 `D:\녹화\게임.mp4`면 `D:\녹화\게임.mp4.inputs.json`과 같은 식으로 생성 |
| 자동 저장 분석 결과 | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\reports\<영상 이름>.<변경 확인 키 앞 16자리>.analysis.json` | 영상과 입력 기록의 상태에 맞춰 앱이 이름 생성. 같은 상태의 유효한 결과는 재사용 |
| 수동 내보내기 분석 결과 | 같은 `reports` 폴더에 `<영상 이름>.analysis.json` 제안 | 내보낼 위치와 파일명은 사용자가 지정 |
| 분석 캐시 | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\cache\<경로 해시 64자리>.analysis.json` | 결과 파일 이름·절대 경로와 변경 확인 키를 기록. 최대 100개 참조 |
| 마우스 속도 그래프 영상 | 원본 영상 폴더, `<영상 이름>_speed-graph.mp4` | 결과창에서 내보낼 때 저장 창으로 위치·파일명 변경 가능 |
| 통합 보정 설정 | `%LOCALAPPDATA%\MotionSicknessDetector\settings\current.json` | 데이터 탭에서 수동 저장. 불러올 때 이 파일을 먼저 확인 |
| 단독 CalmFilter 설정 | `%LOCALAPPDATA%\CalmFilter\settings.json` | 단독 화면 보정 화면에서 저장하고 시작할 때 읽음 |
| 추가 DLL과 빌드 산출물 | 실행 파일 옆 `Modules\*.dll`. 기본 디버그 실행 파일은 `ControlCenter\bin\x64\Debug\net8.0-windows\win-x64\ControlCenter.exe` | 앱 시작 시 DLL 검색. 빌드 설정과 배포 경로에 따라 실행 폴더가 달라짐 |
| 저장소 제공 샘플 | `<저장소>\test-videos\` | 데이터 탭의 테스트 영상 폴더 버튼은 실행 위치의 상위 폴더에서 이 디렉터리 검색 |

[수동 결과 저장](WindowRecorder/MainForm.cs#L358) · [속도 그래프 저장](WindowRecorder/AnalysisForm.cs#L316) · [통합 설정 경로](ControlCenter/MainForm.Settings.cs#L7) · [단독 설정 경로](CalmFilter/MainForm.cs#L322) · [DLL 검색](ControlCenter/MainForm.Modules.cs#L35) · [테스트 영상 폴더](ControlCenter/MainForm.cs#L383)

```text
<사용자가 선택한 녹화 폴더>/
├── 게임.mp4
├── 게임.mp4.inputs.json
├── 게임.mp4.mouse-speed.json
└── 게임.mp4.look-input.json

%LOCALAPPDATA%/MotionSicknessDetector/
├── analysis/
│   ├── reports/                        자동맞춤 목록에 읽히는 분석 결과
│   │   ├── 게임.<키 16자리>.analysis.json
│   │   └── 게임.analysis.json          수동 저장 이름 예시
│   └── cache/                          영상 다시 열 때 사용하는 참조
│       └── <경로 해시>.analysis.json
└── settings/
    └── current.json
```

## 저장소 디렉터리 구조

Git에서 관리하는 소스, 프로젝트 설정, 문서, 테스트 자료입니다. `ControlCenter`가 `CalmFilter`, `MouseSmootherWindows`, `WindowRecorder`의 프로젝트를 참조하고, 각 프로젝트는 필요한 `Shared` 소스를 직접 컴파일합니다.

```text
3dviwer/
├── .gitattributes                          MP4의 Git LFS 추적 규칙
├── .gitignore                              빌드 산출물과 로컬 작업 파일의 Git 제외 규칙
├── ARCHITECTURE.md                         앱 구조와 동작 흐름
├── calmfilter_architecture.svg             프로젝트 초기 설계도
├── 4.py                                    macOS용 마우스 속도 제한 프로토타입
├── ControlCenter/                          통합 실행 앱
│   ├── ControlCenter.csproj                프로젝트 참조와 빌드 설정
│   ├── Program.cs                          통합 앱 실행 진입점
│   ├── MainForm.cs                         대상 창 선택, 공통 상태, 세 기능 연결
│   ├── MainForm.Layout.cs                  데이터·녹화 탭과 공통 UI 구성
│   ├── MainForm.Drawer.cs                  하단 패널 표시와 위치 조정
│   ├── MainForm.Accordion.cs               통합보정 섹션 열기·닫기 및 애니메이션
│   ├── MainForm.Settings.cs                자동맞춤 UI, 설정 JSON과 HEX 읽기·쓰기
│   ├── MainForm.Modules.cs                 선택적 DLL 검색과 UI 연결
│   ├── MainForm.Developer.cs               개발자 그래프 표시와 샘플 수집
│   ├── CorrectionSettings.cs              설정 모델, 자동맞춤 계산과 직렬화
│   ├── DeveloperTelemetry.cs               보정 상태와 이벤트 기록
│   ├── DeveloperGraphForm.cs              보정 상태 시계열 그래프
│   ├── GlassPanel.cs                       통합 화면용 패널 컨트롤
│   ├── Modules/
│   │   └── IControlCenterModule.cs        선택적 모듈의 UI와 보정 제어 인터페이스
│   └── README.md                           통합 앱 실행법과 모듈 연결 방법
├── CalmFilter/                             실시간 화면 보정
│   ├── CalmFilter.csproj                   WinForms 빌드와 공통 소스 참조
│   ├── Program.cs                          단독 실행 진입점
│   ├── MainForm.cs                         보정 UI와 장면에 따른 필터 계산
│   ├── ScreenColorAnalyzer.cs              화면 캡처, 밝기·색상·채도 측정
│   ├── SceneColorInfo.cs                   장면 분석 결과 모델
│   ├── ColorFilterModes.cs                 색상 모드 목록과 RGB 편향 선택
│   ├── OverlayForm.cs                      대상 창 위 색조·불투명도 표시
│   ├── CalmSettings.cs                     화면 보정 설정 모델
│   ├── NativeMethods.cs                    캡처·오버레이용 Win32 호출
│   ├── MouseSpeedMonitor.cs                마우스 훅 기반 속도 측정 코드
│   └── README.md                           화면 보정 사용법
├── MouseSmootherWindows/                   실시간 마우스 보정
│   ├── MouseSmootherWindows.csproj         WinForms 빌드와 공통 소스 참조
│   ├── Program.cs                          단독 실행 진입점
│   ├── MainForm.cs                         대상 창과 속도·부드러움 UI
│   ├── MouseSmootherEngine.cs              이동 상쇄, 감도와 속도 제한, 재출력
│   ├── NativeMethods.cs                    SendInput과 창 확인 등 Win32 호출
│   └── README.md                           마우스 보정 사용법
├── WindowRecorder/                         녹화·영상 분석·결과 저장
│   ├── WindowRecorder.csproj               OpenCV와 ScreenRecorderLib 참조
│   ├── app.manifest                        Windows 실행과 긴 경로 지원 설정
│   ├── Program.cs                          단독 실행 진입점
│   ├── MainForm.cs                         녹화 제어, 분석 요청, 결과창 열기
│   ├── NativeMethods.cs                    단축키 등 Win32 호출
│   ├── InputEventMonitor.cs                녹화 시간축에 맞춘 입력 시각과 마우스 이동 기록
│   ├── RecordingSidecars.cs                녹화 영상 옆 입력 JSON 읽기·쓰기
│   ├── VideoAnalyzer.cs                   OpenCV 프레임 분석과 위험도 계산
│   ├── VideoAnalysis.cs                   영상 샘플·통계·구간 결과 모델
│   ├── VideoAnalysisFile.cs               분석 JSON 읽기·쓰기와 형식 검증
│   ├── VideoAnalysisCache.cs              영상·입력 파일 확인과 로컬 결과 재사용
│   ├── MouseSpeedVideoExporter.cs          마우스 속도 그래프를 영상에 합성
│   ├── AnalysisForm.cs                     위험도 타임라인과 분석 결과 UI
│   └── README.md                           녹화·분석 사용법
├── Shared/                                 여러 프로젝트에서 컴파일하는 공통 소스
│   ├── BrightnessMetrics.cs                 화면·영상의 공통 밝기 계산
│   ├── RawMouseInputListener.cs             Windows Raw Input 상대 이동 수신
│   ├── WindowCatalog.cs                     열린 Windows 창 목록 조회
│   ├── WindowChoice.cs                      창 HWND와 제목 모델
│   └── WindowChoiceList.cs                  창 선택 콤보박스 목록 갱신
├── PrivacyStorage/                         별도 개인정보 관리 코드
│   ├── LocalDataStore.cs                    로컬 데이터와 인덱스 저장
│   ├── MouseSpeedLogger.cs                  마우스 속도 CSV 기록
│   ├── PrivacyManager.cs                    동의, 데이터 삭제, 보관 기간 관리
│   ├── PrivacyModels.cs                     프로필과 동의 등 저장 모델
│   └── README.md                            앱에서 참조하는 방법
└── test-videos/                             로컬 분석 테스트 자료
    ├── 2026-11-19 13-14-00.mp4
    ├── 2026-11-19 13-57-10.mp4
    ├── recording-2026-10-15-13-13-51.mp4
    ├── 녹화_2026-11-15_21-33-18.mp4
    ├── 녹화_2026-11-15_21-33-18.mp4.inputs.json
    ├── 녹화_2026-11-15_21-33-18.mp4.mouse-speed.json
    └── 녹화_2026-11-15_21-33-18_speed-graph.mp4
```

## 창 선택과 실시간 보정

```mermaid
flowchart TB
    subgraph windows ["Windows 데스크톱"]
        target[대상 게임 또는 영상 창]
        input[물리 마우스 입력]
    end

    subgraph process ["ControlCenter.exe 프로세스"]
        host["MainForm · 창 선택과 보정 설정"]
        color["CalmFilter · 화면 캡처와 색상 분석"]
        overlay["OverlayForm · 색조와 불투명도 적용"]
        raw["RawMouseInputListener · 상대 이동 수신"]
        mouse["MouseSmootherEngine · 감도와 속도 상한 적용"]
        recorder["WindowRecorder · 창 녹화와 입력 기록"]
    end

    host -->|대상 HWND와 화면 설정| color
    host -->|대상 HWND와 마우스 설정| mouse
    host -->|대상 HWND와 녹화 제어| recorder
    target -->|PrintWindow 캡처| color
    color -->|색조와 불투명도| overlay
    overlay -->|대상 창 위에 표시| target
    target -->|창 프레임| recorder
    input -->|Raw Input| raw
    raw -->|물리 이동량 dx, dy| mouse
    raw -->|같은 물리 이동량| recorder
    mouse -->|SendInput으로 상쇄 및 재출력| target
```

- **화면 보정**은 약 300ms 간격으로 대상 창을 캡처합니다. 화면 중앙을 축소 샘플링해 밝기, 그림자·하이라이트 비율, 색상과 채도를 구합니다. `CalmFilter.MainForm`이 이 값과 사용자 설정으로 색조·불투명도를 정하면, `OverlayForm`이 대상 창을 따라다니며 표시값을 부드럽게 전환합니다. 마우스 클릭은 오버레이를 통과합니다. [장면 분석](CalmFilter/ScreenColorAnalyzer.cs#L10) · [보정 선택](CalmFilter/MainForm.cs#L200) · [오버레이](CalmFilter/OverlayForm.cs#L40)
- **마우스 보정**은 대상 창이 포그라운드에 있고 보정이 켜졌을 때 작동합니다. 보정 엔진은 이미 전달된 물리 이동을 반대 방향 입력으로 상쇄하고, 감도를 곱한 이동량을 대기열에 넣습니다. 별도 출력 스레드가 240Hz를 목표로 속도 상한과 가속 설정을 적용합니다. 녹화기는 같은 Raw Input에서 물리 이동을 받아 보정 ON/OFF와 별개로 기록합니다. [마우스 보정 엔진](MouseSmootherWindows/MouseSmootherEngine.cs#L137) · [Raw Input 연결](ControlCenter/MainForm.cs#L119)

### 밝기와 색상 계산

화면 보정과 영상 분석은 픽셀 밝기에 같은 **Rec. 601 휘도**를 사용합니다. 96px 너비로 축소한 뒤 가장자리 5%씩을 제외한 중앙 영역을 샘플링합니다. 밝기값을 정렬하고 가장 어두운 값과 밝은 값을 각각 5%씩 제외한 평균을 장면 밝기로 씁니다. 테두리나 일부 하이라이트가 전체 판정에 주는 영향을 줄이는 방식입니다. `RGB(120, 160, 200)`이면 밝기는 약 `152.6`입니다. [공통 밝기 함수](Shared/BrightnessMetrics.cs) · [화면 샘플링](CalmFilter/ScreenColorAnalyzer.cs#L10) · [영상 샘플링](WindowRecorder/VideoAnalyzer.cs#L131)

```text
픽셀 밝기 Y = 0.299R + 0.587G + 0.114B
색 차이 C = max(R,G,B) − min(R,G,B)
픽셀 채도 = C / max(R,G,B)                 실수 나눗셈
그림자 비율 = Y < 55인 픽셀 수 / 전체 수
하이라이트 비율 = Y > 210인 픽셀 수 / 전체 수
```

실시간 보정은 `18 ≤ Y ≤ 238`이고 `C ≥ 12`인 픽셀의 평균 RGB와 평균 채도를 구합니다. `RGB(120, 160, 200)`의 채도는 `0.40`입니다. 각 채널을 8단계로 양자화한 뒤 가장 많이 나온 버킷의 RGB 평균을 대표색으로 쓰고, 그 버킷의 픽셀 비율을 신뢰도로 표시합니다. 영상 분석에서 자동맞춤에 전달하는 RGB는 영상 프레임을 축소한 뒤 계산한 채널별 평균입니다. [화면 색상 통계](CalmFilter/ScreenColorAnalyzer.cs#L41) · [영상 채널 평균](WindowRecorder/VideoAnalyzer.cs#L44)

화면 보정은 약 300ms마다 계산한 장면 통계를 `이전 값 + 0.18 × (새 값 − 이전 값)`으로 평활화합니다. 자동 모드는 암부, 유채색 편향, 청색 편향, 밝은 화면 순으로 조건을 확인해 색조와 불투명도를 정합니다. 암부 보정에서 밝기 임곗값 `T`와 필터 강도 비율 `a`를 쓰면, `d = clamp((T − Y) / max(20,T), 0, 1)`이고 목표 불투명도는 `0.03 + a × (0.07 + 0.11d)`입니다. 오버레이는 창을 약 50ms마다 따라가고, 색조와 불투명도는 `1 − exp(−Δt / τ)`만큼 보간합니다. 시정수 `τ`는 각각 1.4초와 1.0초입니다. [필터 선택과 평활화](CalmFilter/MainForm.cs#L200) · [오버레이 보간](CalmFilter/OverlayForm.cs#L53)

### 마우스 감도와 속도 제한

1. `RawMouseInputListener`가 상대 이동 `dx`, `dy`를 받습니다. 녹화기는 이 원본 이벤트를 받고, 보정 엔진은 대상 창이 활성 상태일 때 이동을 처리합니다. 자체 재출력에는 태그를 붙여 입력으로 다시 처리되는 순환을 막습니다. [Raw Input](Shared/RawMouseInputListener.cs#L57) · [입력 공유](ControlCenter/MainForm.cs#L119)
2. 보정 엔진은 먼저 `SendInput(-dx, -dy)`를 보내 물리 이동을 상쇄합니다. 성공하면 대기열의 이동 벡터에 `(dx, dy) × (절대 감도 / 100)`을 더합니다. 예를 들어 감도가 75%면 40카운트는 30카운트 분량으로 재출력됩니다. [입력 상쇄와 대기열](MouseSmootherWindows/MouseSmootherEngine.cs#L137)
3. 초당 240회를 목표로 하는 출력 스레드는 속도 상한 `V`와 경과 시간 `Δt`로 이동 예산을 쌓습니다. 예산은 `min(V / 120, 이전 예산 + V × Δt)`입니다. 부드러움이 0이면 출력 속도는 즉시 `V`를 사용합니다. 그보다 크면 `τ = 0.02 + 0.18 × (부드러움 / 100)`초로 두고 지수 보간으로 `V`에 접근합니다. 각 출력은 대기 이동 길이와 예산 안에서 방향을 유지하며 정수 카운트로 전송됩니다. [출력 루프](MouseSmootherWindows/MouseSmootherEngine.cs#L189) · [예산 보충](MouseSmootherWindows/MouseSmootherEngine.cs#L297)

대기 벡터를 `P`, 현재 이동 예산을 `B`, 출력 속도를 `v`라고 하면, 실제 한 번의 출력은 아래처럼 길이를 제한한 벡터입니다. `Δt`는 스레드가 지연됐을 때 한꺼번에 이동하지 않도록 최대 `1/60초`로 제한합니다. 출력에 성공한 만큼 벡터와 예산을 차감하고, 전송에 실패하면 값을 돌려놓습니다. [출력 벡터 계산과 실패 복구](MouseSmootherWindows/MouseSmootherEngine.cs#L213)

```text
입력 누적        P ← P + (dx, dy) × (감도 / 100)
속도 보간        v ← v + (V − v) × (1 − exp(−Δt / τ))
출력 길이        L = min(|P|, B, max(1, v × Δt))     |P| ≥ 1이고 B ≥ 1일 때
정수화 전 벡터   O = P × (L / |P|)
```

정수로 반올림한 벡터가 허용 길이를 넘으면 각 축을 0 방향으로 절삭합니다. 두 축이 모두 0인데 1카운트 이상 움직일 수 있다면, 남은 벡터에서 절댓값이 큰 축으로 1카운트를 보냅니다. 예를 들어 대기가 `(30,40)`이고 이번 허용 길이가 5이면, 출력 벡터는 `(3,4)`이고 남은 벡터는 `(27,36)`입니다.

## 녹화에서 자동맞춤까지

```mermaid
flowchart TB
    subgraph process ["ControlCenter.exe"]
        record["WindowRecorder · 창 녹화"]
        openVideo[데이터 탭 · 기존 영상 분석]
        lookup{"유효한 분석 캐시가 있는가"}
        analyze["VideoAnalyzer · OpenCV 분석"]
        result["VideoAnalysis · 샘플과 구간"]
        view["AnalysisForm · 그래프와 통계"]
        fit["자동맞춤 · CorrectionSettings.FitTo"]
        apply["MainForm · 화면과 마우스 설정 적용"]
        record -->|녹화 완료| lookup
        openVideo -->|영상 선택| lookup
        lookup -->|있음 · 저장된 결과 읽기| result
        lookup -->|없음 · 영상과 입력 기록 분석| analyze
        analyze --> result
        result --> view
        fit --> apply
    end

    subgraph disk ["로컬 디스크"]
        recording[MP4와 입력 기록 JSON]
        cache["캐시 · 결과 파일 이름과 경로"]
        report["결과 폴더 · 분석 JSON"]
        settings["보정 설정 settings/current.json"]
    end

    record -->|녹화 파일과 입력 기록 저장| recording
    recording --> openVideo
    cache -->|파일 정보와 분석 버전 확인| lookup
    analyze -->|분석 결과 자동 저장| report
    analyze -->|결과 파일 참조 등록| cache
    result -->|사용자가 결과 저장| report
    report -->|데이터 탭에서 열기| view
    report -->|자동맞춤 목록에서 선택| fit
    apply <-->|사용자가 설정 저장 또는 불러오기| settings
```

1. **녹화**는 ScreenRecorderLib로 대상 창을 H.264 MP4에 기록합니다. 같은 시간축에 입력 시각(`.inputs.json`), 마우스 속도(`.mouse-speed.json`), 방향(`.look-input.json`)을 저장합니다. 녹화가 끝나면 저장한 영상을 분석하는 흐름으로 이어집니다. [녹화 시작](WindowRecorder/MainForm.cs#L169) · [녹화 완료](WindowRecorder/MainForm.cs#L269) · [입력 파일 형식](WindowRecorder/RecordingSidecars.cs#L17)
2. **캐시 확인**은 영상의 전체 경로와 분석 버전, 원본 및 세 입력 JSON의 크기와 수정·생성 시각을 기준으로 이미 저장한 결과를 찾습니다. 캐시에는 변경 확인용 키와 결과 파일 이름·경로가 들어갑니다. 같은 입력의 결과 파일이 발견되면 그 파일로 결과창을 표시합니다. 캐시는 최근 저장된 항목 100개를 보관하고 오래된 참조부터 정리합니다. 분석 결과 파일은 결과 폴더에서 계속 열 수 있습니다. [분석 캐시](WindowRecorder/VideoAnalysisCache.cs)
3. **영상 분석**은 프로젝트에 포함된 OpenCV를 백그라운드에서 실행합니다. 영상에서 초당 약 10회 특징점의 이동을 추적해 화면 이동·회전·흔들림을 추정하고 밝기 변화를 더합니다. 연속된 유사 프레임, 입력부터 화면이 반응할 때까지 걸린 시간, 최근의 반복 움직임도 위험도에 반영합니다. 완료한 `VideoAnalysis`는 결과창에 표시하고 결과 폴더에 자동 저장합니다. [프레임 분석](WindowRecorder/VideoAnalyzer.cs) · [결과 모델](WindowRecorder/VideoAnalysis.cs)
4. **결과 열기**는 저장한 분석 JSON을 `VideoAnalysis`로 읽어 새로 분석했을 때와 같은 `AnalysisForm`을 복원합니다. 분석 JSON은 샘플과 위험도 구간을 담으며 원본 영상은 파일 경로로 참조합니다. JSON만으로 그래프를 복원할 수 있고, 영상 재생에는 원본 파일이 필요합니다. [결과 JSON](WindowRecorder/VideoAnalysisFile.cs#L21) · [결과창](WindowRecorder/MainForm.cs)

### 녹화 입력에서 속도를 얻는 방식

입력 기록은 녹화 시작에 맞춰 `Stopwatch`를 시작하며, 일시정지 시간은 제외합니다. 대상 창이 활성화된 동안 마우스의 상대 이동을 40ms 구간에 모읍니다. 방향은 구간 내 `dx`·`dy`를 각각 합산하고, 속도는 개별 이동의 길이 `sqrt(dx² + dy²)`를 합산한 뒤 `0.04초`로 나눕니다. 왼쪽으로 10, 오른쪽으로 10 움직이면 순이동은 0이어도 이동 거리는 20입니다. Raw Input 기록은 `counts/s`, 커서 좌표 차이를 사용하는 경우에는 `px/s`입니다. 입력 시각은 화면 반응 지연을 추정하는 데도 쓰입니다. [녹화와 입력 타이머](WindowRecorder/MainForm.cs#L214) · [입력 샘플 집계](WindowRecorder/InputEventMonitor.cs#L123)

### 영상의 이동·회전·흔들림 계산

영상의 원본 FPS에 따라 `step = max(1, round(FPS / 10))`마다 프레임을 분석합니다. 샘플 간격은 `Δt = step / FPS`입니다. 분석용 프레임은 너비 최대 480px로 축소합니다. 이전 프레임에서 최대 250개 특징점을 찾고 Lucas–Kanade Optical Flow로 다음 프레임의 좌표를 추적합니다. 추적이 실패하거나 한 축에서 화면 크기의 30%를 넘게 움직인 점을 제외한 후 RANSAC으로 점들의 공통 이동과 회전을 추정합니다. 변환 계산에 실패하면 살아남은 점들의 축별 이동 중앙값을 씁니다. [프레임 샘플링](WindowRecorder/VideoAnalyzer.cs#L19) · [특징점과 변환](WindowRecorder/VideoAnalyzer.cs#L150)

여기서 `(dx,dy)`는 분석 프레임 사이의 화면 이동량, `(이전 dx,이전 dy)`는 직전 프레임 쌍의 이동량, `D`는 분석 화면의 대각선 길이입니다. 회전각은 변환 행렬의 `atan2(m10, m00)`을 도 단위로 바꿉니다. 흔들림은 화면 이동 벡터의 **변화량**으로 측정합니다. 같은 속도로 화면이 이동하면 이동 점수는 발생하지만, 방향이나 크기가 갑자기 바뀔 때 흔들림 점수가 커집니다. [샘플별 지표](WindowRecorder/VideoAnalyzer.cs#L60)

| 지표 | 계산식 | 기본 점수 가중치 |
| --- | --- | --- |
| 이동 `m` | `100 × sqrt(dx² + dy²) / (D × Δt)` | 36%, `clamp(m / 25, 0, 1)` |
| 회전 `r` | `abs(회전각) / Δt` | 32%, `clamp(r / 55, 0, 1)` |
| 흔들림 `s` | `100 × sqrt((dx − 이전 dx)² + (dy − 이전 dy)²) / (D × Δt²)` | 22%, `clamp(s / 80, 0, 1)` |
| 밝기 변화 `b` | `abs(현재 밝기 − 이전 밝기) / Δt` | 10%, `clamp(b / 55, 0, 1)` |

각 정규화 값에 가중치를 곱해 더한 뒤 100을 곱하면 기본 위험도입니다. 화면이 정지했는지 판정할 때는 두 그레이스케일 프레임의 픽셀별 절댓값 차이 평균도 사용합니다. [기본 위험도](WindowRecorder/VideoAnalyzer.cs#L73)

### 입력 지연·화면 멈춤·반복 움직임 반영

| 보정 | 코드가 보는 신호 | 위험도에 반영하는 방식 |
| --- | --- | --- |
| 화면 멈춤 | 화면 차이 `< 0.45`, 이동 `< 0.35`, 회전 `< 0.5`가 180ms 이상 연속되고 앞이나 뒤에 움직임이 있음 | 구간의 각 샘플에 `35 × clamp((멈춤 ms − 150) / 500, 0, 1)` 가산 |
| 입력 지연 | 입력 후 0.8초 이내에 처음으로 이동 `≥ 3`, 회전 `≥ 4`, 흔들림 `≥ 8` 중 하나에 도달한 샘플 | `30 × clamp((지연 ms − 50) / 200, 0, 1)` 가산. 입력과 화면 변화의 시점으로 추정한 값 |
| 반복 움직임 | 최근 2초의 움직임 활성 비율과 28점 이상의 국소 피크 개수 | 반복 점수 `clamp(18 × (피크 수 − 1) + 55 × 활성 비율, 0, 100)`. 최종 위험도는 현재 점수, 시간 감쇠 피크의 88%, 구간 평균에 반복 점수의 38%를 더한 값 중 최댓값 |

최종 점수는 0–100으로 제한합니다. 55점 이상이 0.35초 이상 이어지는 구간을 위험 구간으로 기록합니다. 입력 기록이 없는 일반 영상도 같은 화면 분석을 거치며, 입력 기록에서 계산하는 값은 자료가 있을 때 반영합니다. 결과창은 샘플을 시간축에 그립니다. 좁은 그래프에 샘플이 많을 때는 픽셀 구간별 최솟값·최댓값을 살려 짧은 봉우리가 보이게 합니다. 마우스 속도 그래프 영상은 원본 프레임 위에 최근 8초의 속도를 그려 별도 MP4로 저장합니다. [지연과 반복 보정](WindowRecorder/VideoAnalyzer.cs#L215) · [위험 구간](WindowRecorder/VideoAnalyzer.cs#L190) · [결과창](WindowRecorder/AnalysisForm.cs) · [속도 그래프 내보내기](WindowRecorder/MouseSpeedVideoExporter.cs#L8)

### 캐시가 재분석 여부를 결정하는 방식

캐시 파일명은 **영상의 전체 경로를 SHA-256으로 해시한 값**입니다. 같은 경로의 영상이 교체됐는지는 별도의 `cacheKey`로 구분합니다. 키에는 분석 버전, 경로 해시, 원본 영상과 입력 파일의 크기·수정 시각·생성 시각이 들어갑니다. 키 확인은 파일 메타데이터를 사용하므로 영상을 여는 단계에서 전체 영상 바이트를 해시할 필요가 없습니다. [캐시 키 계산](WindowRecorder/VideoAnalysisCache.cs#L38)

```mermaid
flowchart LR
    media[영상 선택] --> key[경로와 파일 상태로 키 계산]
    key --> json{같은 키의 결과 JSON이 열리는가}
    json -->|예| reuse[결과창 복원]
    json -->|아니요| analyze[원본 영상 분석]
    analyze --> report[결과 폴더에 JSON 저장]
    report --> cache[캐시에 파일명과 경로 기록]
    cache --> reuse
```

참조가 삭제돼도 같은 키로 만든 결과 파일이 남아 있으면 경로를 다시 계산해 재사용하고, 참조를 복구합니다. 결과 파일을 열 수 없거나 영상·입력 기록이 달라 해당 키의 결과가 없으면 다시 분석합니다. 결과를 통째로 담던 구버전 캐시는 영상이 다시 열릴 때 결과 파일과 참조로 전환됩니다. 100개 제한은 `cache` 폴더의 참조에 적용하며 저장 시각이 오래된 것부터 정리합니다. `reports`의 JSON은 이 정리 대상에서 제외됩니다. [조회와 구버전 전환](WindowRecorder/VideoAnalysisCache.cs#L69) · [저장과 보존](WindowRecorder/VideoAnalysisCache.cs#L101)

### 자동맞춤이 바꾸는 값

밝기와 마우스 속도는 저장된 샘플에서 평균 `μ = sum(x) / n`과 모집단 분산 `σ² = sum((x − μ)²) / n`을 구합니다. 마우스 값이 없는 샘플은 마우스 통계에서 제외합니다. 아래 계산값은 설정 범위로 제한한 뒤 반올림합니다. [분석 결과 통계](WindowRecorder/VideoAnalysis.cs#L30) · [자동맞춤 계산](ControlCenter/CorrectionSettings.cs#L34)

| 설정 | 적용 공식 |
| --- | --- |
| 밝기 임곗값 | 밝기 평균 `μ`, 범위 0–255 |
| 필터 감도 | `100 × sqrt(밝기 분산) / 127.5`, 범위 0–100% |
| 색상 모드 | 평균 RGB에서 자홍, 청색, 적색, 녹색 순으로 편차 검사. 차이가 18 이상인 첫 모드 선택. 해당 조건이 없으면 자동 균형 |
| 마우스 절대 감도 | `100 × 1000 / 평균 속도`, 범위 10–300% |
| 마우스 최대 속도 | `(평균 속도 + 2 × 속도 표준편차) × (절대 감도 / 100)`, 범위 50–20,000 counts/s |

예를 들어 밝기 샘플이 `100, 200`이면 임곗값은 `150`, 표준편차는 `50`, 필터 감도는 `39%`입니다. 마우스 샘플이 `500, 1500`이면 감도는 `100%`, 최대 속도는 `2,000 counts/s`입니다. 유효한 마우스 속도 평균이 없는 분석은 현재 마우스 설정을 사용합니다. [계산 범위](ControlCenter/CorrectionSettings.cs#L11) · [RGB 모드 추천](CalmFilter/ColorFilterModes.cs#L35)

자동맞춤은 결과 폴더의 분석 JSON을 목록으로 보여줍니다. 결과를 선택해 적용하면 분석 파일명과 그때 적용한 값이 표시됩니다. 대상 창이 바뀌면 이 표시를 지웁니다. 보정 ON/OFF는 통합보정에서 제어합니다. **HEX 가져오기·내보내기**는 현재 보정 설정을 담은 JSON을 16진수 문자열로 주고받는 기능입니다. [계산 규칙](ControlCenter/CorrectionSettings.cs#L34) · [파일 목록과 적용](ControlCenter/MainForm.Settings.cs) · [HEX 변환](ControlCenter/CorrectionSettings.cs#L80)

## 부가 기능과 별도 코드

| 구성 요소 | 동작과 데이터 범위 |
| --- | --- |
| 통합 UI와 개발자 그래프 | 대상 창 상태, 보정 ON/OFF, 녹화 상태를 통합 화면에 표시합니다. 개발자 그래프는 250ms 간격의 보정 상태와 변화를 메모리에 최대 30분 보관하고, 그래프는 최근 5분을 표시합니다. [개발자 그래프 연결](ControlCenter/MainForm.Developer.cs) · [메모리 기록](ControlCenter/DeveloperTelemetry.cs) |
| `PrivacyStorage` | 현재 Windows 앱 빌드와 분리된 개인정보 관리 코드입니다. 사용될 경우 `%LOCALAPPDATA%\MotionSicknessDetector` 아래 `index.json`, `recordings\<id>.<확장자>`, `mouse\<프로필>\<세션>.csv`를 사용합니다. 프로필별 동의·보존 기간과 만료 파일 정리를 관리합니다. [연결 상태](PrivacyStorage/README.md) · [저장소](PrivacyStorage/LocalDataStore.cs) · [보존 관리](PrivacyStorage/PrivacyManager.cs) |
| `4.py` | macOS에서 별도로 실행하는 Tkinter·Quartz 프로토타입입니다. Quartz 이벤트로 상대 이동을 모으고 120Hz 출력 루프가 한 틱에 `min(대기 이동 길이, 500 × min(Δt, 0.05))`까지 다시 보냅니다. [macOS 출력 루프](4.py#L188) |
