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

```powershell
dotnet publish .\src\WindowRecorder\WindowRecorder.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

출력은 `src\WindowRecorder\bin\x64\Release\net8.0-windows\win-x64\publish`에 생성됩니다.

## 참고

- 녹화할 창을 최소화하면 Windows가 해당 창의 프레임 제공을 중단할 수 있습니다.
- Windows N/KN 에디션에서는 Microsoft Media Feature Pack이 필요할 수 있습니다.
- 시스템 소리와 마이크는 현재 녹음하지 않습니다.
- 분석 점수는 영상 기반의 상대적 휴리스틱 지표이며 의학적 진단 결과가 아닙니다.
- MP4 옆에 입력 시각(`.inputs.json`)과 마우스 속도(`.mouse-speed.json`)를 저장합니다. 속도 파일에는 단위(`px/s` 또는 `counts/s`)와 시간별 속도 샘플을 기록합니다. 입력 기록이 없는 영상도 분석할 수 있습니다.

## 테스트 영상

**데이터 → 기존 영상 분석**에서 `test-videos/recording-2026-10-15-13-13-51.mp4`를 열어 분석 기능을 시험합니다. [테스트 영상 폴더](../../test-videos/)

## 분석 JSON의 FOV 값

분석 결과 출력 JSON에는 `analysis.fov`를 포함합니다. 현재는 모든 분석 결과를 라벨 ‘보통’, 점수 0으로 초기화합니다. 기존 JSON에 이 필드가 없거나 null이면 같은 기본값으로 읽습니다.

```json
{
  "label": "보통",
  "score": 0,
  "modelVersion": null
}
```

라벨은 ‘매우 좁음’, ‘좁음’, ‘보통’, ‘넓음’, ‘매우 넓음’이며 `FovLabels`에 정의되어 있습니다. 점수는 모델의 원점수를 담는 선택 숫자입니다. 점수 척도, 라벨 경계, 보정량 변환은 외부 모델 규약이 정해진 뒤 연결합니다. 현재 기본값 0과 ‘보통’은 외부 모델을 연결하기 전의 임시 값입니다. 점수 0으로부터 라벨을 계산하는 경계 규칙은 아직 정하지 않았습니다.

외부 코드가 분석 JSON에 기록한 FOV 값은 `VideoAnalysisFile.Load`에서 `VideoAnalysis.Fov`로 읽습니다. `VideoAnalysisFile.Save`로 저장할 때도 같은 필드를 보존합니다. 영상 처리와 모델 실행의 연결 방식은 해당 코드가 준비된 후 정합니다.

기존 배열 형식의 마우스 속도 JSON도 읽습니다. 단위가 없는 이전 배열은 기존 호환 규칙에 따라 `px/s`로 읽습니다. 이동 방향 기록 파일은 새로 생성하거나 분석에 사용하지 않습니다. 이미 저장된 파일은 그대로 남습니다.
