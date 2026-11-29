#include <algorithm>
#include <array>
#include <cmath>
#include <cstdio>
#include <cstring>

namespace
{
constexpr int MaxPairs = 64;
constexpr int MaxPoints = 200;
constexpr int MinPoints = 24;
constexpr int MinPairs = 4;
constexpr double MinDegrees = 40;
constexpr double MaxDegrees = 135;
constexpr double Radians = 0.017453292519943295;

struct Track
{
    double x0, y0, x1, y1;
};

struct FramePair
{
    std::array<Track, MaxPoints> tracks{};
    int count = 0;
};

struct Fit
{
    double loss;
    int inliers;
    bool distributed;
};

double Median(double* values, int count)
{
    double* middle = values + count / 2;
    std::nth_element(values, middle, values + count);
    if (count % 2 != 0) return *middle;
    return (*std::max_element(values, middle) + *middle) / 2;
}

bool IsHorizontalTurn(const FramePair& pair, double width)
{
    if (pair.count < MinPoints) return false;
    std::array<double, MaxPoints> horizontal{}, vertical{};
    int left = 0, right = 0, center = 0;
    for (int i = 0; i < pair.count; ++i)
    {
        const Track& point = pair.tracks[i];
        horizontal[i] = point.x1 - point.x0;
        vertical[i] = point.y1 - point.y0;
        if (point.x0 < -0.26 * width) ++left;
        else if (point.x0 > 0.26 * width) ++right;
        else if (std::abs(point.x0) < 0.15 * width) ++center;
    }
    if (std::min({left, right, center}) < 4) return false;
    const double motion = Median(horizontal.data(), pair.count);
    if (std::abs(motion) < 0.014 * width || std::abs(motion) > 0.20 * width ||
        std::abs(Median(vertical.data(), pair.count)) > 0.30 * std::abs(motion)) return false;
    return std::count_if(horizontal.begin(), horizontal.begin() + pair.count,
        [motion](double dx) { return dx * motion > 0; }) >= pair.count * 0.75;
}

Fit ReprojectionLoss(const FramePair& pair, double width, double focalLength, double inlierThreshold)
{
    // Pure yaw adds the same angle to each horizontal ray, even off the optical axis.
    // Take the median tangent of that angle so moving objects cannot steer the fit.
    std::array<double, MaxPoints> yawTangents{};
    int count = 0;
    for (int i = 0; i < pair.count; ++i)
    {
        const Track& point = pair.tracks[i];
        const double denominator = focalLength * focalLength + point.x0 * point.x1;
        if (denominator > 0)
            yawTangents[count++] = focalLength * (point.x1 - point.x0) / denominator;
    }
    if (count < pair.count * 0.75) return {1e9, 0, false};

    const double yaw = Median(yawTangents.data(), count);
    const double verticalScale = std::sqrt(1 + yaw * yaw);
    const double cap = 3 * inlierThreshold;
    const double inlierSquared = inlierThreshold * inlierThreshold;
    std::array<double, MaxPoints> errors{};
    int inliers = 0;
    int left = 0, right = 0, center = 0;
    for (int i = 0; i < pair.count; ++i)
    {
        const Track& point = pair.tracks[i];
        const double perspective = 1 - point.x0 * yaw / focalLength;
        double squared = cap * cap;
        if (perspective > 0)
        {
            const double dx = (point.x0 + focalLength * yaw) / perspective - point.x1;
            const double dy = point.y0 * verticalScale / perspective - point.y1;
            squared = dx * dx + dy * dy;
        }
        errors[i] = squared;
        if (squared > inlierSquared) continue;
        ++inliers;
        if (point.x0 < -0.26 * width) ++left;
        else if (point.x0 > 0.26 * width) ++right;
        else if (std::abs(point.x0) < 0.15 * width) ++center;
    }
    // Score the best 82% of tracks and assess the full inlier count separately.
    // A moving foreground object should not flatten the focal-length minimum.
    const int retained = (82 * pair.count) / 100;
    const auto end = errors.begin() + retained;
    std::nth_element(errors.begin(), end, errors.begin() + pair.count);
    double sum = 0;
    for (auto error = errors.begin(); error != end; ++error)
        sum += std::min(*error, cap * cap);
    return {std::sqrt(sum / retained), inliers, std::min({left, right, center}) >= 3};
}

struct Estimate
{
    double degrees = 0;
    double confidence = 0;
};

Estimate EstimatePair(const FramePair& pair, double width)
{
    if (!IsHorizontalTurn(pair, width)) return {};
    const double threshold = std::max(1.15, width * 0.0045);
    const auto fitAt = [&](double degrees)
    {
        return ReprojectionLoss(pair, width, 0.5 * width / std::tan(0.5 * degrees * Radians), threshold);
    };

    double degrees = MinDegrees;
    Fit best = fitAt(degrees);
    for (double candidate = MinDegrees + 2; candidate <= MaxDegrees; candidate += 2)
    {
        const Fit fit = fitAt(candidate);
        if (fit.loss < best.loss)
        {
            best = fit;
            degrees = candidate;
        }
    }
    const double coarse = degrees;
    for (double candidate = coarse - 1.75; candidate < coarse + 2; candidate += 0.25)
    {
        if (candidate < MinDegrees || candidate > MaxDegrees) continue;
        const Fit fit = fitAt(candidate);
        if (fit.loss < best.loss)
        {
            best = fit;
            degrees = candidate;
        }
    }

    const double inlierRatio = static_cast<double>(best.inliers) / pair.count;
    if (degrees < MinDegrees + 5 || degrees > MaxDegrees - 5 ||
        best.inliers < MinPoints || inlierRatio < 0.72 || !best.distributed || best.loss > threshold * 0.85) return {};

    // Flat minima are caused by tiny turns, feature clusters, or motion that does not identify focal length.
    const double left = fitAt(std::max(MinDegrees, degrees - 10)).loss;
    const double right = fitAt(std::min(MaxDegrees, degrees + 10)).loss;
    const double separation = std::min(left, right) - best.loss;
    if (separation < std::max(0.14, 0.10 * best.loss) * width / 384) return {};
    const double certainty = std::clamp(separation / threshold, 0.0, 1.0);
    return {degrees, (0.5 + 0.5 * certainty) * inlierRatio};
}

bool ReadPair(FramePair& pair, int width, int height)
{
    if (std::scanf("%d", &pair.count) != 1 || pair.count < 0 || pair.count > MaxPoints) return false;
    const double cx = (width - 1) / 2.0;
    const double cy = (height - 1) / 2.0;
    for (int i = 0; i < pair.count; ++i)
    {
        Track& point = pair.tracks[i];
        if (std::scanf("%lf%lf%lf%lf", &point.x0, &point.y0, &point.x1, &point.y1) != 4 ||
            !(point.x0 >= 0 && point.x0 < width && point.x1 >= 0 && point.x1 < width &&
              point.y0 >= 0 && point.y0 < height && point.y1 >= 0 && point.y1 < height)) return false;
        point.x0 -= cx;
        point.x1 -= cx;
        point.y0 -= cy;
        point.y1 -= cy;
    }
    return true;
}
}

