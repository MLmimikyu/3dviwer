using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using OpenCvSharp;

namespace WindowRecorder;

internal sealed class FovClassifierPlugin : IDisposable
{
    private const int HeaderSize = sizeof(double) + 2 * sizeof(int);
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FinishTimeout = TimeSpan.FromMinutes(1);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly CancellationToken cancellationToken;
    private Process? process;
    private CancellationTokenRegistration stopOnCancellation;
    private Stream? input;
    private Task<string>? stdout;
    private Task<string>? stderr;
    private byte[] packet = [];
    private string? failure;

    private FovClassifierPlugin(CancellationToken cancellationToken)
    {
        this.cancellationToken = cancellationToken;
    }

    internal static string DirectoryPath => Path.Combine(AppContext.BaseDirectory, "fov-classifier");
    internal static string PackagePath => Path.Combine(DirectoryPath, "fov");
    internal static string ModulePath => Path.Combine(PackagePath, "plugin.py");
    internal static string DefaultSettingsPath => Path.Combine(PackagePath, "settings.json");
    internal static string? GpModelPath => Environment.GetEnvironmentVariable("FOV_CLASSIFIER_GP_MODEL");
    internal static string? ConfigPath => Environment.GetEnvironmentVariable("FOV_CLASSIFIER_CONFIG");
    internal static string PythonPath =>
        Environment.GetEnvironmentVariable("FOV_CLASSIFIER_PYTHON") is { Length: > 0 } configured
            ? configured
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "3dviewr", "fov-python", "Scripts", "python.exe");

    internal bool CanAcceptFrames => input is not null && failure is null;

    internal static FovClassifierPlugin Start(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var plugin = new FovClassifierPlugin(cancellationToken);
        plugin.Open();
        return plugin;
    }

    private void Open()
    {
        string python = PythonPath;
        if (!File.Exists(python) || !File.Exists(ModulePath))
        {
            failure = "FOV 분류기 설치 필요";
            return;
        }

        try
        {
            var startInfo = new ProcessStartInfo(Path.GetFullPath(python))
            {
                WorkingDirectory = DirectoryPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            foreach (string argument in new[] { "-E", "-s", "-X", "utf8", "-B", "-m", "fov.plugin", "--frames" })
                startInfo.ArgumentList.Add(argument);
            if (ConfigPath is { Length: > 0 } config)
            {
                startInfo.ArgumentList.Add("--config");
                startInfo.ArgumentList.Add(Path.GetFullPath(config));
            }

            if (GpModelPath is { Length: > 0 } model)
            {
                startInfo.ArgumentList.Add("--gp-model");
                startInfo.ArgumentList.Add(Path.GetFullPath(model));
            }

            process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                failure = "FOV 분류기 시작 실패";
                return;
            }

            stopOnCancellation = cancellationToken.UnsafeRegister(static child => Kill((Process?)child), process);
            input = process.StandardInput.BaseStream;
            stdout = process.StandardOutput.ReadToEndAsync();
            stderr = process.StandardError.ReadToEndAsync();
        }
        catch (Exception error) when (IsProcessError(error))
        {
            Trace.TraceWarning("FOV classifier could not start. {0}", error.Message);
            failure = "FOV 분류기 시작 실패";
            Kill(process);
        }
    }

    internal void AddFrame(double seconds, Mat gray)
    {
        if (input is null || failure is not null) return;
        cancellationToken.ThrowIfCancellationRequested();

        int width = gray.Cols;
        int height = gray.Rows;
        if (width == 0 || height == 0 || gray.Type() != MatType.CV_8UC1)
            throw new ArgumentException("FOV 입력은 8비트 그레이스케일 프레임이어야 합니다.", nameof(gray));

        int length = checked(HeaderSize + width * height);
        if (packet.Length < length) packet = new byte[length];
        BinaryPrimitives.WriteDoubleLittleEndian(packet, seconds);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(sizeof(double)), width);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(sizeof(double) + sizeof(int)), height);
        if (gray.IsContinuous())
        {
            Marshal.Copy(gray.Data, packet, HeaderSize, width * height);
        }
        else
        {
            for (int row = 0; row < height; row++)
                Marshal.Copy(gray.Ptr(row), packet, HeaderSize + row * width, width);
        }

        try
        {
            input.WriteAsync(packet.AsMemory(0, length), cancellationToken).AsTask()
                .WaitAsync(WriteTimeout, cancellationToken).GetAwaiter().GetResult();
        }
        catch (TimeoutException)
        {
            failure = "FOV 프레임 전송 시간 초과";
            Kill(process);
        }
        catch (Exception error) when (IsProcessError(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Trace.TraceWarning("FOV frame delivery failed. {0}", error.Message);
            failure = "FOV 분류기 실행 오류";
            Kill(process);
        }
    }

    internal async Task<(FovPrediction? Prediction, string? Error)> CompleteAsync()
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (failure is not null || process is null || stdout is null || stderr is null)
            return (null, failure);

        try
        {
            if (input is not null)
            {
                await input.FlushAsync(cancellationToken).WaitAsync(FinishTimeout, cancellationToken).ConfigureAwait(false);
                input.Close();
                input = null;
            }
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(cancellationToken))
                .WaitAsync(FinishTimeout, cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                Trace.TraceWarning("FOV classifier exited with code {0}. {1}", process.ExitCode, await stderr);
                return (null, "FOV 분류기 실행 오류");
            }

            var reply = JsonSerializer.Deserialize<PluginReply>(await stdout, JsonOptions);
            if (reply?.Status == "insufficient")
                return (null, null);
            if (reply is not { Status: "ok", ModelVersion: FovPrediction.VideoModelVersion or FovPrediction.GpModelVersion, Label: not null,
                    Score: >= 35 and <= 148, Confidence: > 0 and <= 1 } ||
                !FovLabels.All.Contains(reply.Label))
                return (null, "FOV 분류기 응답 오류");

            if (reply.ModelVersion == FovPrediction.GpModelVersion && reply.UncertaintyDegrees is not (>= 0 and <= 5))
                return (null, "FOV GP 응답 오류");

            return (new FovPrediction(reply.Label, reply.Score, reply.ModelVersion)
            {
                Confidence = reply.Confidence,
                UncertaintyDegrees = reply.UncertaintyDegrees
            }, null);
        }
        catch (TimeoutException)
        {
            Kill(process);
            return (null, "FOV 판별 시간 초과");
        }
        catch (Exception error) when (IsProcessError(error) || error is JsonException)
        {
            Trace.TraceWarning("FOV classifier failed. {0}", error.Message);
            return (null, "FOV 분류기 실행 오류");
        }
    }

    public void Dispose()
    {
        stopOnCancellation.Dispose();
        Kill(process);
        try { input?.Dispose(); }
        catch (IOException) { }
        process?.Dispose();
    }

    private static bool IsProcessError(Exception error) =>
        error is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException;

    private static void Kill(Process? child)
    {
        if (child is null) return;
        try { if (!child.HasExited) child.Kill(entireProcessTree: true); }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
    }

    private sealed record PluginReply(string? Status, string? Label, double? Score, string? ModelVersion, double? Confidence,
        double? UncertaintyDegrees);
}
