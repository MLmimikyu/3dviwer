import argparse
import sys
from time import perf_counter

from . import AnalysisError, analyze
from .video import Timings


def main():
    parser = argparse.ArgumentParser(prog="fov")
    commands = parser.add_subparsers(dest="command", required=True)
    command = commands.add_parser("analyze")
    command.add_argument("video")
    command.add_argument("--config")
    command.add_argument("--timings", action="store_true", help="Write timings to stderr.")
    args = parser.parse_args()
    timings = Timings()
    started = perf_counter()
    try:
        label = analyze(args.video, config=args.config, timings=timings)
    except AnalysisError as error:
        print(f"fov: {error}", file=sys.stderr)
        return 1
    finally:
        if args.timings:
            print(f"total={perf_counter() - started:.3f}s decode={timings.decode:.3f}s "
                  f"tracking={timings.tracking:.3f}s fit={timings.fitting:.3f}s", file=sys.stderr)
    print(label)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
