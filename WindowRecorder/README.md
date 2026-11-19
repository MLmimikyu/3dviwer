# 창 녹화기

Windows에서 선택한 창을 MP4(H.264)로 녹화하는 C# WinForms 프로그램입니다.

## 기능

- 특정 창 선택 및 목록 새로고침
- 마우스 커서 포함 여부 선택
- `F8`: 녹화 시작
- `F9`: 일시정지/계속
- `F10`: 녹화 정지 및 MP4 저장
- 화면 버튼으로 시작, 일시정지, 정지
- 녹화 완료 직후 로컬 자동 분석
- 카메라 이동, 회전, 흔들림, 밝기 급변 기반의 3D 멀미 위험도
- 위험도 색상 타임라인과 고위험 구간/주요 원인 목록
- 그래프 클릭 시 해당 시간, 위험도, 인풋렉 및 화면 랙 수치 표시
- 최근 2초간 반복되는 흔들림과 위험 봉우리의 누적 자극 반영
- 입력 시각과 화면 반응을 비교한 인풋렉 추정 및 위험도 반영
- 반복 프레임과 순간 멈춤을 이용한 화면 랙 감지 및 위험도 반영
- 기존 MP4 파일 수동 분석
- 녹화 중 마우스 이동 방향과 이동 키 사용 구간 저장
- 이동 키를 사용하지 않고 좌우로 시점을 돌린 후보 구간 추출 및 저해상도 영상 저장
- 영상 분석 결과를 JSON으로 저장하고 다시 열기

밝기는 8-bit RGB의 Rec. 601 luma(`0.299R + 0.587G + 0.114B`, 0–255)로 측정합니다. 창 가운데 90%를 96px 너비로 축소한 뒤 어두운/밝은 극단 각 5%를 제외한 평균을 사용합니다. CalmFilter의 장면 밝기 판정과 동일한 정의와 전처리입니다.

## 실행

```powershell
dotnet run --project .\WindowRecorder.csproj
```

## 배포 파일 만들기

```powershell
dotnet publish .\WindowRecorder.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

출력은 `bin\x64\Release\net8.0-windows\win-x64\publish`에 생성됩니다.

## 참고

- 녹화할 창을 최소화하면 Windows가 해당 창의 프레임 제공을 중단할 수 있습니다.
- Windows N/KN 에디션에서는 Microsoft Media Feature Pack이 필요할 수 있습니다.
- 시스템 소리와 마이크는 현재 녹음하지 않습니다.
- 분석 점수는 영상 기반의 상대적 휴리스틱 지표이며 의학적 진단 결과가 아닙니다.
- MP4 옆에 입력 시각(`.inputs.json`), 마우스 속도(`.mouse-speed.json`), 방향과 이동 키 사용 구간(`.look-input.json`)이 저장됩니다. 개별 키의 이름이나 입력 문자열은 저장하지 않습니다.
- 좌우 시점 이동은 가로 마우스 입력과 가로 화면 움직임이 겹치고 이동 키(WASD, 방향키, Space)를 사용하지 않은 구간을 후보로 잡습니다. 방향 기록이 없는 기존 녹화는 원래 영상 분석 기능을 이용할 수 있습니다.

## FOV 모델 입력

분석 결과 JSON의 `analysis.lookSegments` 목록에는 후보 구간의 시작·끝 초, 마우스 방향(`left`, `right`, `left-right`), `clipPath`가 들어 있습니다. 클립은 입력 영상 옆 `.look-clips` 디렉터리에 MJPEG AVI로 저장되며, 원본 비율을 유지해 긴 변을 최대 320px, 프레임률을 최대 10fps로 줄입니다.

사용자 모델이 분류한 결과를 같은 JSON의 `analysis.fovClassification`에 기록하면 분석 결과와 자동맞춤에서 읽을 수 있습니다. 수치 예측을 제공하는 모델은 가로 시야각을 도 단위로 `analysis.fovDegrees`에 기록할 수 있습니다.

## 테스트 영상

저장소의 `test-videos/recording-2026-10-15-13-13-51.mp4`를 **기존 MP4 분석** 버튼으로 불러오면 분석 기능을 시험할 수 있습니다.
