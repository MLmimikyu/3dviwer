from dataclasses import dataclass

import cv2
import numpy as np


@dataclass
class Estimate:
    degrees: float
    weight: float


def background_pair(pair, shape):
    if pair is None or len(pair[0]) < 24:
        return None
    source, target = pair
    height, width = shape
    _, mask = cv2.findHomography(source, target, cv2.RANSAC, max(1.2, width * .003))
    if mask is None:
        return None
    good = mask.ravel().astype(bool)
    if good.sum() < 24 or good.mean() < .65:
        return None
    source, target = source[good], target[good]
    if np.ptp(source[:, 0]) < .58 * width or np.ptp(source[:, 1]) < .42 * height:
        return None
    if abs(np.median(target[:, 0] - source[:, 0])) < .009 * width:
        return None
    return source, target


def fit(shape, pairs):
    if len(pairs) < 3:
        return None
    height, width = shape
    center = np.array([(width - 1) / 2, (height - 1) / 2])
    pairs = [(source - center, target - center) for source, target in pairs]
    coverage = [np.ptp(source[:, 0]) * np.ptp(source[:, 1]) / (width * height)
                for source, _ in pairs]

    def evaluate(degrees):
        focal = width / (2 * np.tan(np.deg2rad(degrees / 2)))
        losses, residuals = [], []
        for source, target in pairs:
            a = rays(source, focal)
            b = rays(target, focal)
            u, _, vh = np.linalg.svd(a.T @ b)
            u[:, -1] *= np.linalg.det(u @ vh)
            projected = a @ (u @ vh)
            if np.any(projected[:, 2] <= 1e-6):
                losses.append(1000.)
                residuals.append(None)
                continue
            error = projected[:, :2] * (focal / projected[:, 2:]) - target
            distance = np.linalg.norm(error, axis=1)
            losses.append(np.mean(np.minimum(distance, width * .012)))
            residuals.append(error)
        return np.array(losses), residuals

    coarse = np.arange(30., 156., 3.)
    coarse_losses = np.array([evaluate(degrees)[0] for degrees in coarse])
    weights = np.array(coverage)
    best = coarse[np.argmin(coarse_losses @ weights)]
    fine = np.arange(max(30., best - 3.), min(153., best + 3.) + .01, .25)
    degrees = min(fine, key=lambda value: evaluate(value)[0] @ weights)
    losses, residuals = evaluate(degrees)
    error = float(np.average(losses, weights=weights))
    if not 35 <= degrees <= 148 or error > max(.7, .0025 * width):
        return None
    for offset in (-6, 6):
        neighboring = evaluate(degrees + offset)[0]
        if np.average(neighboring, weights=weights) - error < max(.08, .00015 * width):
            return None
    pair_degrees = coarse[np.argmin(coarse_losses, axis=0)]
    consistent = np.abs(pair_degrees - degrees) <= 9
    valid = [is_consistent and residual is not None
             and spatially_consistent(source, residual, width, height)
             for is_consistent, (source, _), residual in zip(consistent, pairs, residuals)]
    if sum(valid) < max(3, np.ceil(.7 * len(pairs))):
        return None
    return Estimate(float(degrees), float(weights[valid].mean() / (1 + error)))


def rays(points, focal):
    vectors = np.column_stack((points, np.full(len(points), focal)))
    return vectors / np.linalg.norm(vectors, axis=1, keepdims=True)


def spatially_consistent(source, residual, width, height):
    threshold = max(1., .003 * width)
    if np.quantile(np.linalg.norm(residual, axis=1), .85) > 2 * threshold:
        return False
    for x in (-1, 1):
        for y in (-1, 1):
            region = residual[(x * source[:, 0] > 0) & (y * source[:, 1] > 0)]
            if len(region) >= 6 and np.linalg.norm(np.median(region, axis=0)) > threshold:
                return False
    return True
