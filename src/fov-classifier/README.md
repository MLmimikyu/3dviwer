# 게임 영상 FOV 분류기

고정 수평 FOV의 원근 투영 게임 영상을 CPU에서 분석합니다. 중앙 크롭된 영상도 남은 영역의 수평 FOV를 추정합니다. 영상 영역 가운데가 투영 중심이며 픽셀 종횡비는 1이라고 가정합니다.

```sh
python -m pip install .
fov analyze video.mp4
```

성공하면 표준 출력에 매우 좁음, 좁음, 보통, 넓음, 매우 넓음 중 하나를 출력합니다. 분석에 실패하면 오류를 표준 오류에 출력하고 종료 코드 1을 반환합니다. `--timings`를 지정하면 디코딩, 추적, 적합 시간도 표준 오류에 출력합니다.

`--config settings.json`으로 기본 설정의 일부를 덮어쓸 수 있습니다. `boundaries`의 기본값은 `[65, 80, 95, 110]`이며 각 경계는 다음 등급에 포함됩니다. `masks`는 활성 영상 영역에 대해 0~1로 정규화한 `[왼쪽, 위, 오른쪽, 아래]` 사각형 목록입니다. 기본값은 빈 목록입니다. `mode_radius_degrees`, `minimum_mode_share`, `minimum_segments`의 기본값은 각각 4도, 0.65, 1입니다.

Python에서는 `from fov import AnalysisError, analyze`로 불러와 `analyze("video.mp4")`를 호출합니다. 반환값은 CLI와 같은 레이블이며 분석에 실패하면 `AnalysisError`가 발생합니다.

## Windows 영상분석에서 사용

Windows에 64비트 Python 3.10 이상(3.11 또는 3.12 권장)을 설치한 뒤 저장소 루트에서 한 번 실행합니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\fov-classifier\Install-FovClassifier.ps1
```

설치 스크립트는 `%LOCALAPPDATA%\3dviewr\fov-python`에 CPU OpenCV와 NumPy를 설치하고 확인합니다. 처음 설치할 때는 PyPI에 접속할 수 있어야 합니다. 앱에서는 위험도 분석과 같은 디코더에서 받은 프레임으로 판별합니다. 단독 CLI도 영상 한 번만 읽습니다. 준비가 끝나면 Control Center에서 영상을 분석하고, 자동맞춤에서 해당 분석기록을 엽니다. 자동맞춤에서 **선택한 결과 적용**을 누르면 신뢰도 0.55 이상인 수평 시야각이 FOV 보정 강도에 반영됩니다.

별도 Python 환경을 사용하려면 OpenCV와 NumPy가 설치된 `python.exe`의 전체 경로를 `FOV_CLASSIFIER_PYTHON`에 지정합니다. 마스크나 분류 경계를 변경하려면 `FOV_CLASSIFIER_CONFIG`에 설정 JSON의 전체 경로를 지정합니다.

## 실제 영상으로 GP 잔차 보정 실험

같은 희소 LK 추적과 기하 모델을 사용합니다. GP는 추정 HFOV, 재투영 오차, 흐름 곡률, 추적점 분포를 입력으로 받아 실제 HFOV와 기하 추정각의 차이를 학습합니다. GP는 기하 모델을 통과한 구간에서만 각도를 보정하므로 이동 구간 오수락을 자체적으로 줄이지는 않습니다.

정답을 아는 실제 게임 영상으로 UTF-8 CSV를 만듭니다. `game`은 게임 식별자, `video`는 CSV 기준 경로, `hfov`는 영상의 수평 시야각(도)입니다. `kind`가 없으면 `stationary`로 처리하며, 이동 오수락을 따로 측정할 영상은 `movement`로 적고 `hfov`를 비워둡니다.

```csv
game,video,hfov,kind
game-a,clips/a-turn.mp4,92,stationary
game-a,clips/a-walk.mp4,,movement
```

분류기 디렉터리에서 실행합니다. 평가는 게임 한 개씩을 통째로 제외해 다른 게임의 클립에서만 학습하고, 같은 테스트 클립의 기존 추정과 GP 적용 결과를 비교합니다. 각 반복에서 학습할 유효한 제자리 클립이 다른 게임에 두 개 이상 있어야 합니다.

```sh
python -m fov.gp_workflow evaluate clips.csv
python -m fov.gp_workflow train clips.csv fov-model.npz
```

평가 후 앱에서 시험하려면 실행 전에 `FOV_CLASSIFIER_GP_MODEL`에 모델 파일의 전체 경로를 지정합니다. 모델을 지정하지 않은 실행은 기존 기하 추정 결과를 사용합니다. 보정 폭이 15°를 넘거나 예측 표준편차가 5°를 넘으면 기하 결과를 사용합니다. 적용된 보정값은 `analysis.fov.score`에 도 단위로 기록되고 `uncertaintyDegrees`에 GP 예측 표준편차가 저장됩니다. 기존 `confidence`는 기하 적합 점수입니다. 이 저장소에는 학습된 모델 파일이 포함되어 있지 않습니다.
