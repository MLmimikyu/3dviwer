"""Machine-readable interface used by WindowRecorder."""

import argparse
import json
import sys

from . import AnalysisError, _analyze_frames, _analyze_result
from .classify import InsufficientRotation
from .video import pipe_frames

MODEL_VERSION = "shared-rotation-v1"


def main(argv=None):
    parser = argparse.ArgumentParser()
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("video", nargs="?")
    source.add_argument("--frames", action="store_true")
    parser.add_argument("--config")
    args = parser.parse_args(argv)
    try:
        if args.frames:
            result = _analyze_frames(pipe_frames(sys.stdin.buffer), config=args.config)
        else:
            result = _analyze_result(args.video, config=args.config)
    except InsufficientRotation as error:
        payload = {"status": "insufficient", "message": str(error)}
    except AnalysisError as error:
        print(f"fov: {error}", file=sys.stderr)
        return 1
    else:
        payload = {
            "status": "ok",
            "label": result.label,
            "score": result.degrees,
            "modelVersion": MODEL_VERSION,
            "confidence": result.confidence,
        }
    print(json.dumps(payload, allow_nan=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
