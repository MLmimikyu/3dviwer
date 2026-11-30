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
- 마우스 입력 시각과 화면 반응을 비교한 인풋렉 추정 및 위험도 반영
- 반복 프레임과 순간 멈춤을 이용한 화면 랙 감지 및 위험도 반영
- 기존 MP4 파일 수동 분석
- 마우스 입력 시각과 방향 없는 시간별 속도 저장
- 영상 분석 결과를 JSON으로 저장하고 다시 열기
- 원본과 입력 기록이 같은 영상의 분석 결과를 로컬 캐시에서 다시 열기

밝기는 8-bit RGB의 Rec. 601 luma(`0.299R + 0.587G + 0.114B`, 0–255)로 측정합니다. 창 가운데 90%를 96px 너비로 축소한 뒤 어두운/밝은 극단 각 5%를 제외한 평균을 사용합니다. CalmFilter의 장면 밝기 판정과 동일한 정의와 전처리입니다.

## 실행

통합 제어 센터에서는 **녹화** 탭을 엽니다. 단독 실행은 저장소 루트에서 아래 명령을 사용합니다.

```powershell
dotnet run --project .\src\WindowRecorder\WindowRecorder.csproj -p:Platform=x64
```

## 배포 파일 만들기

Windows의 FOV 분류기는 [전용 Python 환경](../../src/fov-classifier/README.md#windows-영상분석에서-사용)을 사용합니다. 배포 폴더에 들어 있는 `fov-classifier\Install-FovClassifier.ps1`을 실행해 환경을 한 번 준비합니다.

```powershell
dotnet publish .\src\WindowRecorder\WindowRecorder.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

출력은 `src\WindowRecorder\bin\x64\Release\net8.0-windows\win-x64\publish`에 생성됩니다. 실행 파일과 함께 `fov-classifier` 폴더를 배포합니다.

## 참고

- 녹화할 창을 최소화하면 Windows가 해당 창의 프레임 제공을 중단할 수 있습니다.
- Windows N/KN 에디션에서는 Microsoft Media Feature Pack이 필요할 수 있습니다.
- 시스템 소리와 마이크는 현재 녹음하지 않습니다.
- 분석 점수는 영상 기반의 상대적 휴리스틱 지표이며 의학적 진단 결과가 아닙니다.
- 새 녹화는 MP4 옆에 마우스 클릭·이동 시각(`.inputs.json`)과 시간별 마우스 속력 및 단위(`.mouse-speed.json`)를 저장합니다. 키보드 입력과 마우스 방향은 수집·저장하지 않습니다. 이전 입력 파일은 자동으로 수정되지 않으며, 이전 속도 파일의 방향과 키 상태 필드는 무시합니다. 입력 기록이 없는 영상도 위험도와 FOV를 분석할 수 있습니다.

## 테스트 영상

**데이터 → 기존 영상 분석**에서 `test-videos/recording-2026-10-15-13-13-51.mp4`를 열어 분석 기능을 시험합니다. [테스트 영상 폴더](../../test-videos/)

## 분석 JSON의 FOV 값

영상분석은 원본을 한 번 디코딩해 위험도를 계산하고, 필요한 회색조 프레임은 FOV 분류기에 메모리로 전달합니다. FOV 분류기는 원본 파일을 다시 읽지 않으며 프레임 사본을 저장하지 않습니다. 받은 프레임에서 1–3초짜리 회전 후보를 최대 6개 고릅니다. CPU에서 희소 LK 추적을 수행하고 여러 프레임 쌍에 공통 초점거리를 맞춰 수평 FOV를 추정합니다. 유효한 결과는 기존 `analysis.fov`에 저장합니다.

```json
{
  "label": "넓음",
  "score": 107.8,
  "modelVersion": "shared-rotation-v1",
  "confidence": 0.89
}
```

점수는 수평 각도이며 레이블 경계는 기본 65°, 80°, 95°, 110°입니다. 자동맞춤에서 이 분석기록을 열고 **선택한 결과 적용**을 누르면 신뢰도 기준을 통과한 각도에 맞춰 FOV 보정 강도를 설정합니다. 기존 `horizontal-yaw-v1` 분석기록도 계속 사용할 수 있습니다. 유효한 FOV가 없으면 밝기·색상·마우스 설정만 계산합니다.

기존 배열 형식의 마우스 속도 JSON도 읽습니다. 단위가 없는 이전 배열은 `px/s`로 읽습니다.
