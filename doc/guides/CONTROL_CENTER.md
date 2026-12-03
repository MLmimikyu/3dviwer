# ■ 통합 제어 센터

[프로젝트 홈](../../README.md) · [사용 설명서](../USER_GUIDE.md) · [아키텍처](../ARCHITECTURE.md)

선택한 창을 대상으로 보정, 녹화와 분석을 한 UI에서 제어합니다. 네이비 패널과 민트색 포인트를 사용하고, 상단 탭을 누르면 아래로 설정 카드가 펼쳐집니다.

제목줄의 **−**를 누르면 서랍이 접히고 제어 막대가 화면 아래로 내려간 뒤 작업 표시줄로 최소화됩니다. 작업 표시줄에서 앱을 누르면 이전 위치로 돌아갑니다.

제어 센터가 최소화됐을 때 보정할 창에 포인터를 올리고 **왼쪽·오른쪽 마우스 버튼을 동시에 3초** 누르면 원형 빠른 필터 메뉴가 열립니다. 메뉴 중앙에 대상 창 이름이 표시되고, 포인터를 메뉴 안으로 움직여도 대상은 고정됩니다. 두 버튼을 떼고 화면·마우스·FOV 중 원하는 칸을 눌러 보정을 켜거나 끕니다. 다른 창을 대상으로 칸을 누르면 기존 창의 보정을 끄고 선택한 보정만 새 창에 켭니다.

작업 표시줄 오른쪽 알림 영역의 **Motion Sickness · 빠른 필터 열기** 아이콘은 활성 창을 사용합니다. 적합한 활성 창이 없으면 제어 센터에 선택된 창을 사용합니다. 아이콘은 숨겨진 아이콘 목록(˄)에 있을 수 있습니다. 가운데 **닫기**를 누르면 메뉴가 사라지고 현재 보정 상태는 유지됩니다. 메뉴는 보정값을 저장하지 않습니다. 게임은 창 모드나 테두리 없는 창 모드에서 사용하세요.

제목줄의 **↶ / ↷** 또는 **Ctrl+Z / Ctrl+Y**로 설정을 실행 취소하거나 다시 실행할 수 있습니다. 보정값과 켜기·끄기 상태, 대상 창, 패널 위치와 크기, 녹화 시 커서 포함 여부가 앱을 실행하는 동안 기록됩니다.

## 메뉴

| 탭 | 기능 |
| --- | --- |
| 통합보정 | 화면 보정, 마우스 보정, FOV 보정을 개별로 설정합니다. 각 섹션은 제목을 눌러 접거나 펼칩니다. [FOV 보정](FOV_CORRECTION.md) |
| 녹화 | 선택한 창을 녹화하고 입력 시각과 시간별 마우스 속도를 함께 저장합니다. [창 녹화기](WINDOW_RECORDER.md) |
| 자동맞춤 | 분석 결과를 여러 개 추가해 밝기·색상·마우스·중앙 확대를 조절하고, 보정 설정을 HEX 문자열로 공유합니다. |
| 데이터 | 기존 영상 분석과 분석 JSON 열기·저장, 현재 보정 설정 저장·불러오기를 실행합니다. |

자동맞춤은 새 녹화의 평균 위험도를 50과 비교합니다. 50을 넘으면 현재 보정량에 더하고, 50보다 낮으면 줄이며, 50이면 유지합니다. 여러 분석을 동시에 적용하면 각 영상의 차이를 합산합니다. 마우스·FOV는 해당 신호가 있는 분석만 반영합니다. 색상 자극 완화는 색상 지표가 있는 분석에 적용하며, 화면 보정에서 강도를 0–100으로 직접 조절할 수 있습니다. 자동맞춤은 각 보정의 켜기·끄기 상태를 유지합니다.

## 기능 프로젝트 연결

Control Center는 각 기능 프로젝트를 빌드 시 참조합니다. FOV 설정 화면은 통합보정의 FOV 영역에 배치되고, 선택한 대상 창의 HWND를 전달받습니다. FOV는 독립 실행에서도 같은 화면을 사용합니다.

## 실행

저장소 루트에서 실행합니다. `Run-ControlCenter.cmd`가 통합 제어 센터를 빌드하고 실행합니다. 실행 중인 앱은 먼저 닫습니다.

```powershell
.\src\Run-ControlCenter.cmd
```

## 비상 화면 암막

