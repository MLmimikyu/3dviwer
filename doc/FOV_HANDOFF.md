# FOV 개발 핸드오프

[시행착오 보고서](FOV_EXPERIMENT_REPORT.md) · [녹화와 분석](guides/WINDOW_RECORDER.md)

## 현재 기능

| 구성 | 위치와 역할 |
| --- | --- |
| 실시간 보정 | [FOV 엔진](../src/FovCorrection/FovEngine.cs)이 중앙 확대·주변 압축, 선명도, 동적 비네트를 제어한다. GPU 경로는 Windows Graphics Capture와 Direct3D 11을 쓴다. [오버레이](../src/FovCorrection/WarpOverlay.cs)는 클릭과 휠을 통과시킨다. |
| 후보 추출 | [영상 기반 분류기](../src/fov-classifier/README.md)가 저해상도에서 1–3초짜리 회전 후보를 골라 최대 6개만 정밀 추적한다. 영상 파일만으로 실행한다. |
| FOV 판별 | 후보의 여러 프레임 쌍에 공통 초점거리를 맞추고, 유효한 수평 각도·5단계 레이블·신뢰도를 분석 JSON에 저장한다. |
| 자동맞춤 | [계산 코드](../src/ControlCenter/CorrectionAutoFit.cs)가 정규화한 밝기·색상·마우스 지표와 가로 FOV 추정값을 반영한다. 유효한 FOV가 없으면 현재 확대값을 사용한다. |
| 앱 구조 | 직접 프로젝트 참조와 독립 실행 진입점을 유지한다. .NET 빌드는 참조용 DLL과 독립 실행용 EXE를 함께 만들고 앱 옆에 영상 분류기 코드를 복사한다. |

## 실행과 확인

- Windows에서 [분류기 설치 스크립트](../src/fov-classifier/README.md#windows-영상분석에서-사용)를 한 번 실행한 뒤 저장소 루트에서 `./src/Run-ControlCenter.cmd`를 실행한다.
- 분석 캐시는 버전 6이다. 자동맞춤은 분석 JSON의 `shared-rotation-v1`과 기존 `horizontal-yaw-v1` 결과를 읽으며, 유효한 값이 있으면 FOV 보정 강도가 적용된다.
- 앱은 원본 영상을 한 번 디코딩해 위험도와 FOV에 필요한 프레임을 나눈다. FOV 분류기는 메모리로 프레임을 받고 후보 최대 6개를 보관한다.
- 분석 JSON의 analysis.fov.score는 가로 각도다. 게임 설정 메뉴의 각도 축을 확인한 뒤 학습 라벨을 만든다.

## 다음 단계

1. 서로 다른 지형·조명·게임에서 카메라 위치를 고정하고 제자리 좌우 회전만 수집한다. WASD 이동 장면은 FOV 추정과 학습에서 제외한다. 장소를 바꿀 때는 각각 새 샘플로 시작한다.
2. OpenCV의 수평 방향 일관성, 특징점 분포와 회전 모형 잔차를 함께 사용한다. 영상만 사용하는 방식은 평행 이동, 줌, 흔들림, HUD의 오판을 별도로 측정한다.
3. 가로 FOV를 확인해 라벨을 만들고 프레임이 아닌 월드·게임으로 학습과 검증을 나눈다. 기하 모델을 기준으로 Optical Flow 기반 CNN의 오차 보정 효과를 검증한 뒤, 영상별 추정값을 베이지안 방식으로 통합한다. [6단계 계획](FOV_EXPERIMENT_REPORT.md#6단계-개발-계획)
4. 현재 파일럿 자료는 Minecraft 한 월드의 세 클립이다. 영상은 사용자 앱 데이터 폴더의 3dviewr/fov-training에 있다. 별도 Fabric 수집기는 컴파일했지만 공식 런처에서 프로필을 선택하지 못해 실행과 추가 수집을 검증하지 못했다.
