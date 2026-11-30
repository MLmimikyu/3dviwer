import io
import json
import unittest
from contextlib import nullcontext, redirect_stdout
from types import SimpleNamespace
from unittest.mock import Mock, patch

import cv2
import numpy as np

from fov import AnalysisError, _analyze, _analyze_result, load_settings
from fov.candidates import select
from fov.plugin import main as plugin_main
from fov.classify import InsufficientRotation
from fov.rotation import Estimate
from fov.video import FRAME_HEADER, Timings, pipe_frames


def record(timestamp, gray):
    height, width = gray.shape
    return FRAME_HEADER.pack(timestamp, width, height) + gray.tobytes()


class StreamingTests(unittest.TestCase):
    def test_frames_pipe_preserves_bytes_and_rejects_bad_records(self):
        gray = np.arange(12, dtype=np.uint8).reshape(3, 4)
        content = record(.1, gray)
        [(timestamp, output)] = list(pipe_frames(io.BytesIO(content)))
        self.assertEqual(timestamp, .1)
        np.testing.assert_array_equal(output, gray)
        for invalid in (content[:8], content[:-1], content * 2):
            with self.subTest(invalid=invalid):
                with self.assertRaises(AnalysisError):
                    list(pipe_frames(io.BytesIO(invalid)))

    def test_plugin_frames_mode_uses_binary_input(self):
        gray = np.zeros((24, 32), dtype=np.uint8)
        stream = SimpleNamespace(buffer=io.BytesIO(record(0., gray)))
        output = io.StringIO()
        with patch("fov.plugin.sys.stdin", stream), redirect_stdout(output):
            status = plugin_main(["--frames"])
        self.assertEqual(status, 0)
        self.assertEqual(json.loads(output.getvalue())["status"], "insufficient")

    def test_video_mode_opens_one_capture_and_retrieves_at_ten_fps(self):
        frames = iter(range(30))
        index = -1
        capture = Mock()

        def grab():
            nonlocal index
            index = next(frames, -1)
            return index >= 0

        capture.grab.side_effect = grab
        capture.get.side_effect = lambda key: 30 if key == cv2.CAP_PROP_FPS else index * 1000 / 30
        capture.retrieve.return_value = True, np.zeros((24, 32, 3), dtype=np.uint8)
        with (patch("pathlib.Path.is_file", return_value=True),
              patch("fov.video.open_video", return_value=nullcontext(capture)) as open_video):
            with self.assertRaises(InsufficientRotation):
                _analyze_result("video.mp4")
        open_video.assert_called_once()
        capture.set.assert_not_called()
        self.assertEqual(capture.grab.call_count, 31)
        self.assertEqual(capture.retrieve.call_count, 10)

    def test_candidate_buffer_contains_only_six_bounded_windows(self):
        gray = np.random.default_rng(0).integers(0, 255, size=(96, 128), dtype=np.uint8)
        frames = ((i / 10, gray) for i in range(400))
        with (patch("fov.candidates.track_pair"),
              patch("fov.candidates.motion_score", return_value=(1., 1.))):
            candidates = select(frames, [], Timings())
        self.assertEqual(len(candidates), 6)
        for window in candidates:
            self.assertEqual(len(window), 31)
            self.assertEqual(window[-1][0] - window[0][0], 3.)

    def test_successful_five_fps_fit_does_not_retry(self):
        with (patch("fov.select", return_value=[[]]),
              patch("fov.segment", return_value=((360, 640), [], True)) as segment,
              patch("fov.fit", return_value=Estimate(102, .9))):
            result = _analyze([], load_settings(None), Timings())
        segment.assert_called_once()
        self.assertEqual(result.label, "넓음")


if __name__ == "__main__":
    unittest.main()
