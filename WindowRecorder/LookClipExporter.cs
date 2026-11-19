using System.Security.Cryptography;
using System.Text;
using OpenCvSharp;

namespace WindowRecorder;

internal static class LookClipExporter
{
    private const int MaximumDimension = 320;
    private const double MaximumFps = 10;

    public static IReadOnlyList<LookSegment> Export(VideoCapture source, string videoPath, double sourceFps,
        IReadOnlyList<LookSegment> segments, IProgress<int>? progress, CancellationToken cancellationToken,
        out string? exportError)
    {
        exportError = null;
        if (segments.Count == 0) return segments;

        string directory;
        try { directory = CreateClipDirectory(videoPath); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            exportError = error.Message;
            return segments;
        }

        var result = new LookSegment[segments.Count];
        for (int i = 0; i < segments.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LookSegment segment = segments[i];
            long startFrame = (long)Math.Round(segment.StartSeconds * sourceFps);
            long endFrame = (long)Math.Round(segment.EndSeconds * sourceFps);
            string clipPath = Path.Combine(directory, $"{startFrame:D9}-{endFrame:D9}.avi");
            try
            {
                ExportClip(source, sourceFps, startFrame, endFrame, clipPath, cancellationToken);
                result[i] = segment with { ClipPath = clipPath };
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or OpenCvSharpException)
            {
                exportError ??= error.Message;
                result[i] = segment;
            }
            progress?.Report(90 + 10 * (i + 1) / segments.Count);
        }
        return result;
    }

    private static string CreateClipDirectory(string videoPath)
    {
        string fullPath = Path.GetFullPath(videoPath);
        var source = new FileInfo(fullPath);
        string identity = $"{fullPath}\n{source.Length}\n{source.LastWriteTimeUtc.Ticks}";
        string videoId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..16];
        string directory = Path.Combine(fullPath + ".look-clips", videoId);
        try { Directory.CreateDirectory(directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MotionSicknessDetector", "look-clips", videoId);
            Directory.CreateDirectory(directory);
        }
        return directory;
    }

    private static void ExportClip(VideoCapture source, double sourceFps, long startFrame, long endFrame,
        string clipPath, CancellationToken cancellationToken)
    {
        if (!source.Set(VideoCaptureProperties.PosFrames, startFrame))
            throw new IOException("영상의 구간 시작 위치를 찾을 수 없습니다.");
        using var frame = new Mat();
        if (!source.Read(frame) || frame.Empty())
            throw new IOException("구간의 첫 프레임을 읽을 수 없습니다.");

        double scale = Math.Min(1, MaximumDimension / (double)Math.Max(frame.Width, frame.Height));
        int width = Math.Max(2, 2 * (int)Math.Round(frame.Width * scale / 2));
        int height = Math.Max(2, 2 * (int)Math.Round(frame.Height * scale / 2));
        double outputFps = Math.Min(MaximumFps, sourceFps);
        var size = new OpenCvSharp.Size(width, height);
        string temporaryPath = Path.Combine(Path.GetDirectoryName(clipPath)!, $"{Guid.NewGuid():N}.tmp.avi");
        try
        {
            using (var writer = new VideoWriter(temporaryPath, FourCC.MJPG, outputFps, size))
            using (var resized = new Mat())
            {
                if (!writer.IsOpened()) throw new IOException("저화질 영상 작성기를 열 수 없습니다.");
                int writtenFrames = 0;
                long nextFrame = startFrame;
                for (long frameIndex = startFrame; frameIndex <= endFrame; frameIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (frameIndex != startFrame && (!source.Read(frame) || frame.Empty()))
                        throw new IOException("구간의 프레임을 읽을 수 없습니다.");
                    if (frameIndex != nextFrame) continue;
                    Cv2.Resize(frame, resized, size, 0, 0, InterpolationFlags.Area);
                    writer.Write(resized);
                    writtenFrames++;
                    nextFrame = startFrame + (long)Math.Round(writtenFrames * sourceFps / outputFps);
                }
            }
            File.Move(temporaryPath, clipPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
