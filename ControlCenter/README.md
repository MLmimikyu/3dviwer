# 통합 제어 센터

기존 앱 창을 내부에 끼워 넣지 않고, ControlCenter의 새 UI에서 기존 보정·녹화·분석 로직을 직접 제어합니다. 창은 화면 오른쪽 위에 고정되는 작은 반투명 패널로 시작하며, 사용자 지정 `−`, `□`, `×` 버튼을 사용합니다. Windows DWM Acrylic 배경을 적용하고 글자와 컨트롤은 불투명하게 그립니다.

## 메뉴

- **통합보정**: 한 화면에서 밝기·색상 보정, 마우스 최대 속도와 보정 시작/중지, FOV 모듈 슬롯을 제공합니다.
- **녹화**: 처음 선택한 창 하나만 녹화합니다.
- **자동맞춤**: 외부 모듈 슬롯입니다.
- **데이터**: 기존 영상 분석, 로컬 데이터 폴더, 테스트 영상 폴더를 제공합니다.

창을 선택하기 전에는 통합보정·녹화·자동맞춤 메뉴가 비활성화됩니다. 데이터 메뉴는 언제든 열 수 있습니다.

## 외부 모듈

FOV와 자동맞춤 기능은 `ControlCenter.Modules.IControlCenterModule` 구현을 DLL로 빌드해 실행 파일 옆 `Modules` 폴더에 두면 연결됩니다. ID는 FOV가 `fov`, 자동맞춤은 `auto-fit`입니다.

```csharp
public string Id => "fov"; // 또는 "auto-fit"
public string DisplayName => "FOV 보정";
public Control CreateView(ControlCenterModuleContext context) => new MyModuleView(context.TargetWindowHandle);
```

`ControlCenterModuleContext.TargetWindowHandle`은 사용자가 선택한 창의 HWND입니다. 플러그인 프로젝트는 실행 폴더의 `ControlCenter.dll`을 참조하면 됩니다.

## 실행

저장소 루트에서 실행합니다. 이미 실행 중인 이전 버전은 닫은 뒤 실행하세요.

```powershell
dotnet run --project .\ControlCenter\ControlCenter.csproj -p:Platform=x64
```