제목줄의 **Curtain**을 누르면 대상 창이 있는 모니터가 약 1.8초에 걸쳐 검게 바뀝니다. **Esc** 또는 **Restore screen**을 누르면 약 1.2초에 걸쳐 화면이 돌아옵니다. 대상 앱과 처리 중인 작업은 계속 실행됩니다. 대상이 없으면 제어 센터가 있는 모니터에 암막을 표시합니다.

## 명령줄 제어

위의 실행 배치로 Control Center를 먼저 실행합니다. 같은 Windows 계정과 권한에서 콘솔 클라이언트를 빌드하고, 저장소 루트에서 실행합니다.

```powershell
dotnet build .\src\ControlCenterCli\ControlCenterCli.csproj -c Release
$cli = ".\src\ControlCenterCli\bin\Release\net8.0\ControlCenterCli.exe"
& $cli --help
& $cli list-target-windows
& $cli select-target-window --window-handle "0x123456"
& $cli configure-display-correction --color-stimulation-reduction 80
& $cli set-display-correction --enabled true
& $cli show-emergency-curtain
& $cli hide-emergency-curtain
```

`0x123456`은 예시입니다. 대상 목록에 나온 창 핸들을 사용하세요. 여러 인스턴스가 실행 중이면 명령 앞에 `--control-center-process-id PID`를 지정합니다. 명령줄은 실행 중인 앱의 설정을 변경합니다. 동일한 앱에서 CLI 분석이 진행 중일 때는 별도 터미널에서 명령을 보내 취소하거나 암막을 표시할 수 있습니다. 명령 성공은 종료 코드 0, 실패는 종료 코드 1로 확인할 수 있습니다.

아래에서 대괄호는 생략할 수 있는 옵션입니다. 설정 명령에는 옵션을 하나 이상 지정합니다. 공백이 있는 파일 경로는 따옴표로 묶으세요. `stop-recording` 후에는 `status`에서 저장·분석 진행 상태를 확인할 수 있습니다.

Windows ARM VM에서 CLI 실행 파일이 ARM64용 .NET 8을 요구하고 x64용 .NET 8만 설치돼 있다면, 빌드한 DLL을 x64 호스트로 실행합니다.

```powershell
$dotnet64 = "$env:ProgramFiles\dotnet\x64\dotnet.exe"
$cliDll = ".\src\ControlCenterCli\bin\Release\net8.0\ControlCenterCli.dll"
& $dotnet64 $cliDll --help
& $dotnet64 $cliDll status
& $dotnet64 $cliDll list-target-windows
```

### 앱과 대상 창

```text
ControlCenterCli status
ControlCenterCli list-target-windows
ControlCenterCli refresh-target-windows
ControlCenterCli select-target-window --window-handle 0x123456
ControlCenterCli clear-target-window
ControlCenterCli close-control-center
```

### 화면·마우스·FOV 보정

```text
ControlCenterCli set-all-corrections --enabled true|false
ControlCenterCli set-display-correction --enabled true|false
ControlCenterCli set-mouse-correction --enabled true|false
ControlCenterCli set-fov-correction --enabled true|false
ControlCenterCli list-color-modes
ControlCenterCli configure-display-correction [--brightness-strength 0..100] [--dark-threshold 0..255] [--color-mode INDEX] [--color-stimulation-reduction 0..100] [--show-reference-point true|false]
ControlCenterCli configure-mouse-correction [--maximum-speed 50..20000] [--sensitivity-percent 10..300] [--smoothing-percent 0..100]
ControlCenterCli configure-fov-correction [--zoom 0..100] [--warp-enabled true|false] [--vignette-enabled true|false] [--stabilization-enabled true|false] [--warp-sharpness 0..100] [--max-restriction-percent 0..60] [--full-effect-speed 300..6000] [--base-vignette-percent 0..30] [--movement-keys-enabled true|false]
```

### 녹화와 영상 분석

```text
ControlCenterCli configure-recording [--include-cursor true|false] [--capture-visible-region true|false]
ControlCenterCli start-recording --output-mp4 PATH [--overwrite true|false]
ControlCenterCli pause-recording
ControlCenterCli resume-recording
ControlCenterCli stop-recording
ControlCenterCli analyze-video --video PATH [--output-analysis-json PATH]
ControlCenterCli cancel-analysis
ControlCenterCli open-analysis-report --analysis-json PATH
ControlCenterCli show-latest-analysis
ControlCenterCli save-latest-analysis --output-analysis-json PATH
ControlCenterCli list-saved-analysis-reports
ControlCenterCli compare-video-stabilization --video PATH
ControlCenterCli cancel-stabilization-comparison
ControlCenterCli open-latest-analysis-video
```

