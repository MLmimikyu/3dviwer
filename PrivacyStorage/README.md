# PrivacyStorage (FR-27, FR-28)

3D 멀미 감지 프로젝트의 앱들이 함께 쓰는 로컬 데이터 저장 및 개인정보 관리 코드입니다. .NET 8 기본 라이브러리만 사용하며 추가 NuGet 패키지가 필요 없습니다.

| 요구사항 | 구현 |
| --- | --- |
| FR-27 로컬 저장 | `LocalDataStore` — 프로필, 분석 결과, 마우스 속도 기록, 녹화를 `%LOCALAPPDATA%\MotionSicknessDetector`에만 저장 |
| FR-28 동의 | `PrivacyManager.BeginRecording` — 동의가 없으면 묻고, 거부하면 `ConsentRequiredException` |
| FR-28 확인·삭제 | `ViewAllData`, `ExportAllData`, `DeleteRecording`, `DeleteTestResult`, `DeleteMouseLogs`, `DeleteProfile`, `DeleteAllData` |
| FR-28 자동 삭제 | `SetRetentionDays`(기본 7일), `PurgeExpiredRecordings`, `StartAutoPurge` |
| 실시간 데이터 | `MouseSpeedLogger.Record` — 메모리 큐에만 넣고 백그라운드에서 0.5초마다 CSV에 기록 |

`index.json`은 이름 있는 뮤텍스로 보호되어 WindowRecorder와 CalmFilter가 동시에 실행되어도 안전합니다.

## 다른 앱에 추가하기

현재 Windows 앱의 프로젝트 파일에는 이 소스가 연결되어 있지 않습니다. 앱에서 사용하려면 `.csproj`에 다음을 추가합니다.

```xml
<ItemGroup>
  <Compile Include="..\PrivacyStorage\*.cs" Link="PrivacyStorage\%(Filename)%(Extension)" />
</ItemGroup>
```

```csharp
using MotionSickness.Privacy;

var store = new LocalDataStore();
var privacy = new PrivacyManager(store, message =>
    MessageBox.Show(message, "녹화 동의", MessageBoxButtons.YesNo) == DialogResult.Yes);
privacy.StartAutoPurge();
Profile profile = store.GetOrCreateDefaultProfile("기본 사용자");

// 예: CalmFilter의 마우스 훅에서
var mouseLog = new MouseSpeedLogger(store, profile.Id).Start();
mouseLog.RecordDelta(dx, dy, elapsedSeconds);   // 훅 안에서 호출해도 지연 없음
mouseLog.Dispose();                             // 남은 기록 저장
```

## 테스트

```powershell
dotnet run --project ..\..\Tests\PrivacyStorageTests\PrivacyStorageTests.csproj
```

GitHub Actions(`.github/workflows/build.yml`)가 Windows + .NET 8에서 이 테스트와 세 앱의 빌드를 실행합니다.
