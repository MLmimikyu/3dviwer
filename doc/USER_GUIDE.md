# ■ 사용 설명서

[프로젝트 홈](../README.md) · [한국어 README](README.ko.md) · [아키텍처](ARCHITECTURE.md)

**MOTION SICKNESS · 통합 제어 센터**

## 실행

Windows에 **.NET 8 x64 SDK**를 설치한 뒤 `src/Run-ControlCenter.cmd`를 더블클릭합니다. 첫 빌드에서 NuGet 패키지를 내려받습니다. 배치 파일은 FOV 모듈을 제어 센터의 출력 폴더에 복사하고 앱을 엽니다. 이미 실행 중인 제어 센터가 있으면 먼저 닫습니다.

PowerShell에서 직접 빌드하려면 저장소 루트에서 아래 명령을 실행합니다.

```powershell
dotnet build .\src\FovCorrection\FovCorrection.csproj -p:Platform=x64
dotnet run --project .\src\ControlCenter\ControlCenter.csproj -p:Platform=x64 --no-build
```

## 통합보정

1. 게임이나 앱을 창 모드 또는 테두리 없는 창 모드로 엽니다.
2. 제어 센터의 **대상 창**에서 해당 창을 고릅니다. 목록에 없으면 새로고침 버튼을 누릅니다.
3. **전체 ON**으로 보정을 켜거나 **통합보정**에서 화면, 마우스, FOV 보정을 개별로 설정합니다. 페이지는 스크롤로 내려 볼 수 있고, 각 항목의 **기본값으로**를 누르면 처음 값으로 돌아갑니다. 스크롤할 때 슬라이더 위에서 휠을 굴려도 값은 바뀌지 않습니다.

## 녹화와 기존 영상 분석

- **녹화**에서 커서 포함 여부를 고르고 **녹화 시작**을 눌러 MP4 위치를 선택합니다. **녹화 정지**를 누르면 저장한 영상을 분석합니다.
- 이전에 녹화한 영상은 **데이터 → 기존 영상 분석**으로 엽니다. 예제는 **데이터 → 테스트 영상 폴더 열기**에서 찾을 수 있습니다. [테스트 영상 폴더](../test-videos/)
- **데이터 → 분석 결과 JSON 열기**는 저장된 결과의 그래프와 통계를 표시합니다. 같은 영상과 입력 기록으로 다시 분석하면 기존 결과를 불러옵니다.

## 자동맞춤과 보정 설정

1. **자동맞춤 → 분석 JSON 여러 개 추가**에서 참고할 결과를 고릅니다. 여러 파일의 통계를 합쳐 밝기·색상·마우스 보정값을 적용합니다. 동일한 결과는 한 번만 반영합니다.
2. **데이터 → 현재 설정 JSON 저장**으로 현재 보정값을 저장합니다. **설정 JSON 불러오기**로 적용합니다.
3. 보정값을 문자열로 공유하려면 **자동맞춤**에서 **HEX 내보내기** 또는 **HEX 가져오기**를 사용합니다.

## 설정 변경 기록

1. 보정을 켜면 그때 적용되는 수치가 한 줄로 남습니다. 켜진 동안 설정을 바꾸면 바꾸기 시작한 시각과 `이전 값 → 새 값 (변화량)`이 한 줄로 남습니다. 꺼진 동안 바꾼 값은 다음에 켤 때의 수치에 나타납니다.
2. **기록**에서 날짜별로 최근 순 목록을 봅니다.
3. 기록을 지우려면 **기록 삭제**를 누릅니다. 삭제한 기록은 되돌릴 수 없습니다. [설정 변경 기록](guides/CORRECTION_HISTORY.md)

## 파일 위치

| 파일 | 위치 |
| --- | --- |
| 녹화 MP4와 입력 시각·마우스 속도 JSON | 녹화 시작 시 선택한 폴더 |
| 자동 저장 분석 결과 | `%LOCALAPPDATA%\MotionSicknessDetector\analysis\reports` |
| 현재 보정 설정 | `%LOCALAPPDATA%\MotionSicknessDetector\settings\current.json` |
| FOV 보정 설정 | `%LOCALAPPDATA%\MotionSicknessDetector\fov-settings.json` |
| 설정 변경 기록 | `%LOCALAPPDATA%\MotionSicknessDetector\history\` |

## 기능별 문서

| 기능 | 사용 방법 |
| --- | --- |
| 제어 센터 | [통합 UI와 모듈](guides/CONTROL_CENTER.md) |
| 실시간 보정 | [화면](guides/CALM_FILTER.md) · [마우스](guides/MOUSE_SMOOTHER.md) · [FOV](guides/FOV_CORRECTION.md) |
| 녹화와 분석 | [창 녹화기](guides/WINDOW_RECORDER.md) |
| 설정 변경 기록 | [기록 탭과 저장 형식](guides/CORRECTION_HISTORY.md) |
