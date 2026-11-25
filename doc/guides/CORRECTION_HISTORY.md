# ■ 설정 변경 기록

[프로젝트 홈](../../README.md) · [사용 설명서](../USER_GUIDE.md) · [통합 제어 센터](CONTROL_CENTER.md)

실제로 게임에 적용된 보정 설정을 시각과 함께 남기고 **기록** 탭에서 최근 순으로 보여줍니다. 보정은 켜져 있을 때만 적용되므로, 보정을 켜는 순간과 켜진 동안 바꾼 설정만 기록합니다. 화면에 실제로 나타나는 보정량은 기록하지 않습니다. 기록은 이 PC의 Windows 사용자 폴더에만 저장되며 앱을 다시 켜도 유지됩니다.

## 기록하는 항목

| 분류 | 설정 |
| --- | --- |
| 화면 | 밝기 보정 강도, 밝기 판정 기준, 색상 모드, 중앙 기준점 |
| 마우스 | 절대 속도 상한, 절대 감도, 부드러움 |
| FOV | 최대 시야 축소, 최대 효과 속도, 기본 비네트, 이동 키 반영 |

## 기록 방식

- **보정을 켤 때**: 그 보정에 적용되는 수치 전체를 한 줄로 남깁니다. 끌 때는 남기지 않습니다.
- **켜진 동안 바꿀 때**: 값이 바뀐 **처음 시각**에 한 줄만 남습니다. 슬라이더를 끄는 동안 값이 계속 바뀌면, 값이 1초 동안 멈춘 뒤 처음 움직인 시각으로 기록합니다.
- **꺼진 동안 바꿀 때**: 게임에 적용되지 않으므로 따로 남기지 않습니다. 바꾼 값은 다음에 켤 때의 수치에 나타납니다.
- 수치는 앱에 보이는 단위 그대로 `이전 값 → 새 값 (변화량)`으로 보여줍니다. 색상 모드처럼 이름으로 고르는 설정은 `이전 → 새 선택`으로 보여줍니다.
- 앱을 켤 때의 값은 기준으로만 쓰고 기록하지 않습니다.
- **기본값으로** 버튼, 자동맞춤, HEX 가져오기, 설정 JSON 불러오기로 값이 바뀌어도 같은 규칙으로 기록합니다.

```text
오늘 · 11.26 (목)
14:06:01  FOV · 최대 시야 축소          35 → 50% (+15)
14:05:42  마우스 · 절대 감도            100 → 80% (-20)
14:03:10  마우스 보정 켬
          절대 속도 상한 3,000 px/s · 절대 감도 100% · 부드러움 0%
```

**기록 삭제**는 확인 후 모든 기록 파일을 지웁니다. 되돌릴 수 없습니다.

## 저장 형식

`%LOCALAPPDATA%\MotionSicknessDetector\history\` 아래에 하루 한 파일(`history-yyyy-MM-dd.jsonl`)로 한 줄에 하나씩 추가합니다. 바뀐 때만 쓰므로 파일이 작습니다. 게임 화면이나 키 입력 내용은 저장하지 않습니다.

```json
{"time":"2026-11-26T14:03:10+09:00","type":"setting","key":"mouse.maxSpeed","label":"절대 속도 상한","value":3000,"previous":5000,"unit":"px/s"}
{"time":"2026-11-26T14:04:02+09:00","type":"setting","key":"screen.mode","label":"색상 모드","value":3,"previous":0,"text":"청색 감소","previousText":"자동 균형"}
{"time":"2026-11-26T14:03:10+09:00","type":"toggle","key":"mouse","label":"마우스 보정","on":true,"text":"절대 속도 상한 3,000 px/s · 절대 감도 100% · 부드러움 0%","values":{"mouse.maxSpeed":3000,"mouse.sensitivity":100,"mouse.smoothing":0}}
```

## 모듈에서 설정 넘기기

외부 모듈은 `IControlCenterMetricsModule`을 구현하면 설정 변경이 기록됩니다. 키는 `분류.이름` 형식이며 저장된 기록이 키를 참조하므로 바꾸지 않습니다. 이름으로 고르는 설정은 `Text`에 표시할 이름을 넣습니다.

```csharp
public IReadOnlyList<ControlCenterMetric> GetSettingMetrics() =>
[
    new("fov.max", "최대 시야 축소", settings.MaxRestrictionPercent, "%"),
    new("fov.keys", "이동 키 반영", settings.ReactToMovementKeys ? 1 : 0, "", settings.ReactToMovementKeys ? "켜짐" : "꺼짐")
];
```

[기록 수집과 기록 탭](../../src/ControlCenter/MainForm.History.cs) · [저장 형식](../../src/ControlCenter/CorrectionHistory.cs) · [모듈 규약](../../src/ControlCenter/Modules/IControlCenterModule.cs)
