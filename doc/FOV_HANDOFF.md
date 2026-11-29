# FOV 개발 핸드오프

[시행착오 보고서](FOV_EXPERIMENT_REPORT.md) · [녹화와 분석](guides/WINDOW_RECORDER.md)

## 현재 기능

| 구성 | 위치와 역할 |
| --- | --- |
| 실시간 보정 | [FOV 엔진](../src/FovCorrection/FovEngine.cs)이 중앙 확대·주변 압축, 선명도, 동적 비네트를 제어한다. GPU 경로는 Windows Graphics Capture와 Direct3D 11을 쓴다. [오버레이](../src/FovCorrection/WarpOverlay.cs)는 클릭과 휠을 통과시킨다. |
| 후보 추출 | [입력 기록](../src/WindowRecorder/InputEventMonitor.cs)과 [구간 추출](../src/WindowRecorder/FovLookSegments.cs)이 이동 키, 휠, 클릭, 마우스 방향을 바탕으로 후보를 거른다. OpenCV로 가로 최대 384픽셀의 흑백 프레임을 만들고 특징점의 왕복 추적을 검사한다. |
| FOV 판별 | 약 85KB의 [C++ 실행 파일](../src/FovEstimator/Main.cpp)이 특징점 쌍을 수평 회전 투영 모형에 맞춘다. 추적과 일관성이 충분할 때 가로 각도와 신뢰도를 반환한다. |
| 자동맞춤 | [계산 코드](../src/ControlCenter/CorrectionAutoFit.cs)가 정규화한 밝기·색상·마우스 지표와 가로 FOV 추정값을 반영한다. 유효한 FOV가 없으면 현재 확대값을 사용한다. |
| 앱 구조 | 직접 프로젝트 참조와 독립 실행 진입점을 유지한다. .NET 빌드는 참조용 DLL과 독립 실행용 EXE를 함께 만든다. C++ 판별기는 앱 옆의 별도 실행 파일이다. |

## 실행과 확인

- 개발 실행은 저장소 루트에서 `./src/Run-ControlCenter.cmd`를 사용한다. 이 배치는 .NET 8 x64 SDK와 앱 전용 사용자 폴더의 C++ 도구를 찾는다.
- 판별기 포함 빌드는 `dotnet build ./src/ControlCenter/ControlCenter.csproj -c Release -p:Platform=x64 -p:RequireFovEstimator=true`로 확인한다. 완성된 출력에서 FovEstimator.exe가 앱 옆에 있어야 한다.
- 분석 캐시는 버전 4다. 방향·이동 기록이 없는 영상은 일반 위험도를 분석하며 새 FOV 판별을 건너뛴다. FOV 분석은 별도의 화면이나 조작 없이 실행한다.
- 분석 JSON의 analysis.fov.score는 가로 각도다. 게임 설정 메뉴의 각도 축을 확인한 뒤 학습 라벨을 만든다.

## 다음 단계

1. 서로 다른 지형·조명·게임에서 카메라 위치를 고정하고 제자리 좌우 회전만 수집한다. WASD 이동 장면은 FOV 추정과 학습에서 제외한다. 장소를 바꿀 때는 각각 새 샘플로 시작한다.
2. OpenCV의 수평 방향 일관성, 특징점 분포, 회전 모형 잔차와 입력 기록을 함께 사용한다. 영상만 사용하는 방식은 평행 이동, 줌, 흔들림, HUD의 오판을 별도로 측정한다.
3. 가로 FOV를 확인해 라벨을 만들고 프레임이 아닌 월드·게임으로 학습과 검증을 나눈다. 기하 모델을 기준으로 Optical Flow 기반 CNN의 오차 보정 효과를 검증한 뒤, 영상별 추정값을 베이지안 방식으로 통합한다. [6단계 계획](FOV_EXPERIMENT_REPORT.md#6단계-개발-계획)
4. 현재 파일럿 자료는 Minecraft 한 월드의 세 클립이다. 영상은 사용자 앱 데이터 폴더의 3dviewr/fov-training에 있다. 별도 Fabric 수집기는 컴파일했지만 공식 런처에서 프로필을 선택하지 못해 실행과 추가 수집을 검증하지 못했다.
