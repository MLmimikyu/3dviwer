# 3dviwer Windows 앱 아키텍처

`ControlCenter`는 .NET 8 WinForms 앱입니다. 선택한 대상 창의 `HWND`를 화면 보정, 마우스 보정, 녹화에 전달합니다. 통합 모드에서는 세 기능이 하나의 프로세스에서 동작합니다. 실행 중에는 Windows의 창·입력 기능을 호출하고, 녹화 이후에는 디스크의 영상과 JSON을 읽고 씁니다. 모든 데이터는 로컬에서 처리합니다. [프로젝트 참조](ControlCenter/ControlCenter.csproj) · [대상 창 연결](ControlCenter/MainForm.cs#L269)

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

### 채도가 자동 색상 보정에 쓰이는 방식

픽셀 하나의 RGB 최대값에서 최소값을 빼면 색 차이(`chroma`)가 나옵니다. 이를 최대값으로 나눈 `chroma / (double)max`가 픽셀의 채도입니다. 픽셀의 밝기와 색 차이가 기준 범위에 들어오면 그 비율을 장면 평균에 포함합니다. 예를 들어 `RGB(120, 160, 200)`은 `80 / 200 = 0.40`입니다. 이전 정수 나눗셈에서는 이 픽셀의 채도가 `0`으로 잘렸습니다. 소수까지 계산하면 자동 모드가 RGB 편향과 함께 장면의 채도를 사용할 수 있습니다. [픽셀별 채도 계산](CalmFilter/ScreenColorAnalyzer.cs#L63) · [자동 색상 분기](CalmFilter/MainForm.cs#L245)

## 녹화에서 자동맞춤까지

```mermaid
flowchart TB
    subgraph process ["ControlCenter.exe"]
        record["WindowRecorder · 창 녹화"]
        openVideo[데이터 탭 · 기존 영상 분석]
        analyze["VideoAnalyzer · OpenCV 분석"]
        result["VideoAnalysis · 샘플과 구간"]
        view["AnalysisForm · 그래프와 통계"]
        fit["자동맞춤 · CorrectionSettings.FitTo"]
        apply["MainForm · 화면과 마우스 설정 적용"]
        module[선택적 FOV DLL]
        record -->|녹화 완료 시 경로와 입력 기록 전달| analyze
        openVideo -->|영상과 옆에 있는 입력 기록 읽기| analyze
        analyze --> result
        result --> view
        fit --> apply
        apply -->|대상 HWND와 FOV 값| module
    end

    subgraph disk ["로컬 디스크"]
        recording[MP4와 입력 기록 JSON]
        report[분석 결과 .analysis.json]
        clips[저해상도 둘러보기 AVI]
        settings["보정 설정 settings/current.json"]
    end

    record -->|녹화 파일과 입력 기록 저장| recording
    recording --> openVideo
    result -->|사용자가 결과 저장| report
    report -->|데이터 탭에서 열기| view
    report -->|자동맞춤 탭에서 열기| fit
    analyze -->|좌우 둘러보기 후보 추출| clips
    clips -.-> model[사용자가 실행하는 로컬 FOV 모델]
    model -.->|분석 JSON에 판별값 기록| report
    apply <-->|사용자가 설정 저장 또는 불러오기| settings
```

1. **녹화**는 ScreenRecorderLib로 대상 창을 H.264 MP4에 기록합니다. 같은 시간축에 입력 시각(`.inputs.json`), 마우스 속도(`.mouse-speed.json`), 방향과 이동 키 사용 구간(`.look-input.json`)을 저장합니다. 녹화가 끝나면 메모리에 있는 입력 기록을 분석기에 바로 넘깁니다. [녹화 시작](WindowRecorder/MainForm.cs#L167) · [녹화 완료](WindowRecorder/MainForm.cs#L267) · [입력 파일 형식](WindowRecorder/RecordingSidecars.cs#L17)
2. **영상 분석**은 OpenCV를 백그라운드에서 실행합니다. 영상에서 초당 약 10회 특징점의 이동을 추적해 화면 이동·회전·흔들림을 추정하고 밝기 변화를 더합니다. 연속된 유사 프레임, 입력부터 화면이 반응할 때까지 걸린 시간, 최근의 반복 움직임도 위험도에 반영합니다. 결과는 `VideoAnalysis`를 거쳐 곧바로 결과창에 표시됩니다. [프레임 분석](WindowRecorder/VideoAnalyzer.cs#L38) · [특징점 추적](WindowRecorder/VideoAnalyzer.cs#L141) · [결과 모델](WindowRecorder/VideoAnalysis.cs#L24)
3. **둘러보기 클립**은 수평 마우스 입력과 화면의 좌우 움직임이 겹치고 이동 키가 눌리지 않은 구간에서 생성합니다. 검출에는 방향 파일이 필요하며, 이동 판정은 WASD·화살표·Space에 기반합니다. 클립은 원본 영상 옆이나 로컬 데이터 폴더에 긴 변 최대 320px, 최대 10fps의 AVI로 저장합니다. [이동 입력 기록](WindowRecorder/InputEventMonitor.cs#L19) · [구간 검출](WindowRecorder/LookSegmentDetector.cs#L18) · [클립 저장](WindowRecorder/LookClipExporter.cs#L50)
4. **결과 열기**는 저장한 분석 JSON을 `VideoAnalysis`로 읽어 새로 분석했을 때와 같은 `AnalysisForm`을 복원합니다. 리포트는 샘플과 구간을 담고, 원본 MP4와 클립은 파일 경로로 참조합니다. JSON만으로 그래프를 복원할 수 있고, 영상 재생에는 참조된 파일이 필요합니다. [결과 JSON](WindowRecorder/VideoAnalysisFile.cs#L21) · [결과창](WindowRecorder/MainForm.cs#L440)

### 자동맞춤이 바꾸는 값

| 입력 | 설정값 |
| --- | --- |
| 영상 밝기 평균 | 밝기 임곗값 0–255 |
| 영상 밝기 분산 | 표준편차를 밝기 범위에 맞춰 환산한 필터 감도 0–100% |
| 영상 평균 RGB | 우세한 색 편향에 맞춘 색상 모드 |
| 마우스 속도 평균과 분산 | 평균 속도에 반비례하는 감도와 `(평균 + 2 × 표준편차) × 감도 배율`로 계산한 속도 상한 |
| 로컬 모델의 FOV 판별값 | `analysis.fovClassification` 또는 `analysis.fovDegrees` |

자동맞춤은 **저장된 분석 결과를 사용자가 열 때** 계산합니다. 계산한 값은 현재 UI와 보정 모듈에 전달되고, 보정 ON/OFF는 통합보정에서 제어합니다. **HEX 가져오기·내보내기**는 현재 보정 설정을 담은 JSON을 16진수 문자열로 주고받는 기능입니다. [계산 규칙](ControlCenter/CorrectionSettings.cs#L36) · [설정 적용](ControlCenter/MainForm.Settings.cs#L124) · [HEX 변환](ControlCenter/CorrectionSettings.cs#L90)

## 로컬 파일과 FOV 연결점

| 파일 | 위치 또는 역할 |
| --- | --- |
| MP4와 입력 기록 JSON | 녹화할 때 선택한 경로. 입력 기록은 원본 MP4 바로 옆에 저장 |
| `.analysis.json` | 기본 위치 `%LOCALAPPDATA%\MotionSicknessDetector\analysis`. 데이터 탭과 자동맞춤에서 모두 읽음 |
| 둘러보기 AVI | `<원본 파일명>.look-clips/<id>/` 또는 `%LOCALAPPDATA%\MotionSicknessDetector\look-clips\<id>` |
| `settings/current.json` | `%LOCALAPPDATA%\MotionSicknessDetector` 아래. 데이터 탭에서 수동 저장·불러오기 |

사용자 모델은 분석 JSON의 `analysis.lookSegments[].clipPath`에서 클립 경로를 읽고, 결과를 `analysis.fovClassification` 또는 `analysis.fovDegrees`에 기록하면 됩니다. 판별 결과가 있는 JSON을 자동맞춤에서 열면 값이 UI에 표시됩니다. `IControlCenterFovSettings`를 구현한 선택적 `fov` DLL을 설치한 경우, 같은 값과 대상 창 핸들이 DLL에 전달됩니다. 판별 모델과 DLL의 연결은 각각 로컬 파일과 프로세스 내부 인터페이스를 사용합니다. [모델 연결 방법](ControlCenter/README.md#로컬-fov-모델-연결) · [FOV 모듈 인터페이스](ControlCenter/Modules/IControlCenterModule.cs#L21)
