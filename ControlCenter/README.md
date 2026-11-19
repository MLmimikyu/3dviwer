# 통합 제어 센터

선택한 창을 대상으로 화면 보정, 마우스 보정, 녹화와 분석 기능을 한 UI에서 제어합니다. 위쪽 고정 패널은 불투명하고, 아래로 펼쳐지는 서랍 영역의 빈 배경은 투명합니다. 카드와 조작부는 불투명하게 표시됩니다. 한국어 글자 크기를 키우고 각진 테두리와 블록 포인트를 사용한 도트 스타일을 적용했습니다.

[처리 흐름과 코드 구조](../ARCHITECTURE.md)

## 메뉴

- **통합보정**: 화면 보정, 마우스 보정, FOV 섹션이 차례로 펼쳐집니다. 각 섹션 제목으로 설정을 접고 펼칠 수 있습니다.
- **화면 보정**과 **마우스 보정**: 현재 동작합니다.
- **자동맞춤**에서 분석 JSON을 열면 밝기, 색상, 마우스 보정값을 적용합니다. 판별값이 들어 있는 JSON은 FOV에도 반영합니다. 현재 보정 설정을 HEX 문자열로 복사하거나, 붙여 넣은 값을 적용할 수 있습니다.
- **데이터**에서 저장된 영상 분석 JSON을 열면 기존 결과창이 그대로 표시됩니다. 최근 분석은 기본적으로 `%LOCALAPPDATA%\MotionSicknessDetector\analysis`에, 현재 보정 설정은 `settings\current.json`에 저장합니다. **설정 JSON 불러오기**는 기본 파일을 먼저 찾습니다.
- **녹화**에서 새 영상의 마우스 이동 방향을 기록합니다. 분석 때 화면이 좌우로 회전하고 이동 키가 눌리지 않은 구간을 찾아 저해상도 클립으로 저장합니다.

자동맞춤은 평균 밝기를 0–255 범위의 임곗값으로 사용합니다. 밝기 분산의 제곱근을 0–100% 필터 감도로 환산하고, 평균 RGB의 편향으로 색상 모드를 고릅니다. 마우스는 입력 속도 1,000/초를 기준으로 평균 속도가 빠를수록 절대 감도를 낮춥니다. 속도 상한은 평균에 표준편차의 두 배를 더한 값에 절대 감도를 곱해 정합니다. 각 값은 설정 UI의 범위로 제한됩니다.

## 로컬 FOV 모델 연결

분석 결과를 JSON으로 저장한 뒤 `analysis.lookSegments`의 `clipPath`를 모델에 입력합니다. 모델이 저장한 `analysis.fovClassification` (`narrow`, `medium`, `wide` 또는 표시할 문자열)이나 `analysis.fovDegrees` (0° 초과 180° 미만의 수평 FOV)를 자동맞춤에서 읽습니다. 두 필드를 모두 넣을 수 있습니다.

## 개발 기능 연결

Control Center는 시작할 때 실행 파일 옆 `Modules` 폴더에서 DLL을 찾습니다. `fov` 모듈이 `IControlCenterFovSettings`를 구현하면 자동맞춤, JSON, HEX에서 읽은 FOV 설정과 대상 창 핸들을 전달받습니다. 기존 `auto-fit` 모듈은 기본 자동맞춤 화면 아래에 표시됩니다.

1. `net8.0-windows` 및 WinForms를 대상으로 하는 Class Library 프로젝트를 만듭니다.
2. 프로젝트에서 `ControlCenter.csproj`를 참조하고 `IControlCenterModule`을 구현합니다.
3. FOV는 `Id`를 `fov`, 자동맞춤은 `auto-fit`으로 지정합니다.
4. 빌드한 DLL과 필요한 종속 DLL을 실행 파일 옆 `Modules` 폴더에 복사하고 앱을 다시 시작합니다.

```csharp
using ControlCenter.Modules;

public sealed class FovModule : IControlCenterModule, IControlCenterCorrectionModule
{
    private bool enabled;

    public string Id => "fov"; // 자동맞춤 슬롯은 "auto-fit"
    public string DisplayName => "FOV 보정";
    public bool IsEnabled => enabled;

    public void SetEnabled(bool value) => enabled = value;

    public Control CreateView(ControlCenterModuleContext context)
    {
        var view = new Panel();
        var target = context.TargetWindowHandle is IntPtr handle
            ? $"선택된 창: {handle}"
            : "대상 창이 선택되지 않았습니다.";
        view.Controls.Add(new Label { Text = target, AutoSize = true, Location = new Point(12, 12) });
        // 이곳에 실제 FOV 설정 UI와 동작을 구현합니다.
        return view;
    }
}
```

`IControlCenterCorrectionModule`은 선택 사항입니다. 화면 보정과 마우스 보정도 이 규약을 사용합니다. 외부 모듈에서 구현하면 상단의 전체 ON/OFF 버튼이 `SetEnabled`를 호출하고, `IsEnabled`를 읽어 버튼 상태를 갱신합니다. 구현하지 않으면 모듈 자체 UI에서 기능을 제어하면 됩니다. `CreateView`에는 현재 선택된 창의 HWND가 전달되며, 대상 창이 바뀌면 새 컨텍스트로 화면을 다시 만듭니다.

FOV 모듈을 설치하기 전에는 통합보정 FOV 섹션에 분석에서 읽은 값이 표시됩니다.

## 실행

저장소 루트에서 실행합니다. 이미 실행 중인 이전 버전은 닫은 뒤 실행하세요.

```powershell
dotnet run --project .\ControlCenter\ControlCenter.csproj -p:Platform=x64
```
