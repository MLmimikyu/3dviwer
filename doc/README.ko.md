# ■ MOTION SICKNESS

[English](../README.md) · **한국어**

**3D Viewer · Windows 통합 제어 센터**

게임 창의 밝기·색상과 마우스 움직임을 보정합니다. 녹화하거나 불러온 영상에서 3D 멀미 위험도를 분석하고, 저장된 결과를 모아 보정값을 맞출 수 있습니다.

[실행](#실행) · [통합보정](#통합보정) · [녹화](#녹화) · [자동맞춤](#자동맞춤) · [데이터](#데이터) · [기록](#기록) · [문서](#문서)

```mermaid
flowchart LR
    capture["녹화 · 기존 영상"] --> analysis["로컬 분석"]
    analysis --> report["분석 JSON"]
    report --> fit["자동맞춤"]
    classDef panel fill:#1b293f,stroke:#53708f,color:#dfebf9;
    classDef accent fill:#4fe7c2,stroke:#4fe7c2,color:#101b2d;
    class capture,analysis,report panel;
    class fit accent;
    linkStyle default stroke:#53708f,stroke-width:2px;
```

## 실행

Windows에 **.NET 8 x64 SDK**를 설치한 뒤 `src/Run-ControlCenter.cmd`를 엽니다. 배치 파일이 FOV 모듈을 빌드하고 통합 제어 센터를 실행합니다. 첫 빌드에서 NuGet 패키지를 복원합니다.

```powershell
.\src\Run-ControlCenter.cmd
```

## 통합보정

**대상 창**을 선택한 뒤 **전체 ON**으로 보정을 켜거나 각 항목을 따로 조정합니다. 페이지는 스크롤로 내려 볼 수 있고, 항목마다 **기본값으로** 버튼이 있습니다.

| 항목 | 조절할 수 있는 값 |
| --- | --- |
| 화면 보정 | 밝기 보정 강도, 밝기 판정 기준, 색상 모드, 중앙 기준점 |
| 마우스 보정 | 절대 속도 상한, 절대 감도, 부드러움 |
| FOV 보정 | 비네트 강도, 모니터 크기, 시청 거리 |

## 녹화

선택한 창을 MP4로 녹화합니다. 녹화를 정지하면 움직임, 회전, 흔들림, 밝기 변화 등을 분석해 위험도 타임라인을 보여줍니다. 영상 옆에는 입력 시각과 시간별 마우스 속도를 JSON으로 저장합니다.

## 자동맞춤

**분석 JSON 여러 개 추가**로 결과를 누적합니다. 같은 결과는 파일명이 달라도 한 번만 집계하고, 고유 결과에 같은 가중치를 주어 밝기·색상·마우스 보정값을 계산합니다. 현재 보정값은 HEX로 공유할 수 있습니다.

## 데이터

**기존 영상 분석**으로 영상을 처음 열면 결과 JSON을 자동 저장합니다. 같은 경로의 영상과 입력 기록, 분석 버전이 그대로면 저장된 결과를 불러옵니다. 이 탭에서 분석 JSON과 보정 설정을 직접 열고 저장할 수도 있습니다.

| 파일 | 저장 위치 |
| --- | --- |
| 녹화 MP4, `.inputs.json`, `.mouse-speed.json` | 녹화할 때 선택한 폴더 |
| 자동 저장 분석 JSON | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\reports` |
| 현재 보정 설정 | `%LOCALAPPDATA%\MotionSicknessDetector\settings\current.json` |
| 설정 변경 기록 | `%LOCALAPPDATA%\MotionSicknessDetector\history\history-yyyy-MM-dd.jsonl` |

새 분석 JSON의 FOV 값은 현재 **보통 · 0점**입니다. 저장된 JSON에 FOV 결과가 있으면 파일의 값을 읽습니다.

## 기록

**기록** 탭은 실제로 게임에 적용된 설정을 최근 순으로 보여줍니다. 보정을 켜면 그때 적용되는 수치 전체가 한 줄로 남고, 켜진 동안 바꾼 설정은 바꾸기 시작한 시각과 함께 `5,000 → 3,000 px/s (-2,000)`처럼 남습니다. 슬라이더를 끌면 값이 멈춘 뒤 한 줄만 남습니다. 보정이 꺼진 동안 바꾼 값, 화면에 실제로 나타나는 값, 앱을 켤 때의 값은 기록하지 않습니다. 기록은 탭에서 삭제하기 전까지 이 PC에 남습니다. [설정 변경 기록](guides/CORRECTION_HISTORY.md)

## 문서

| 주제 | 문서 |
| --- | --- |
| 시작하기 | [사용 설명서](USER_GUIDE.md) |
| 통합 제어 센터 | [통합 UI와 모듈 연결](guides/CONTROL_CENTER.md) |
| 보정 | [화면](guides/CALM_FILTER.md) · [마우스](guides/MOUSE_SMOOTHER.md) · [FOV](guides/FOV_CORRECTION.md) |
| 녹화와 데이터 | [창 녹화기](guides/WINDOW_RECORDER.md) · [설정 변경 기록](guides/CORRECTION_HISTORY.md) · [개인정보 저장](guides/PRIVACY_STORAGE.md) |
| 설계 | [아키텍처](ARCHITECTURE.md) · [누적 자동맞춤 설계](AUTO_FIT_OPTIONS.md) · [Calm Filter 설계도](calmfilter_architecture.svg) |
| 명세 | [Calm Filter 명세서 PDF](Calm_Filter_Specification.pdf) |

실행 프로젝트는 [`src/`](../src/)에 있고 테스트 영상은 루트의 [`test-videos/`](../test-videos/)에서 찾을 수 있습니다.
