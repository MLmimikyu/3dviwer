"""Train and evaluate a Gaussian process that corrects geometric HFOV estimates."""

import argparse
import csv
import json
import math
from dataclasses import dataclass, replace
from pathlib import Path
from time import perf_counter

import numpy as np

from . import AnalysisError, _analyze_result, load_settings
from .classify import Classification, InsufficientRotation, label_for_degrees
from .gp import fit

MODEL_VERSION = "shared-rotation-gp-v1"
MAX_CORRECTION_DEGREES = 15.
MAX_UNCERTAINTY_DEGREES = 5.


@dataclass(frozen=True)
class Observation:
    game: str
    expected: float | None
    baseline: Classification | None
    analysis_seconds: float = 0.


def correct(baseline, model, settings):
    """Keep the geometry estimate if the model cannot support a correction."""
    residual, uncertainty = model.predict(baseline.features)
    degrees = baseline.degrees + residual
    if (not math.isfinite(uncertainty) or not 0 <= uncertainty <= MAX_UNCERTAINTY_DEGREES
            or abs(residual) > MAX_CORRECTION_DEGREES or not 35 <= degrees <= 148):
        return baseline, None
    return replace(baseline, degrees=degrees, label=label_for_degrees(degrees, settings)), uncertainty


def read_observations(manifest, config):
    observations = []
    seen = set()
    with manifest.open(encoding="utf-8-sig", newline="") as source:
        rows = csv.DictReader(source)
        if not {"game", "video", "hfov"}.issubset(rows.fieldnames or []):
            raise ValueError("CSV requires game, video, and hfov columns.")
        for line, row in enumerate(rows, 2):
            game = (row["game"] or "").strip()
            filename = (row["video"] or "").strip()
            kind = (row.get("kind") or "stationary").strip()
            if not game or not filename or kind not in {"stationary", "movement"}:
                raise ValueError(f"Invalid game, video or kind at CSV line {line}.")
            path = (manifest.parent / filename).resolve()
            if path in seen:
                raise ValueError(f"Repeated video at CSV line {line}: {path}")
            seen.add(path)
            expected = None
            if kind == "stationary":
                expected = float(row["hfov"] or "nan")
                if not 0 < expected < 180:
                    raise ValueError(f"Stationary clips require HFOV in degrees at CSV line {line}.")
            began = perf_counter()
            try:
                baseline = _analyze_result(path, config=config)
            except InsufficientRotation:
                baseline = None
            except AnalysisError as error:
                raise AnalysisError(f"{path}: {error}") from error
            observations.append(Observation(game, expected, baseline, perf_counter() - began))
    if not observations:
        raise ValueError("The manifest contains no videos.")
    return observations


def train(observations):
    accepted = [row for row in observations if row.expected is not None and row.baseline is not None]
    if len(accepted) < 2:
        raise ValueError("GP training needs at least two stationary clips with usable geometric estimates.")
    return fit(
        np.asarray([row.baseline.features for row in accepted]),
        np.asarray([row.expected - row.baseline.degrees for row in accepted]),
    )


def metrics(rows, settings):
    if not rows:
        return None
    errors = np.array([prediction.degrees - expected for expected, prediction in rows])
    return {
        "mae_degrees": float(np.mean(np.abs(errors))),
        "rmse_degrees": float(np.sqrt(np.mean(errors ** 2))),
        "class_accuracy": sum(label_for_degrees(expected, settings) == pred.label
                              for expected, pred in rows) / len(rows),
    }


def evaluate(observations, settings):
    games = sorted({row.game for row in observations if row.expected is not None})
    if len(games) < 2:
        raise ValueError("Game-held-out evaluation needs labeled stationary clips from at least two games.")
    baseline_rows, corrected_rows = [], []
    by_game = {}
    total_applied = interval_hits = 0
    gp_seconds = 0.
    for game in games:
        held_out = [row for row in observations if row.game == game and row.expected is not None]
        accepted = [row for row in held_out if row.baseline is not None]
        before = [(row.expected, row.baseline) for row in accepted]
        after = []
        applied = 0
        if accepted:
            try:
                model = train([row for row in observations if row.game != game])
            except ValueError as error:
                raise ValueError(f"Held-out game {game!r}: {error}") from error
            for row in accepted:
                began = perf_counter()
                corrected, uncertainty = correct(row.baseline, model, settings)
                gp_seconds += perf_counter() - began
                if uncertainty is not None:
                    applied += 1
                    interval_hits += abs(row.expected - corrected.degrees) <= 1.96 * uncertainty
                after.append((row.expected, corrected))
        baseline_rows.extend(before)
        corrected_rows.extend(after)
        total_applied += applied
        by_game[game] = {
            "stationary_clips": len(held_out), "accepted": len(accepted), "gp_applied": applied,
            "baseline": metrics(before, settings), "with_gp": metrics(after, settings),
        }
    movement = [row for row in observations if row.expected is None]
    movement_accepted = sum(row.baseline is not None for row in movement)
    return {
        "by_game": by_game,
        "accepted_stationary_clips": len(baseline_rows),
        "total_stationary_clips": sum(result["stationary_clips"] for result in by_game.values()),
        "gp_applied": total_applied,
        "gp_nominal_95pct_interval_coverage": interval_hits / total_applied if total_applied else None,
        "geometry_seconds": sum(row.analysis_seconds for row in observations),
        "additional_gp_inference_seconds": gp_seconds,
        "baseline": metrics(baseline_rows, settings),
        "with_gp": metrics(corrected_rows, settings),
        "movement_clips": len(movement),
        "movement_accepted": movement_accepted,
        "movement_false_acceptance_rate": movement_accepted / len(movement) if movement else None,
    }


def main():
    import sys

    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    for name in ("evaluate", "train"):
        command = commands.add_parser(name)
        command.add_argument("manifest", type=Path)
        command.add_argument("--config", type=Path)
        if name == "train":
            command.add_argument("model", type=Path)
    args = parser.parse_args()
    try:
        settings = load_settings(args.config)
        observations = read_observations(args.manifest, args.config)
        if args.command == "evaluate":
            print(json.dumps(evaluate(observations, settings), ensure_ascii=False, indent=2))
        else:
            train(observations).save(args.model)
            print(f"Saved {args.model}")
    except (AnalysisError, OSError, TypeError, ValueError) as error:
        print(f"fov-gp: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
