from collections import deque
from contextlib import contextmanager
from dataclasses import dataclass
from itertools import chain, islice
from struct import Struct
from time import perf_counter

import cv2
import numpy as np


class AnalysisError(RuntimeError):
    pass


@dataclass
class Timings:
    decode: float = 0
    tracking: float = 0
    fitting: float = 0


@contextmanager
def open_video(path):
    capture = cv2.VideoCapture(str(path), cv2.CAP_ANY,
                               [cv2.CAP_PROP_HW_ACCELERATION, cv2.VIDEO_ACCELERATION_NONE])
    try:
        if not capture.isOpened():
            raise AnalysisError("비디오를 열 수 없습니다.")
        yield capture
    finally:
        capture.release()


FRAME_HEADER = Struct("<dII")
FRAME_RATE = 10
MAX_HEIGHT = 480
MAX_WIDTH = 854


def active_frames(frames):
    """Probe stable borders in a bounded startup window, then replay those frames."""
    frames = iter(frames)
    startup = deque(islice(frames, 2 * FRAME_RATE + 1))
    if not startup:
        raise AnalysisError("읽을 수 있는 프레임이 없습니다.")
    probes = [cv2.resize(gray, (320, 180), interpolation=cv2.INTER_AREA)
              for _, gray in islice(startup, 0, None, 5)]
    x0, y0, x1, y1 = active_area(probes)
    replay = (startup.popleft() for _ in range(len(startup)))
    for timestamp, gray in chain(replay, frames):
        height, width = gray.shape
        yield timestamp, gray[round(y0 * height):round(y1 * height),
                              round(x0 * width):round(x1 * width)]


def active_area(probes):
    if len(probes) < 3 or np.mean(np.ptp(probes, axis=0)) < 5:
        return 0., 0., 1., 1.
    content = np.max(probes, axis=0)
    rows = np.flatnonzero(np.mean(content > 18, axis=1) > .05)
    cols = np.flatnonzero(np.mean(content > 18, axis=0) > .05)
    if not rows.size or not cols.size:
        return 0., 0., 1., 1.
    left, right = symmetric_bounds(cols, 320)
    top, bottom = symmetric_bounds(rows, 180)
    return left, top, right, bottom


def symmetric_bounds(indices, size):
    left, right = indices[0], size - 1 - indices[-1]
    if min(left, right) >= 2 and abs(left - right) <= 3 and max(left, right) < .25 * size:
        edge = min(left, right) / size
        return edge, 1 - edge
    return 0., 1.


def resize_gray(gray, max_height):
    height, width = gray.shape
    scale = min(1., max_height / height, max_height * 16 / (9 * width))
    if scale < 1:
        return cv2.resize(gray, (max(1, round(width * scale)), max(1, round(height * scale))),
                          interpolation=cv2.INTER_AREA)
    return gray


class FrameCadence:
    def __init__(self, rate):
        self.rate = rate
        self.origin = None
        self.next = 0.

    def take(self, timestamp):
        if self.origin is None:
            self.origin = timestamp
            self.next = timestamp
        if timestamp + 1e-6 < self.next:
            return False
        self.next = self.origin + (int((timestamp - self.origin + 1e-6) * self.rate) + 1) / self.rate
        return True


def video_frames(path, timings):
    with open_video(path) as capture:
        fps = capture.get(cv2.CAP_PROP_FPS)
        fps = fps if np.isfinite(fps) and fps > 0 else 30.
        cadence = FrameCadence(FRAME_RATE)
        previous = -1.
        index = -1
        while True:
            began = perf_counter()
            ok = capture.grab()
            timings.decode += perf_counter() - began
            if not ok:
                break
            index += 1
            timestamp = capture.get(cv2.CAP_PROP_POS_MSEC) / 1000
            if not np.isfinite(timestamp) or timestamp < 0 or timestamp <= previous:
                timestamp = max(previous + 1 / fps, index / fps)
            previous = timestamp
            if not cadence.take(timestamp):
                continue
            began = perf_counter()
            ok, frame = capture.retrieve()
            timings.decode += perf_counter() - began
            if ok:
                yield timestamp, resize_gray(cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY), MAX_HEIGHT)


def pipe_frames(stream):
    """Read timestamp, width, height and tightly packed grayscale bytes until EOF."""
    previous = -1.
    while header := stream.read(FRAME_HEADER.size):
        if len(header) != FRAME_HEADER.size:
            raise AnalysisError("프레임 헤더가 잘렸습니다.")
        timestamp, width, height = FRAME_HEADER.unpack(header)
        if (not np.isfinite(timestamp) or timestamp < 0 or timestamp <= previous
                or not 1 <= width <= MAX_WIDTH or not 1 <= height <= MAX_HEIGHT):
            raise AnalysisError("프레임 헤더가 올바르지 않습니다.")
        pixels = stream.read(width * height)
        if len(pixels) != width * height:
            raise AnalysisError("프레임 데이터가 잘렸습니다.")
        previous = timestamp
        yield timestamp, np.frombuffer(pixels, dtype=np.uint8).reshape(height, width)


def feature_mask(shape, rectangles):
    height, width = shape
    mask = np.full(shape, 255, np.uint8)
    mask[:4] = mask[-4:] = 0
    mask[:, :4] = mask[:, -4:] = 0
    for left, top, right, bottom in rectangles:
        mask[int(top * height):int(np.ceil(bottom * height)),
             int(left * width):int(np.ceil(right * width))] = 0
    return mask
