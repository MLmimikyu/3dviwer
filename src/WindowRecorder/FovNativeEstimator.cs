using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using OpenCvSharp;

namespace WindowRecorder;

internal static class FovNativeEstimator
{
    internal const int MaxPairs = 64;
    private const int MinimumPairs = 4;
    private const double MinimumConfidence = 0.55;
    internal static string ExecutablePath => Path.Combine(AppContext.BaseDirectory, "FovEstimator.exe");

    internal static async Task<FovPrediction?> PredictAsync(int width, int height,
        IReadOnlyList<FovFramePair> pairs, CancellationToken cancellationToken)
    {
        if (pairs.Count < MinimumPairs || !File.Exists(ExecutablePath)) return null;

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(ExecutablePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardInputEncoding = Encoding.ASCII,
                StandardOutputEncoding = Encoding.ASCII
            }
        };

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        bool started = false;
        try
        {
            started = process.Start();
            if (!started) return null;
            await process.StandardInput.WriteAsync(BuildRequest(width, height, pairs).AsMemory(), deadline.Token);
            await process.StandardInput.FlushAsync(deadline.Token);
            process.StandardInput.Close();
            string? output = await process.StandardOutput.ReadLineAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            if (process.ExitCode != 0) return null;
            return ParsePrediction(output, pairs.Count);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
        finally
        {
            if (started && !process.HasExited)
            {
                try { process.Kill(); }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
            }
        }
    }

    private static string BuildRequest(int width, int height, IReadOnlyList<FovFramePair> pairs)
    {
        var request = new StringBuilder();
        request.AppendLine(FormattableString.Invariant($"FOV1 {width} {height} {pairs.Count}"));
        foreach (var pair in pairs)
        {
            request.AppendLine(pair.Source.Length.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < pair.Source.Length; i++)
            {
                var from = pair.Source[i];
                var to = pair.Destination[i];
                request.AppendLine(FormattableString.Invariant($"{from.X:F3} {from.Y:F3} {to.X:F3} {to.Y:F3}"));
            }
        }
        return request.ToString();
    }

    private static FovPrediction? ParsePrediction(string? output, int maximumPairs)
    {
        var fields = output?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields is not ["FOV1", "OK", var degreesField, var confidenceField, var pairsField] ||
            !double.TryParse(degreesField, NumberStyles.Float, CultureInfo.InvariantCulture, out double degrees) ||
            !(degrees >= 35 && degrees <= 150) ||
            !double.TryParse(confidenceField, NumberStyles.Float, CultureInfo.InvariantCulture, out double confidence) ||
            !(confidence >= MinimumConfidence && confidence <= 1) ||
            !int.TryParse(pairsField, NumberStyles.None, CultureInfo.InvariantCulture, out int usedPairs) ||
            usedPairs < MinimumPairs || usedPairs > maximumPairs)
            return null;
        return new FovPrediction(FovPrediction.LabelForHorizontalDegrees(degrees), degrees, FovPrediction.LocalModelVersion)
        {
            Confidence = confidence
        };
    }
}

internal sealed record FovFramePair(Point2f[] Source, Point2f[] Destination);
