import io
import json
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

import numpy as np

from fov import load_settings
from fov.classify import Classification, FEATURE_NAMES
from fov.gp import fit, load
from fov.gp_workflow import MODEL_VERSION, Observation, correct, evaluate
from fov.plugin import main as plugin_main


def features(angle):
    return (angle,) + (0.,) * (len(FEATURE_NAMES) - 1)


class GpTests(unittest.TestCase):
    def test_round_trip_and_out_of_range_prediction(self):
        rows = [features(angle) for angle in (70, 80, 90)]
        model = fit(rows, [-3., -3., -3.])
        mean, spread = model.predict(features(80))
        self.assertLess(mean, -2)
        self.assertGreater(spread, 0)
        with tempfile.TemporaryDirectory() as directory:
            model_path = Path(directory) / "gp.npz"
            model.save(model_path)
            np.testing.assert_allclose(load(model_path).predict(features(80)), (mean, spread))
        self.assertLess(abs(model.predict(features(500))[0]), .01)

    def test_uncertainty_falls_back_without_changing_geometry_confidence(self):
        class Predictor:
            result = (-4., 2.)

            def predict(self, _):
                return self.result

        model = Predictor()
        baseline = Classification("넓음", 96., .83, features(96))
        settings = load_settings(None)
        corrected, spread = correct(baseline, model, settings)
        self.assertEqual((corrected.label, corrected.degrees, corrected.confidence, spread),
                         ("보통", 92., .83, 2.))
        model.result = (-4., 6.)
        self.assertEqual(correct(baseline, model, settings), (baseline, None))

    def test_plugin_outputs_corrected_degrees_and_uncertainty(self):
        baseline = Classification("넓음", 96., .83, features(96))
        output = io.StringIO()
        with (patch("fov.gp.load") as load_model,
              patch("fov.plugin._analyze_result", return_value=baseline), redirect_stdout(output)):
            load_model.return_value.predict.return_value = (-4., 2.)
            self.assertEqual(plugin_main(["clip.mp4", "--gp-model", "fov-model.npz"]), 0)
        self.assertEqual(json.loads(output.getvalue()), {
            "status": "ok", "label": "보통", "score": 92., "confidence": .83,
            "modelVersion": MODEL_VERSION, "uncertaintyDegrees": 2.,
        })

    def test_evaluation_excludes_held_out_game_and_tracks_movement(self):
        settings = load_settings(None)
        baseline = Classification("보통", 87., .8, features(87))
        rows = [Observation(game, 85., baseline) for game in ("A", "A", "B", "B")]
        rows.extend([Observation("A", None, baseline), Observation("B", None, None)])
        with (patch("fov.gp_workflow.train") as train,
              patch("fov.gp_workflow.correct", return_value=(baseline, None))):
            result = evaluate(rows, settings)
        self.assertEqual([set(row.game for row in args.args[0]) for args in train.call_args_list],
                         [{"B"}, {"A"}])
        self.assertEqual(result["movement_false_acceptance_rate"], .5)


if __name__ == "__main__":
    unittest.main()
