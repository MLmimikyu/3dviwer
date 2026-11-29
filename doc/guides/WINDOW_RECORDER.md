# ■ 창 녹화와 분석 · Window Recorder

[프로젝트 홈](../../README.md) · [사용 설명서](../USER_GUIDE.md) · [아키텍처](../ARCHITECTURE.md)

Windows에서 선택한 창을 MP4(H.264)로 녹화하고, 영상의 움직임과 밝기 변화로 위험도 타임라인을 만듭니다.

## 기능

- 특정 창 선택 및 목록 새로고침
- 마우스 커서 포함 여부 선택
- 단독 앱에서 `F8`로 녹화 시작, `F9`로 일시정지·계속, `F10`으로 녹화 정지 및 저장
- 화면 버튼으로 시작, 일시정지, 정지
- 녹화 완료 직후 로컬 자동 분석
- 카메라 이동, 회전, 흔들림, 밝기 급변 기반의 3D 멀미 위험도
- 위험도 색상 타임라인과 고위험 구간/주요 원인 목록
- 그래프 클릭 시 해당 시간, 위험도, 인풋렉 및 화면 랙 수치 표시
- 최근 2초간 반복되는 흔들림과 위험 봉우리의 누적 자극 반영
- 입력 시각과 화면 반응을 비교한 인풋렉 추정 및 위험도 반영
- 반복 프레임과 순간 멈춤을 이용한 화면 랙 감지 및 위험도 반영
- 기존 MP4 파일 수동 분석
- 입력 시각과 시간별 마우스 속도 저장
- 영상 분석 결과를 JSON으로 저장하고 다시 열기
- 원본과 입력 기록이 같은 영상의 분석 결과를 로컬 캐시에서 다시 열기

밝기는 8-bit RGB의 Rec. 601 luma(`0.299R + 0.587G + 0.114B`, 0–255)로 측정합니다. 창 가운데 90%를 96px 너비로 축소한 뒤 어두운/밝은 극단 각 5%를 제외한 평균을 사용합니다. CalmFilter의 장면 밝기 판정과 동일한 정의와 전처리입니다.

## 실행

통합 제어 센터에서는 **녹화** 탭을 엽니다. 단독 실행은 저장소 루트에서 아래 명령을 사용합니다.

```powershell
dotnet run --project .\src\WindowRecorder\WindowRecorder.csproj -p:Platform=x64
```

## 배포 파일 만들기

로컬 FOV 판별기를 빌드하려면 x64용 Visual Studio C++ Build Tools 또는 MinGW-w64 GCC가 필요합니다. 특정 컴파일러를 사용하려면 `FOV_ESTIMATOR_CXX`를 실행 파일 경로로 설정합니다. 컴파일러가 없는 개발 환경에서는 영상 분석 기능을 빌드할 수 있으며, 아래 배포 명령은 판별기 포함을 확인합니다.

```powershell
dotnet publish .\src\WindowRecorder\WindowRecorder.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:RequireFovEstimator=true
```

출력은 `src\WindowRecorder\bin\x64\Release\net8.0-windows\win-x64\publish`에 생성됩니다. `FovEstimator.exe`를 앱 실행 파일과 함께 배포합니다.

## 참고

- 녹화할 창을 최소화하면 Windows가 해당 창의 프레임 제공을 중단할 수 있습니다.
- Windows N/KN 에디션에서는 Microsoft Media Feature Pack이 필요할 수 있습니다.
- 시스템 소리와 마이크는 현재 녹음하지 않습니다.
- 분석 점수는 영상 기반의 상대적 휴리스틱 지표이며 의학적 진단 결과가 아닙니다.
- MP4 옆에 입력 시각(`.inputs.json`)과 마우스 속도(`.mouse-speed.json`)를 저장합니다. 속도 파일에는 단위(`px/s` 또는 `counts/s`)와 시간별 속도 샘플을 기록합니다. Raw Input을 사용하는 새 녹화에는 좌우 둘러보기 검증에 필요한 이동량과 이동 키 상태도 같은 파일에 저장합니다. 입력 기록이 없는 영상도 위험도 분석을 할 수 있습니다.

## 테스트 영상

**데이터 → 기존 영상 분석**에서 `test-videos/recording-2026-10-15-13-13-51.mp4`를 열어 분석 기능을 시험합니다. [테스트 영상 폴더](../../test-videos/)

## 분석 JSON의 FOV 값

일반 영상 분석 중 이동 입력이 없고 마우스 이동이 가로 방향에 집중된 구간을 자동으로 찾습니다. 방향과 이동 상태 기록을 함께 갖춘 녹화가 대상입니다. 이 근거가 없는 영상도 일반 위험도 분석에 사용할 수 있습니다. 후보 프레임은 가로 최대 384픽셀의 흑백으로 줄이고, 추적한 특징점 좌표만 C++ 판별기에 전달합니다. 영상이나 프레임 사본을 추가로 저장하지 않습니다.

판별기는 카메라가 수평으로 회전할 때 생기는 영상 변형에 맞는 가로 시야각을 추정합니다. 저장되는 `analysis.fov`의 예는 다음과 같습니다.

```json
{
  "label": "넓음",
  "score": 107.8,
  "modelVersion": "horizontal-yaw-v1",
  "confidence": 0.89
}
```

가로 시야각을 도 단위로 저장하며, 라벨 경계는 65°, 80°, 100°, 115°입니다. 이동이 섞였거나 입력 기록·특징점이 부족하면 추정값을 건너뜁니다. 기존 JSON의 기본값 ‘보통 · 0’은 그대로 읽을 수 있으며 중앙 확대 자동맞춤에는 사용하지 않습니다.

기존 배열 형식의 마우스 속도 JSON도 읽습니다. 단위가 없는 이전 배열은 `px/s`로 읽습니다.