int main()
{
    char protocol[8]{};
    int width = 0, height = 0, count = 0;
    if (std::scanf("%7s%d%d%d", protocol, &width, &height, &count) != 4 ||
        std::strcmp(protocol, "FOV1") != 0 || width < 96 || width > 1024 ||
        height < 48 || height > 1024 || count < 0 || count > MaxPairs) return 2;

    std::array<Estimate, MaxPairs> estimates{};
    std::array<double, MaxPairs> angles{};
    int fitted = 0;
    for (int i = 0; i < count; ++i)
    {
        FramePair pair;
        if (!ReadPair(pair, width, height)) return 2;
        const Estimate estimate = EstimatePair(pair, width);
        if (estimate.degrees == 0) continue;
        estimates[fitted] = estimate;
        angles[fitted++] = estimate.degrees;
    }
    if (fitted < MinPairs)
    {
        std::puts("FOV1 NONE");
        return 0;
    }

    // One atypical camera move should not outweigh repeated, consistent turns.
    const double median = Median(angles.data(), fitted);
    int accepted = 0;
    double weightedDegrees = 0, qualitySum = 0, frameWeight = 0;
    for (int i = 0; i < fitted; ++i)
    {
        const Estimate estimate = estimates[i];
        const double distance = std::abs(estimate.degrees - median);
        if (distance > 9) continue;
        const double weight = estimate.confidence * (1 - distance / 15);
        weightedDegrees += estimate.degrees * weight;
        frameWeight += weight;
        qualitySum += estimate.confidence;
        ++accepted;
    }
    const double agreement = static_cast<double>(accepted) / fitted;
    if (accepted < MinPairs || agreement < 0.70)
    {
        std::puts("FOV1 NONE");
        return 0;
    }
    const double confidence = 0.50 * agreement + 0.35 * qualitySum / accepted +
        0.15 * std::min(1.0, accepted / 8.0);
    std::printf("FOV1 OK %.2f %.3f %d\n", weightedDegrees / frameWeight, confidence, accepted);
}
