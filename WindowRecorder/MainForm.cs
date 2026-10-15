using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ScreenRecorderLib;

namespace WindowRecorder;

public sealed class MainForm : Form
{
    private const int HotkeyStart = 1;
    private const int HotkeyPause = 2;
    private const int HotkeyStop = 3;

    private readonly ComboBox windowList = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button refreshButton = new() { Text = "창 목록 새로고침", AutoSize = true };
    private readonly CheckBox cursorCheck = new() { Text = "마우스 커서 포함", Checked = true, AutoSize = true };
    private readonly Button startButton = new() { Text = "녹화 시작 (F8)", AutoSize = true };
    private readonly Button pauseButton = new() { Text = "일시정지 (F9)", AutoSize = true, Enabled = false };
    private readonly Button stopButton = new() { Text = "■ 정지 (F10)", AutoSize = true, Enabled = false };
    private readonly Button analyzeButton = new() { Text = "기존 MP4 분석", AutoSize = true };
    private readonly Label statusLabel = new() { Text = "대기 중", AutoSize = true };
    private readonly Label fileLabel = new() { Text = "저장 위치: 녹화 시작 시 선택", AutoEllipsis = true, AutoSize = false };

    private Recorder? recorder;
    private InputEventMonitor? inputMonitor;
    private IReadOnlyList<double>? pendingInputEvents;
    private bool paused;
    private bool stopping;
    private string? outputPath;

    public MainForm()
    {
        Text = "창 녹화기";
        ClientSize = new Size(670, 245);
        MinimumSize = new Size(600, 280);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "녹화할 창을 선택하세요",
            Font = new Font(Font, FontStyle.Bold),
            AutoSize = true
        };
        windowList.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        fileLabel.Dock = DockStyle.Fill;

        var windowRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        windowRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        windowRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        windowRow.Controls.Add(windowList, 0, 0);
        windowRow.Controls.Add(refreshButton, 1, 0);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        buttons.Controls.Add(startButton);
        buttons.Controls.Add(pauseButton);
        buttons.Controls.Add(stopButton);
        buttons.Controls.Add(analyzeButton);

        var statusRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        statusRow.Controls.Add(new Label { Text = "상태:", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        statusRow.Controls.Add(statusLabel);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 6,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(title);
        layout.Controls.Add(windowRow);
        layout.Controls.Add(cursorCheck);
        layout.Controls.Add(buttons);
        layout.Controls.Add(statusRow);
        layout.Controls.Add(fileLabel);
        Controls.Add(layout);

        refreshButton.Click += (_, _) => RefreshWindows();
        startButton.Click += (_, _) => StartRecording();
        pauseButton.Click += (_, _) => TogglePause();
        stopButton.Click += (_, _) => StopRecording();
        analyzeButton.Click += async (_, _) => await SelectAndAnalyzeAsync();
        FormClosing += OnFormClosing;
        Shown += (_, _) => RefreshWindows();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        bool ok = NativeMethods.RegisterHotKey(Handle, HotkeyStart, NativeMethods.MOD_NOREPEAT, (uint)Keys.F8)
            & NativeMethods.RegisterHotKey(Handle, HotkeyPause, NativeMethods.MOD_NOREPEAT, (uint)Keys.F9)
            & NativeMethods.RegisterHotKey(Handle, HotkeyStop, NativeMethods.MOD_NOREPEAT, (uint)Keys.F10);
        if (!ok)
            BeginInvoke(() => MessageBox.Show(this, "F8, F9 또는 F10을 다른 프로그램이 사용 중입니다. 버튼은 계속 사용할 수 있습니다.", "단축키 등록 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning));
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        NativeMethods.UnregisterHotKey(Handle, HotkeyStart);
        NativeMethods.UnregisterHotKey(Handle, HotkeyPause);
        NativeMethods.UnregisterHotKey(Handle, HotkeyStop);
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case HotkeyStart: StartRecording(); break;
                case HotkeyPause: TogglePause(); break;
                case HotkeyStop: StopRecording(); break;
            }
        }
        base.WndProc(ref m);
    }

    private void RefreshWindows()
    {
        IntPtr previous = (windowList.SelectedItem as WindowItem)?.Handle ?? IntPtr.Zero;
        var items = new List<WindowItem>();
        NativeMethods.EnumWindows((handle, _) =>
        {
            int length = NativeMethods.GetWindowTextLength(handle);
            if (handle != Handle && NativeMethods.IsWindowVisible(handle) && length > 0)
            {
                var text = new StringBuilder(length + 1);
                NativeMethods.GetWindowText(handle, text, text.Capacity);
                string title = text.ToString().Trim();
                if (title.Length > 0) items.Add(new WindowItem(handle, title));
            }
            return true;
        }, IntPtr.Zero);

        windowList.BeginUpdate();
        windowList.Items.Clear();
        windowList.Items.AddRange(items.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).ToArray());
        windowList.SelectedItem = items.FirstOrDefault(x => x.Handle == previous);
        if (windowList.SelectedIndex < 0 && windowList.Items.Count > 0) windowList.SelectedIndex = 0;
        windowList.EndUpdate();
    }

