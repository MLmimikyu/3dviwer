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
- 녹화 중 마우스 이동 방향 저장
- 영상 분석 결과를 JSON으로 저장하고 다시 열기
- 원본과 입력 기록이 같은 영상의 분석 결과를 로컬 캐시에서 다시 열기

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
- MP4 옆에 입력 시각(`.inputs.json`), 마우스 속도(`.mouse-speed.json`), 방향(`.look-input.json`)을 저장합니다. `.look-input.json`에는 시간과 상대 이동량 `dx`, `dy`가 들어 있습니다. 입력 기록이 없는 영상도 분석할 수 있습니다.

## 테스트 영상

저장소의 `test-videos/recording-2026-10-15-13-13-51.mp4`를 **기존 MP4 분석** 버튼으로 불러오면 분석 기능을 시험할 수 있습니다.

## 외부 FOV 판별 연결 준비

분석 결과의 `analysis.fov`는 선택 항목입니다. 기존 JSON은 이 필드 없이 읽을 수 있고, 판별 전에는 필드를 생략합니다. 값이 있으면 다음 구조로 저장합니다.

```json
{
  "label": "보통",
  "score": null,
  "modelVersion": null
}
```

라벨은 ‘매우 좁음’, ‘좁음’, ‘보통’, ‘넓음’, ‘매우 넓음’이며 `FovLabels`에 정의되어 있습니다. 점수는 모델의 원점수를 담는 선택 숫자입니다. 점수 척도, 라벨 경계, 보정량 변환은 외부 모델 규약이 정해진 뒤 연결합니다. 유효 구간이 없거나 판별하지 못하면 FOV 결과를 비워 두며 ‘보통’으로 채우지 않습니다.

제공할 파이프라인은 `IFovAnalysisProvider.AnalyzeAsync(videoPath, cancellationToken)`를 구현합니다. 파이프라인에서 정지 상태의 좌우 둘러보기 구간을 추출하고 저화질 영상으로 변환한 뒤 로컬 모델을 실행합니다. 반환한 `FovPrediction`을 `analysis with { Fov = prediction }`으로 넣고 `VideoAnalysisFile.Save`를 호출하면 분석 JSON에 함께 저장됩니다. 현재 자동 실행은 연결되어 있지 않습니다. 연결 시 모델 버전을 캐시 키에 반영하고, 기존 캐시의 FOV 누락 결과도 재판별해야 합니다.