### 자동맞춤과 설정 이력

```text
ControlCenterCli apply-auto-fit --analysis-json PATH [--analysis-json PATH ...]
ControlCenterCli list-auto-fit-reports
ControlCenterCli clear-auto-fit
ControlCenterCli save-correction-settings [--settings-json PATH]
ControlCenterCli load-correction-settings [--settings-json PATH]
ControlCenterCli export-correction-settings-hex
ControlCenterCli import-correction-settings-hex --hex VALUE
ControlCenterCli undo-settings
ControlCenterCli redo-settings
```

### 패널·빠른 필터·비상 암막

```text
ControlCenterCli open-panel --panel corrections|recording|auto-fit|data|assistant
ControlCenterCli close-panel
ControlCenterCli set-panel-expanded --expanded true|false
ControlCenterCli set-correction-section-expanded --section display|mouse|fov --expanded true|false
ControlCenterCli move-control-center --left X --top Y
ControlCenterCli minimize-control-center
ControlCenterCli restore-control-center
ControlCenterCli open-quick-filter-wheel [--window-handle 0x123456]
ControlCenterCli close-quick-filter-wheel
ControlCenterCli toggle-quick-filter --filter display|mouse|fov
ControlCenterCli show-developer-graph
ControlCenterCli hide-developer-graph
ControlCenterCli open-local-data-folder
ControlCenterCli open-test-videos-folder
ControlCenterCli show-emergency-curtain
ControlCenterCli hide-emergency-curtain
```

## AI 대화

Windows PowerShell에서 API 키를 입력한 뒤 같은 창에서 Control Center를 시작합니다. 키는 현재 PowerShell 프로세스와 그 하위 프로세스에서만 사용됩니다.

```powershell
$key = Read-Host "OpenAI API key" -AsSecureString
$env:OPENAI_API_KEY = [System.Net.NetworkCredential]::new('', $key).Password
& .\src\Run-ControlCenter.cmd
```

**AI 대화** 탭에서 메시지를 입력하거나 **말하기**로 받아쓴 뒤 **보내기**를 누릅니다. 음성 인식은 Windows에 설치된 한국어 또는 영어 인식기를 사용합니다. 앱은 텍스트 메시지, 최근 대화, 현재 보정값과 CLI 명세를 OpenAI Responses API에 보냅니다. 기본 모델은 `gpt-5-mini`이며 필요하면 실행 전에 `OPENAI_MODEL`로 지정할 수 있습니다.

예를 들어 “FOV를 조금 더 넓게 해줘”라고 입력하면 제안된 CLI 명령의 `command`와 `arguments`가 JSON으로 표시됩니다. **JSON 저장**으로 같은 내용을 파일로 내보낼 수 있습니다. **제안 적용**을 누르면 기존 명령 처리기가 값의 범위를 검사하고 적용합니다. 화면·마우스·FOV 보정 명령을 적용할 수 있으며, 나머지 CLI 기능은 대화에서 사용법을 안내받을 수 있습니다.

## 누적 자동맞춤

같은 경로의 영상과 입력 기록, 분석 버전이 그대로면 기존 자동 저장 결과를 불러옵니다. ‘최근 분석 결과 JSON 저장’으로 내보낸 복사본도 자동맞춤에 추가할 수 있습니다.

자동맞춤의 ‘분석 JSON 여러 개 추가’에서 선택한 결과 중 새 분석만 누적합니다. 같은 경로의 JSON을 다시 선택하면 최신 내용으로 교체합니다. 원본 영상 경로·영상 길이·마우스 속도 단위·샘플이 같은 결과는 파일명이 달라도 한 번만 집계합니다. 목록은 대상 창을 변경하거나 ‘누적 초기화’를 누르면 비워집니다. 초기화는 현재 보정값을 유지합니다.

영상 길이와 관계없이 각 고유 결과에서 지표를 한 번 계산합니다. FOV 추정값은 신뢰도로 가중합니다. 마우스 속도 단위가 서로 다른 결과는 함께 적용하지 않습니다. 읽기 실패 시 기존 목록이 유지됩니다.

학습률 기반 적응, 영상 길이와 멀미 정도에 따른 가중치는 추후 설계안으로 정리했습니다. [누적 자동맞춤 설계안](../AUTO_FIT_OPTIONS.md)
