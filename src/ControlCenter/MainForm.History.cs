using System.Diagnostics;
using ControlCenter.Modules;

namespace ControlCenter;

public sealed partial class MainForm
{
    private const int HistoryTabIndex = 4;
    private const int HistoryListLimit = 500;

    // A slider is still being dragged until its value has stopped changing for this long.
    private static readonly TimeSpan SettingSettleTime = TimeSpan.FromSeconds(1);

    private static readonly Dictionary<string, string> HistoryCategoryNames = new(StringComparer.Ordinal)
    {
        ["screen"] = "화면", ["mouse"] = "마우스", ["fov"] = "FOV"
    };

    /// <summary>Last recorded value of one setting and the edit in progress, if any.</summary>
    private sealed class SettingTracker
    {
        public required ControlCenterMetric Recorded { get; set; }
        public ControlCenterMetric? Pending { get; set; }
        public DateTimeOffset PendingSince { get; set; }
        public DateTimeOffset LastMove { get; set; }
    }

    private readonly CorrectionHistory history = new(Path.Combine(DataDirectory, "history"));
    private readonly System.Windows.Forms.Timer historyTimer = new() { Interval = 250 };
    private readonly Panel historyPage = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(14), Visible = false };
    private readonly ListBox historyList = new()
    {
        Location = new Point(16, 66), Size = new Size(398, 520), BorderStyle = BorderStyle.None, BackColor = MainPanelSurface,
        ForeColor = TextMain, Font = new Font(UiFont, 9.5F), DrawMode = DrawMode.OwnerDrawVariable, ItemHeight = 24,
        IntegralHeight = false, SelectionMode = SelectionMode.None
    };
    private readonly Label historyStatus = new() { AutoSize = true, ForeColor = TextMuted, BackColor = Color.Transparent, Font = new Font(UiFont, 9F) };
    private readonly Dictionary<string, SettingTracker> settingTrackers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> lastHistoryToggles = new(StringComparer.Ordinal);
    private bool historyChanged;

    private void InitializeHistory()
    {
        historyTimer.Tick += (_, _) =>
        {
            RecordHistoryTick();
            if (historyChanged && historyPage.Visible) RefreshHistoryView();
        };
        // The first tick runs after Shown, so the values the app starts with become the silent baseline.
        Shown += (_, _) => historyTimer.Start();
        FormClosed += (_, _) => historyTimer.Dispose();
    }

    /// <summary>
    /// Records only what reaches the game: a correction being switched on (with every value it starts with) and
    /// settings changed while that correction is on. A change is written once the value has stopped moving,
    /// stamped with the moment it first started to change, so dragging a slider gives one line, not dozens.
    /// Changes made while a correction is off are not recorded; they show in the next switch-on line.
    /// </summary>
    private void RecordHistoryTick(bool flushPending = false)
    {
        DateTimeOffset now = DateTimeOffset.Now;
        var metrics = CurrentSettingMetrics().ToArray();
        var toggles = CurrentToggles().ToDictionary(toggle => toggle.Key, toggle => toggle.On, StringComparer.Ordinal);
        bool WasOn(string category) => lastHistoryToggles.GetValueOrDefault(category);
        bool IsOn(string category) => toggles.GetValueOrDefault(category);

        foreach (var metric in metrics)
        {
            string category = HistoryCategory(metric.Key);
            if (!settingTrackers.TryGetValue(metric.Key, out var tracker))
            {
                // Values present when the app starts (or after the history is cleared) are not edits.
                settingTrackers[metric.Key] = new SettingTracker { Recorded = metric };
                continue;
            }
            if (!WasOn(category))
            {
                // Off: the change does not affect the game yet, so it only moves the baseline.
                tracker.Recorded = metric;
                tracker.Pending = null;
                continue;
            }
            if (metric.Value.Equals(tracker.Recorded.Value))
            {
                tracker.Pending = null;
                continue;
            }
            if (tracker.Pending is null)
            {
                tracker.PendingSince = now;
                tracker.LastMove = now;
            }
            else if (!metric.Value.Equals(tracker.Pending.Value))
            {
                tracker.LastMove = now;
            }
            tracker.Pending = metric;
            // Switching off ends the edit, so an edit still settling is written now.
            bool settled = flushPending || !IsOn(category) || now - tracker.LastMove >= SettingSettleTime;
            if (!settled) continue;

            var previous = tracker.Recorded;
            history.Append(new HistoryEntry
            {
                Time = tracker.PendingSince, Type = "setting", Key = metric.Key, Label = metric.Label,
                Value = metric.Value, Previous = previous.Value,
                Unit = metric.Text is null ? metric.Unit : null,
                Text = metric.Text, PreviousText = previous.Text
            });
            tracker.Recorded = metric;
            tracker.Pending = null;
            historyChanged = true;
        }

        foreach (var (category, on) in toggles)
        {
            bool was = WasOn(category);
            lastHistoryToggles[category] = on;
            if (was || !on) continue;
            var values = metrics.Where(metric => HistoryCategory(metric.Key) == category).ToArray();
            history.Append(new HistoryEntry
            {
                Time = now, Type = "toggle", Key = category, Label = HistoryCategoryStoredName(category) + " 보정", On = true,
                Text = string.Join(" · ", values.Select(metric => $"{metric.Label} {FormatSettingValue(metric)}")),
                Values = values.ToDictionary(metric => metric.Key, metric => metric.Value, StringComparer.Ordinal)
            });
            historyChanged = true;
        }
    }

    private static string HistoryCategory(string key) => key.Split('.')[0];

    private static string FormatSettingValue(ControlCenterMetric metric) =>
        metric.Text ?? FormatHistoryNumber(metric.Value) + FormatUnit(metric.Unit);

    private static string FormatUnit(string unit) => unit.Length == 0 ? "" : unit == "%" ? "%" : " " + unit;

    private IEnumerable<ControlCenterMetric> CurrentSettingMetrics()
    {
        var colorModes = CalmFilter.ColorFilterModes.Names;
        yield return new("screen.strength", "밝기 보정 강도", brightnessStrength.Value, "%");
        yield return new("screen.threshold", "밝기 판정 기준", (double)darkThreshold.Value, "");
        yield return new("screen.mode", "색상 모드", colorModeIndex, "", colorModeIndex < colorModes.Count ? colorModes[colorModeIndex] : colorModeIndex.ToString());
        yield return new("screen.reference", "중앙 기준점", referencePoint.Checked ? 1 : 0, "", referencePoint.Checked ? "표시" : "숨김");
        yield return new("mouse.maxSpeed", "절대 속도 상한", mouseSpeedSlider.Value, "px/s");
        yield return new("mouse.sensitivity", "절대 감도", mouseSensitivitySlider.Value, "%");
        yield return new("mouse.smoothing", "부드러움", mouseSmoothing.Value, "%");
        foreach (var module in modules.Values.OfType<IControlCenterMetricsModule>())
        {
            IReadOnlyList<ControlCenterMetric> metrics;
            try { metrics = module.GetSettingMetrics(); }
            catch (Exception exception)
            {
                Debug.WriteLine($"History: setting metrics failed: {exception.Message}");
                continue;
            }
            foreach (var metric in metrics) yield return metric;
        }
    }

    private IEnumerable<(string Key, bool On)> CurrentToggles()
    {
        yield return ("screen", colorCorrection.IsEnabled);
        yield return ("mouse", mouseCorrection.IsEnabled);
        foreach (var module in modules.Values)
            if (module is IControlCenterCorrectionModule correction)
                yield return (module.Id, correction.IsEnabled);
    }

    /// <summary>Korean category name written to the history file, whatever the display language.</summary>
    private static string HistoryCategoryStoredName(string category) =>
        HistoryCategoryNames.TryGetValue(category, out var name) ? name : category;

    private static string HistoryCategoryName(string key)
    {
        string category = key.Split('.')[0];
        return HistoryCategoryNames.TryGetValue(category, out var name) ? L(name) : category;
    }

    private void BuildHistoryPage()
    {
        var card = NewCard(430, 650);
        card.Controls.Add(CardTitle("설정 변경 기록"));
        card.Controls.Add(new Label
        {
            Text = "보정을 켤 때의 수치와 켜진 동안 바꾼 설정을 최근 순으로 보여줍니다.", AutoSize = true, ForeColor = TextMuted,
            BackColor = Color.Transparent, Font = new Font(UiFont, 9F), Location = new Point(16, 42)
        });
        historyList.MeasureItem += MeasureHistoryItem;
        historyList.DrawItem += DrawHistoryItem;
        card.Controls.Add(historyList);
        var openFolder = QuietButton("기록 폴더 열기");
        openFolder.Location = new Point(16, 598);
        openFolder.Click += (_, _) => RunSettingsAction("폴더 열기", () =>
        {
            Directory.CreateDirectory(history.Directory);
            OpenFolder(history.Directory);
        });
        var clear = QuietButton("기록 삭제");
        clear.Location = new Point(160, 598);
        clear.Click += (_, _) => ClearHistory();
        historyStatus.Location = new Point(262, 608);
        // Button widths change with the language, so the second button and the status follow the first.
        void Arrange()
        {
            clear.Left = openFolder.Right + 8;
            historyStatus.Left = clear.Right + 10;
        }
        openFolder.SizeChanged += (_, _) => Arrange();
        clear.SizeChanged += (_, _) => Arrange();
        Arrange();
        card.Controls.AddRange([openFolder, clear, historyStatus]);
        historyPage.Controls.Add(card);
    }

    private void RefreshHistoryView()
    {
        historyChanged = false;
        historyList.BeginUpdate();
        historyList.Items.Clear();
        DateTime? day = null;
        foreach (var entry in history.LoadRecent(HistoryListLimit))
        {
            DateTime date = entry.Time.LocalDateTime.Date;
            if (day != date)
            {
                historyList.Items.Add(date);
                day = date;
            }
            historyList.Items.Add(entry);
        }
        if (historyList.Items.Count == 0) historyList.Items.Add("아직 바꾼 설정이 없습니다.");
        historyList.EndUpdate();
        historyStatus.Text = history.LastError ?? string.Empty;
        historyStatus.ForeColor = history.LastError is null ? TextMuted : Color.FromArgb(255, 145, 125);
    }

    /// <summary>"14:03:10  마우스 · 절대 속도 상한   5,000 → 3,000 px/s (-2,000)".</summary>
    private void DrawHistoryItem(object? sender, DrawItemEventArgs e)
    {
        e.Graphics.FillRectangle(new SolidBrush(MainPanelSurface), e.Bounds);
        if (e.Index < 0) return;
        const TextFormatFlags left = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        const TextFormatFlags right = TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix;
        object item = historyList.Items[e.Index];
        var font = historyList.Font;
        switch (item)
        {
            case DateTime date:
                using (var band = new SolidBrush(Color.FromArgb(31, 49, 74))) e.Graphics.FillRectangle(band, e.Bounds);
                var culture = ControlCenterLanguage.Culture;
                string title = date == DateTime.Today ? $"{L("오늘")} · " + date.ToString("MM.dd (ddd)", culture) : date.ToString("yyyy.MM.dd (ddd)", culture);
                TextRenderer.DrawText(e.Graphics, title, font, Inset(e.Bounds, 6), Accent, left);
                return;
            case HistoryEntry entry:
                var timeBounds = new Rectangle(e.Bounds.Left + 6, e.Bounds.Top, 66, 24);
                TextRenderer.DrawText(e.Graphics, entry.Time.LocalDateTime.ToString("HH:mm:ss"), font, timeBounds, TextMuted, left);
                var rest = new Rectangle(timeBounds.Right + 4, e.Bounds.Top, e.Bounds.Right - timeBounds.Right - 10, e.Bounds.Height);
                if (entry.Type == "toggle")
                {
                    var titleBounds = rest with { Height = 24 };
                    TextRenderer.DrawText(e.Graphics, $"{L(entry.Label)} {L(entry.On == true ? "켬" : "끔")}", font, titleBounds, TextMain, left);
                    string detail = ToggleDetailText(entry);
                    if (detail.Length > 0)
                        TextRenderer.DrawText(e.Graphics, WrapSettingList(detail, font, HistoryDetailWidth), font, ToggleDetailBounds(rest), Accent, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    return;
                }
                string change = FormatSettingChange(entry);
                int changeWidth = Math.Min(rest.Width - 90, TextRenderer.MeasureText(change, font).Width + 4);
                var nameBounds = rest with { Width = rest.Width - changeWidth - 6 };
                TextRenderer.DrawText(e.Graphics, $"{HistoryCategoryName(entry.Key)} · {L(entry.Label)}", font, nameBounds, TextMain, left);
                TextRenderer.DrawText(e.Graphics, change, font, rest, Accent, right);
                return;
            default:
                TextRenderer.DrawText(e.Graphics, L(item.ToString() ?? string.Empty), font, Inset(e.Bounds, 6), TextMuted, left);
                return;
        }
    }

    private static Rectangle Inset(Rectangle bounds, int left) => bounds with { X = bounds.X + left, Width = bounds.Width - left };

    // Width left for text after the time column: list width minus margins and the 66 px time column.
    private int HistoryDetailWidth => historyList.ClientSize.Width - 86;

    private static Rectangle ToggleDetailBounds(Rectangle rest) => new(rest.Left, rest.Top + 22, rest.Width, rest.Height - 24);

    /// <summary>A switch-on line also lists every value it started with, wrapped below the title.</summary>
    private void MeasureHistoryItem(object? sender, MeasureItemEventArgs e)
    {
        e.ItemHeight = 24;
        if (e.Index < 0 || historyList.Items[e.Index] is not HistoryEntry { Type: "toggle" } entry) return;
        string text = ToggleDetailText(entry);
        if (text.Length == 0) return;
        var size = TextRenderer.MeasureText(e.Graphics, WrapSettingList(text, historyList.Font, HistoryDetailWidth), historyList.Font,
            new Size(HistoryDetailWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        e.ItemHeight = Math.Min(255, 26 + size.Height + 4);
    }

    /// <summary>Breaks "a · b · c" between items so a setting and its value never split across lines.</summary>
    private static string WrapSettingList(string text, Font font, int width)
    {
        var lines = new List<string>();
        string line = string.Empty;
        foreach (string item in text.Split(" · "))
        {
            string candidate = line.Length == 0 ? item : line + " · " + item;
            if (line.Length > 0 && TextRenderer.MeasureText(candidate, font).Width > width)
            {
                lines.Add(line + " ·");
                line = item;
            }
            else line = candidate;
        }
        lines.Add(line);
        return string.Join("\n", lines);
    }

    /// <summary>Numbers read "old → new unit (±difference)"; named choices read "old → new".</summary>
    private static string FormatSettingChange(HistoryEntry entry)
    {
        if (entry.Unit is null) return $"{L(entry.PreviousText ?? string.Empty)} → {L(entry.Text ?? string.Empty)}";
        double previous = entry.Previous ?? 0;
        double value = entry.Value ?? 0;
        string unit = FormatUnit(entry.Unit);
        double difference = value - previous;
        string sign = difference > 0 ? "+" : difference < 0 ? "-" : "±";
        return $"{FormatHistoryNumber(previous)} → {FormatHistoryNumber(value)}{unit} ({sign}{FormatHistoryNumber(Math.Abs(difference))})";
    }

    /// <summary>The values of a switch-on line in the current language, rebuilt from the stored numbers.</summary>
    private string ToggleDetailText(HistoryEntry entry)
    {
        if (entry.Values is null) return entry.Text ?? string.Empty;
        var metrics = CurrentSettingMetrics().ToDictionary(metric => metric.Key, StringComparer.Ordinal);
        return string.Join(" · ", entry.Values.Select(pair => metrics.TryGetValue(pair.Key, out var metric)
            ? $"{L(metric.Label)} {SettingValueText(pair.Key, pair.Value, metric.Unit)}"
            : $"{pair.Key} {FormatHistoryNumber(pair.Value)}"));
    }

    private static string SettingValueText(string key, double value, string unit)
    {
        var modes = CalmFilter.ColorFilterModes.Names;
        return key switch
        {
            "screen.mode" => L(modes[Math.Clamp((int)value, 0, modes.Count - 1)]),
            "screen.reference" => L(value >= 1 ? "표시" : "숨김"),
            "fov.keys" => L(value >= 1 ? "켜짐" : "꺼짐"),
            _ => FormatHistoryNumber(value) + FormatUnit(unit)
        };
    }

    private static string FormatHistoryNumber(double value) =>
        Math.Abs(value) >= 1000 ? value.ToString("#,0") : value.ToString("0.#");

    private void ClearHistory()
    {
        var answer = MessageBox.Show(drawerPopup,
            L("저장된 설정 변경 기록을 모두 삭제합니다. 삭제한 기록은 되돌릴 수 없습니다.\n계속할까요?"),
            L("기록 삭제"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        RunSettingsAction("기록 삭제", () =>
        {
            history.Clear();
            RefreshHistoryView();
        });
    }
}
