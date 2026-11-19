# 통합 제어 센터

선택한 창을 대상으로 화면 보정, 마우스 보정, 녹화와 분석 기능을 한 UI에서 제어합니다. 위쪽 고정 패널은 불투명하고, 아래로 펼쳐지는 서랍 영역의 빈 배경은 투명합니다. 카드와 조작부는 불투명하게 표시됩니다. 한국어 글자 크기를 키우고 각진 테두리와 블록 포인트를 사용한 도트 스타일을 적용했습니다.

## 메뉴

- **통합보정**: 화면 보정, 마우스 보정, FOV 섹션이 차례로 펼쳐집니다. 각 섹션 제목으로 설정을 접고 펼칠 수 있습니다.
- **화면 보정**과 **마우스 보정**: 현재 동작합니다.
- **FOV**: 시야각 보정 모듈(`FovCorrection`)로 구현되어 있습니다. 동적 시야 제한(비네트)과 권장 게임 FOV 계산을 제공합니다. 자세한 내용은 `FovCorrection/README.md`를 보세요.
- **자동맞춤**: 미완성 기능입니다. 담당 개발자가 구현하면 아래 모듈 규약으로 연결할 수 있습니다.
- **녹화**와 **데이터**: 기존 창 녹화, 영상 분석, 로컬 파일 관리 기능입니다.

## 개발 기능 연결

FOV와 자동맞춤은 실행 중인 기본 기능이 아니라 별도 개발이 필요한 슬롯입니다. Control Center는 시작할 때 실행 파일 옆 `Modules` 폴더에서 DLL을 찾아 기존 UI에 연결합니다. 모듈을 추가한 뒤 `MainForm`을 수정할 필요가 없습니다.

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

모듈을 찾지 못했거나 화면 생성에 실패하면 슬롯에 미완성 또는 연결 오류가 표시됩니다.

## 실행

저장소 루트에서 실행합니다. 이미 실행 중인 이전 버전은 닫은 뒤 실행하세요.

```powershell
dotnet build .\FovCorrection\FovCorrection.csproj -p:Platform=x64
dotnet run --project .\ControlCenter\ControlCenter.csproj -p:Platform=x64
```

첫 줄은 FOV 모듈을 빌드해 `Modules` 폴더에 넣습니다. 건너뛰면 FOV 슬롯이 미완성으로 표시됩니다.
