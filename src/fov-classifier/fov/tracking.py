import cv2
import numpy as np


def corners(gray, mask, per_cell):
    height, width = gray.shape
    tracks = []
    for row in range(4):
        for col in range(6):
            x0, x1 = col * width // 6, (col + 1) * width // 6
            y0, y1 = row * height // 4, (row + 1) * height // 4
            part = gray[y0:y1, x0:x1]
            if min(part.shape) < 5:
                continue
            points = cv2.goodFeaturesToTrack(part, per_cell, .01, 6, mask=mask[y0:y1, x0:x1])
            if points is not None:
                tracks.append(points.reshape(-1, 2) + np.array([x0, y0], dtype=np.float32))
    return np.concatenate(tracks) if tracks else np.empty((0, 2), dtype=np.float32)


def track_pair(previous, current, mask, per_cell=10, seed=False):
    # Detect afresh in each source frame to replenish tracks in every grid cell.
    source = corners(previous, mask, per_cell)
    if len(source) < 16:
        return None
    options = dict(winSize=(21, 21), maxLevel=3)
    initial = None
    if seed:
        initial = seed_horizontal(previous, current, source)
        options["flags"] = cv2.OPTFLOW_USE_INITIAL_FLOW
    target, forward, error = cv2.calcOpticalFlowPyrLK(previous, current, source, initial, **options)
    if target is None:
        return None
    height, width = current.shape
    good = (forward.ravel() == 1) & (error.ravel() < 26) & np.isfinite(target).all(axis=1)
    good &= (target[:, 0] >= 4) & (target[:, 0] < width - 4)
    good &= (target[:, 1] >= 4) & (target[:, 1] < height - 4)
    source, target = source[good], target[good]
    if len(source) < 16:
        return None
    pixel = np.rint(target).astype(int)
    allowed = mask[pixel[:, 1], pixel[:, 0]] != 0
    source, target = source[allowed], target[allowed]
    if len(source) < 16:
        return None
    backward_seed = source.copy() if seed else None
    returned, backward, _ = cv2.calcOpticalFlowPyrLK(current, previous, target, backward_seed, **options)
    if returned is None:
        return None
    good = (backward.ravel() == 1) & (np.linalg.norm(returned - source, axis=1) <= 1.2)
    return source[good], target[good]


def seed_horizontal(previous, current, points):
    height, width = previous.shape
    initial = points.copy()
    # Small image patches supply an initial LK displacement for fast turns at 2 fps.
    for row in range(4):
        for col in range(6):
            x, y = (2 * col + 1) * width // 12, (2 * row + 1) * height // 8
            radius = min(width // 16, height // 10)
            if radius < 4:
                continue
            left, right = max(0, x - width // 4), min(width, x + width // 4)
            top, bottom = max(0, y - height // 9), min(height, y + height // 9)
            patch = previous[y - radius:y + radius, x - radius:x + radius]
            search = current[top:bottom, left:right]
            scores = cv2.matchTemplate(search, patch, cv2.TM_CCOEFF_NORMED)
            _, quality, _, (dx, dy) = cv2.minMaxLoc(scores)
            if quality >= .48:
                cell = ((points[:, 0] * 6 // width == col) & (points[:, 1] * 4 // height == row))
                initial[cell] += [left + dx + radius - x, top + dy + radius - y]
    return initial
