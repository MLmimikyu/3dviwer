# 3dviwer Windows 앱 아키텍처

`ControlCenter`는 .NET 8 WinForms 앱입니다. 선택한 대상 창의 `HWND`를 화면 보정, 마우스 보정, 녹화에 전달합니다. 통합 모드에서는 세 기능이 하나의 프로세스에서 동작합니다. 실행 중에는 Windows의 창·입력 기능을 호출하고, 녹화 이후에는 디스크의 영상과 JSON을 읽고 씁니다. 모든 데이터는 로컬에서 처리합니다. [프로젝트 참조](ControlCenter/ControlCenter.csproj) · [대상 창 연결](ControlCenter/MainForm.cs#L269)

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

### 채도가 자동 색상 보정에 쓰이는 방식

픽셀 하나의 RGB 최대값에서 최소값을 빼면 색 차이(`chroma`)가 나옵니다. 이를 최대값으로 나눈 `chroma / (double)max`가 픽셀의 채도입니다. 픽셀의 밝기와 색 차이가 기준 범위에 들어오면 그 비율을 장면 평균에 포함합니다. 예를 들어 `RGB(120, 160, 200)`은 `80 / 200 = 0.40`입니다. 이전 정수 나눗셈에서는 이 픽셀의 채도가 `0`으로 잘렸습니다. 소수까지 계산하면 자동 모드가 RGB 편향과 함께 장면의 채도를 사용할 수 있습니다. [픽셀별 채도 계산](CalmFilter/ScreenColorAnalyzer.cs#L63) · [자동 색상 분기](CalmFilter/MainForm.cs#L245)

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
        cache[자동 저장 분석 캐시]
        report[수동 저장 결과 .analysis.json]
        settings["보정 설정 settings/current.json"]
    end

    record -->|녹화 파일과 입력 기록 저장| recording
    recording --> openVideo
    cache -->|파일 정보와 분석 버전 확인| lookup
    analyze -->|분석 결과 자동 저장| cache
    result -->|사용자가 결과 저장| report
    report -->|데이터 탭에서 열기| view
    report -->|자동맞춤 탭에서 열기| fit
    apply <-->|사용자가 설정 저장 또는 불러오기| settings
```

1. **녹화**는 ScreenRecorderLib로 대상 창을 H.264 MP4에 기록합니다. 같은 시간축에 입력 시각(`.inputs.json`), 마우스 속도(`.mouse-speed.json`), 방향(`.look-input.json`)을 저장합니다. 녹화가 끝나면 저장한 영상을 분석하는 흐름으로 이어집니다. [녹화 시작](WindowRecorder/MainForm.cs#L169) · [녹화 완료](WindowRecorder/MainForm.cs#L269) · [입력 파일 형식](WindowRecorder/RecordingSidecars.cs#L17)
2. **캐시 확인**은 영상의 전체 경로와 분석 버전, 원본 및 세 입력 JSON의 크기와 수정·생성 시각을 기준으로 이미 저장한 결과를 찾습니다. 일치하면 저장된 결과로 결과창을 표시합니다. 영상이나 입력 기록이 바뀌었거나 캐시가 없거나 손상된 경우 영상 분석으로 이어집니다. 수동으로 저장한 기존 결과도 데이터 탭의 **분석 결과 JSON 열기**로 바로 열 수 있습니다. [분석 캐시](WindowRecorder/VideoAnalysisCache.cs)
3. **영상 분석**은 프로젝트에 포함된 OpenCV를 백그라운드에서 실행합니다. 영상에서 초당 약 10회 특징점의 이동을 추적해 화면 이동·회전·흔들림을 추정하고 밝기 변화를 더합니다. 연속된 유사 프레임, 입력부터 화면이 반응할 때까지 걸린 시간, 최근의 반복 움직임도 위험도에 반영합니다. 완료한 `VideoAnalysis`는 결과창에 표시하고 로컬 캐시에 자동 저장합니다. [프레임 분석](WindowRecorder/VideoAnalyzer.cs) · [결과 모델](WindowRecorder/VideoAnalysis.cs)
4. **결과 열기**는 저장한 분석 JSON을 `VideoAnalysis`로 읽어 새로 분석했을 때와 같은 `AnalysisForm`을 복원합니다. 분석 JSON은 샘플과 위험도 구간을 담으며 원본 영상은 파일 경로로 참조합니다. JSON만으로 그래프를 복원할 수 있고, 영상 재생에는 원본 파일이 필요합니다. [결과 JSON](WindowRecorder/VideoAnalysisFile.cs#L21) · [결과창](WindowRecorder/MainForm.cs)

### 자동맞춤이 바꾸는 값

| 입력 | 설정값 |
| --- | --- |
| 영상 밝기 평균 | 밝기 임곗값 0–255 |
| 영상 밝기 분산 | 표준편차를 밝기 범위에 맞춰 환산한 필터 감도 0–100% |
| 영상 평균 RGB | 우세한 색 편향에 맞춘 색상 모드 |
| 마우스 속도 평균과 분산 | 평균 속도에 반비례하는 감도와 `(평균 + 2 × 표준편차) × 감도 배율`로 계산한 속도 상한 |

자동맞춤은 **저장된 분석 결과를 사용자가 열 때** 계산합니다. 계산한 값은 현재 UI와 보정 모듈에 전달되고, 보정 ON/OFF는 통합보정에서 제어합니다. **HEX 가져오기·내보내기**는 현재 보정 설정을 담은 JSON을 16진수 문자열로 주고받는 기능입니다. [계산 규칙](ControlCenter/CorrectionSettings.cs#L34) · [설정 적용](ControlCenter/MainForm.Settings.cs#L116) · [HEX 변환](ControlCenter/CorrectionSettings.cs#L80)

## 실행 중 사용하는 폴더 구조

```text
<선택한 녹화 폴더>/
├── 영상.mp4
├── 영상.mp4.inputs.json
├── 영상.mp4.mouse-speed.json
└── 영상.mp4.look-input.json

<마우스 속도 그래프 내보내기 폴더>/
└── <영상 이름>_speed-graph.mp4             사용자가 지정할 수 있는 기본 파일명

%LOCALAPPDATA%/
├── MotionSicknessDetector/
│   ├── analysis/
│   │   ├── <영상 이름>.analysis.json        사용자가 저장한 결과의 기본 위치
│   │   └── cache/
│   │       └── <영상 식별자>.analysis.json  다시 열 때 사용할 자동 캐시
│   └── settings/
│       └── current.json                   통합 앱의 화면·마우스 설정
└── CalmFilter/
    └── settings.json                      단독 화면 보정 앱 설정

<실행 파일 폴더>/
├── ControlCenter.exe                      통합 앱 진입점
└── Modules/
    └── <선택적 모듈>.dll                    사용자 확장 기능
```

기존 확장 슬롯은 실행 파일 폴더의 `Modules`에서 DLL을 찾아 `IControlCenterModule`을 통해 모듈 화면을 엽니다. [모듈 로더](ControlCenter/MainForm.Modules.cs) · [모듈 인터페이스](ControlCenter/Modules/IControlCenterModule.cs)
