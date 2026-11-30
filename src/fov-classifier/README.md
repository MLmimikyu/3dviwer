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