    private void StartRecording()
    {
        if (recorder is not null || stopping) return;
        if (windowList.SelectedItem is not WindowItem selected || !NativeMethods.IsWindow(selected.Handle))
        {
            MessageBox.Show(this, "녹화할 창을 선택해 주세요. 창이 닫혔다면 목록을 새로고침하세요.", "창 선택", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "MP4 동영상 (*.mp4)|*.mp4",
            DefaultExt = "mp4",
            AddExtension = true,
            FileName = $"녹화_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.mp4",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        outputPath = dialog.FileName;
        var options = new RecorderOptions
        {
            SourceOptions = new SourceOptions
            {
                RecordingSources = new List<RecordingSourceBase>
                {
                    new WindowRecordingSource(selected.Handle)
                    {
                        IsCursorCaptureEnabled = cursorCheck.Checked,
                        IsBorderRequired = true
                    }
                }
            },
            OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video },
            VideoEncoderOptions = new VideoEncoderOptions
            {
                Framerate = 30,
                Encoder = new H264VideoEncoder
                {
                    BitrateMode = H264BitrateControlMode.Quality,
                    EncoderProfile = H264Profile.Main
                }
            },
            AudioOptions = new AudioOptions { IsAudioEnabled = false }
        };

        recorder = Recorder.CreateRecorder(options);
        recorder.OnRecordingComplete += Recorder_OnRecordingComplete;
        recorder.OnRecordingFailed += Recorder_OnRecordingFailed;
        pendingInputEvents = null;
        try
        {
            inputMonitor = new InputEventMonitor();
            inputMonitor.Start();
        }
        catch
        {
            inputMonitor?.Dispose();
            inputMonitor = null;
        }
        recorder.Record(outputPath);
        paused = false;
        SetRecordingUi("● 녹화 중");
    }

    private void TogglePause()
    {
        if (recorder is null || stopping) return;
        if (paused)
        {
            recorder.Resume();
            paused = false;
            pauseButton.Text = "일시정지 (F9)";
            statusLabel.Text = "● 녹화 중";
        }
        else
        {
            recorder.Pause();
            paused = true;
            pauseButton.Text = "계속 녹화 (F9)";
            statusLabel.Text = "Ⅱ 일시정지";
        }
    }

    private void StopRecording()
    {
        if (recorder is null || stopping) return;
        stopping = true;
        stopButton.Enabled = false;
        pauseButton.Enabled = false;
        statusLabel.Text = "MP4 저장 중…";
        StopInputMonitoring();
        recorder.Stop();
    }

    private void Recorder_OnRecordingComplete(object? sender, RecordingCompleteEventArgs e)
    {
        if (IsDisposed) return;
        BeginInvoke(() =>
        {
            StopInputMonitoring();
            IReadOnlyList<double>? inputEvents = pendingInputEvents;
            if (inputEvents is { Count: > 0 })
            {
                try { File.WriteAllText(e.FilePath + ".inputs.json", JsonSerializer.Serialize(inputEvents)); }
                catch { /* 분석은 메모리에 있는 시각 정보로 계속 진행 */ }
            }
            CleanupRecorder();
            statusLabel.Text = "저장 완료 · 분석 준비 중…";
            fileLabel.Text = $"저장 위치: {e.FilePath}";
            _ = AnalyzeVideoAsync(e.FilePath, inputEvents);
        });
    }

    private void Recorder_OnRecordingFailed(object? sender, RecordingFailedEventArgs e)
    {
        if (IsDisposed) return;
        BeginInvoke(() =>
        {
            StopInputMonitoring();
            CleanupRecorder();
            statusLabel.Text = "녹화 실패";
            MessageBox.Show(this, $"녹화 중 오류가 발생했습니다.\n\n{e.Error}", "녹화 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
        });
    }

    private void SetRecordingUi(string status)
    {
        startButton.Enabled = false;
        refreshButton.Enabled = false;
        windowList.Enabled = false;
        cursorCheck.Enabled = false;
        analyzeButton.Enabled = false;
        pauseButton.Enabled = true;
        stopButton.Enabled = true;
        statusLabel.Text = status;
        fileLabel.Text = $"저장 위치: {outputPath}";
    }

    private void CleanupRecorder()
    {
        inputMonitor?.Dispose();
        inputMonitor = null;
        recorder?.Dispose();
        recorder = null;
        paused = false;
        stopping = false;
        startButton.Enabled = true;
        refreshButton.Enabled = true;
        windowList.Enabled = true;
        cursorCheck.Enabled = true;
        analyzeButton.Enabled = true;
        pauseButton.Enabled = false;
        pauseButton.Text = "일시정지 (F9)";
        stopButton.Enabled = false;
    }

    private async Task SelectAndAnalyzeAsync()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "MP4 동영상 (*.mp4)|*.mp4|모든 동영상|*.mp4;*.avi;*.mov;*.mkv",
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            await AnalyzeVideoAsync(dialog.FileName, LoadInputEvents(dialog.FileName));
    }

    private async Task AnalyzeVideoAsync(string path, IReadOnlyList<double>? inputEvents)
    {
        analyzeButton.Enabled = false;
        startButton.Enabled = false;
        var progress = new Progress<int>(percent => statusLabel.Text = $"영상 분석 중… {percent}%");
        try
        {
            VideoAnalysis analysis = await VideoAnalyzer.AnalyzeAsync(path, inputEvents, progress);
            statusLabel.Text = $"분석 완료 · 최고 위험도 {analysis.PeakRisk:0}/100";
            using var resultForm = new AnalysisForm(analysis);
            resultForm.ShowDialog(this);
        }
        catch (Exception ex)
        {
            statusLabel.Text = "분석 실패";
            MessageBox.Show(this, $"영상을 분석하지 못했습니다.\n\n{ex.Message}", "분석 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            analyzeButton.Enabled = true;
            startButton.Enabled = recorder is null;
        }
    }

    private void StopInputMonitoring()
    {
        if (inputMonitor is null) return;
        pendingInputEvents = inputMonitor.Stop();
        inputMonitor.Dispose();
        inputMonitor = null;
    }

    private static IReadOnlyList<double>? LoadInputEvents(string videoPath)
    {
        string sidecar = videoPath + ".inputs.json";
        if (!File.Exists(sidecar)) return null;
        try { return JsonSerializer.Deserialize<double[]>(File.ReadAllText(sidecar)); }
        catch { return null; }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (recorder is null) return;
        var result = MessageBox.Show(this, "녹화를 정지하고 프로그램을 종료할까요?", "녹화 중", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        StopInputMonitoring();
        recorder.Stop();
    }
}
