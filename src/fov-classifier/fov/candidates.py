from collections import deque
from heapq import heappush, heapreplace
from time import perf_counter

import cv2
import numpy as np

from .tracking import track_pair
from .video import FRAME_RATE, FrameCadence, feature_mask, resize_gray


def motion_score(pair, shape):
    if pair is None or len(pair[0]) < 16:
        return 0., 0.
    source, target = pair
    height, width = shape
    dx, dy = (target - source).T
    motion = np.median(dx)
    if abs(motion) < .006 * width or abs(np.median(dy)) > .45 * abs(motion):
        return 0., 0.
    aligned = dx * np.sign(motion) >= 1.
    if aligned.mean() < .68:
        return 0., 0.
    x, y = source[aligned].T
    if np.ptp(x) < .40 * width or np.ptp(y) < .30 * height:
        return 0., 0.
    return float(aligned.sum() * min(abs(motion) / width, .12)), float(np.sign(motion))


def select(frames, masks, timings):
    """Score coarse pairs online and retain only the best six fine frame windows."""
    coarse = FrameCadence(2)
    recent = deque(maxlen=4 * FRAME_RATE + 1)
    previous, previous_time = None, 0.
    run_start = run_end = total = direction = pairs = 0
    ranked = []

    def save_run():
        if pairs == 0 or not 1 - 1e-6 <= run_end - run_start <= 3.0001:
            return
        rank = total / pairs, run_start
        if len(ranked) == 6 and rank <= ranked[0][:2]:
            return
        window = [(time, image) for time, image in recent if run_start <= time <= run_end]
        entry = (*rank, window)
        if len(ranked) < 6:
            heappush(ranked, entry)
        else:
            heapreplace(ranked, entry)

    for timestamp, fine in frames:
        recent.append((timestamp, fine))
        if not coarse.take(timestamp):
            continue
        gray = cv2.GaussianBlur(resize_gray(fine, 240), (7, 7), 1.6)
        if previous is None or gray.shape != previous.shape:
            mask = feature_mask(gray.shape, masks)
            score, sign = 0., 0.
        elif timestamp - previous_time > .75:
            score, sign = 0., 0.
        else:
            began = perf_counter()
            sharp = cv2.Laplacian(gray, cv2.CV_32F).var() >= 3
            pair = track_pair(previous, gray, mask, per_cell=6) if sharp else None
            score, sign = motion_score(pair, gray.shape)
            if sharp and not score:
                seeded = track_pair(previous, gray, mask, per_cell=6, seed=True)
                score, sign = motion_score(seeded, gray.shape)
            timings.tracking += perf_counter() - began
        if not score or sign != direction or timestamp - run_start > 3.0001:
            save_run()
            run_start, run_end, total, pairs, direction = previous_time if score else timestamp, timestamp, 0., 0, sign
        if score:
            total += score
            pairs += 1
            run_end = timestamp
        previous, previous_time = gray, timestamp
        while recent[0][0] < timestamp - 3.75:
            recent.popleft()
    save_run()
    return [window for _, _, window in sorted(ranked, reverse=True)]
