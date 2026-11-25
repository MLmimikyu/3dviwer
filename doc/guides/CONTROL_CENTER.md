# ■ 통합 제어 센터

[프로젝트 홈](../../README.md) · [사용 설명서](../USER_GUIDE.md) · [아키텍처](../ARCHITECTURE.md)

선택한 창을 대상으로 보정, 녹화와 분석을 한 UI에서 제어합니다. 네이비 패널과 민트색 포인트를 사용하고, 상단 탭을 누르면 아래로 설정 카드가 펼쳐집니다.

## 메뉴

| 탭 | 기능 |
| --- | --- |
| 통합보정 | 화면 보정, 마우스 보정, 동적 시야 제한을 개별로 설정합니다. 각 섹션은 제목을 눌러 접거나 펼치고, 페이지는 스크롤됩니다. 섹션마다 **기본값으로** 버튼이 있습니다. [FOV 보정](FOV_CORRECTION.md) |
| 녹화 | 선택한 창을 녹화하고 입력 시각과 시간별 마우스 속도를 함께 저장합니다. [창 녹화기](WINDOW_RECORDER.md) |
| 자동맞춤 | 분석 결과를 여러 개 추가해 밝기·색상·마우스를 조절하고, 보정 설정을 HEX 문자열로 공유합니다. |
| 데이터 | 기존 영상 분석과 분석 JSON 열기·저장, 현재 보정 설정 저장·불러오기를 실행합니다. |
| 기록 | 보정을 켤 때의 수치와 켜진 동안 바꾼 설정을 시각과 함께 저장하고 최근 순으로 보여줍니다. [설정 변경 기록](CORRECTION_HISTORY.md) |

자동맞춤은 평균 밝기를 0–255 범위의 임곗값으로 사용합니다. 밝기 분산의 제곱근을 0–100% 필터 감도로 환산하고, 평균 RGB의 편향으로 색상 모드를 고릅니다. 마우스는 입력 속도 1,000/초를 기준으로 평균 속도가 빠를수록 절대 감도를 낮춥니다. 속도 상한은 평균에 표준편차의 두 배를 더한 값에 절대 감도를 곱해 정합니다. 각 값은 설정 UI의 범위로 제한됩니다.

## 개발 기능 연결

Control Center는 시작할 때 실행 파일 옆 `Modules` 폴더에서 DLL을 찾아 기존 슬롯에 연결합니다. `fov` 모듈은 통합보정의 FOV 영역에, `auto-fit` 모듈은 기본 자동맞춤 화면 아래에 표시됩니다.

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

`IControlCenterMetricsModule`도 선택 사항입니다. 구현하면 사용자가 바꾼 모듈 설정값이 **기록** 탭에 함께 저장됩니다. [설정 변경 기록](CORRECTION_HISTORY.md)

모듈을 찾지 못했거나 화면 생성에 실패하면 슬롯에 미완성 또는 연결 오류가 표시됩니다.

## 실행

저장소 루트에서 실행합니다. `Run-ControlCenter.cmd`가 FOV 모듈을 빌드하고 통합 제어 센터를 실행합니다. 실행 중인 앱은 먼저 닫습니다.

```powershell
.\src\Run-ControlCenter.cmd
```

## 누적 자동맞춤

같은 경로의 영상과 입력 기록, 분석 버전이 그대로면 기존 자동 저장 결과를 불러옵니다. ‘최근 분석 결과 JSON 저장’으로 내보낸 복사본도 자동맞춤에 추가할 수 있습니다.

자동맞춤의 ‘분석 JSON 여러 개 추가’에서 선택한 결과를 기존 목록과 합쳐 다시 적용합니다. 같은 경로의 JSON을 다시 선택하면 최신 내용으로 교체합니다. 원본 영상 경로·영상 길이·마우스 속도 단위·샘플이 같은 결과는 파일명이 달라도 한 번만 집계합니다. 목록은 대상 창을 변경하거나 ‘누적 초기화’를 누르면 비워집니다. 초기화는 현재 보정값을 유지합니다.

밝기·RGB 평균과 밝기·마우스 속도 분산은 샘플이 있는 고유 결과끼리 동일한 가중치로 평균한 뒤 기존 보정식을 적용합니다. 마우스 속도 단위가 서로 다른 결과는 함께 적용하지 않습니다. 읽기 실패 시 새 목록은 반영하지 않습니다.

학습률 기반 적응, 영상 길이와 멀미 정도에 따른 가중치는 추후 설계안으로 정리했습니다. [누적 자동맞춤 설계안](../AUTO_FIT_OPTIONS.md)
