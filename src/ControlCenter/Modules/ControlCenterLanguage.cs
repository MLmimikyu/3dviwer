using System.Globalization;

namespace ControlCenter.Modules;

public enum UiLanguage
{
    Korean,
    English
}

/// <summary>
/// Korean/English switch shared by the Control Center and its modules. Korean text written in the code is the key;
/// its English version is looked up, so a screen built in Korean can be switched by walking its controls.
/// </summary>
public static class ControlCenterLanguage
{
    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> Korean = new(StringComparer.Ordinal);
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotionSicknessDetector", "settings", "language.txt");

    static ControlCenterLanguage()
    {
        try
        {
            if (File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() == "en") Current = UiLanguage.English;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Korean is the default when the saved choice cannot be read.
        }
    }

    public static UiLanguage Current { get; private set; } = UiLanguage.Korean;

    public static bool IsEnglish => Current == UiLanguage.English;

    /// <summary>Culture for dates such as weekday names.</summary>
    public static CultureInfo Culture => IsEnglish ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("ko-KR");

    /// <summary>Raised after the language changes, so each screen can refresh text it builds at run time.</summary>
    public static event Action? Changed;

    /// <summary>Adds Korean → English pairs. Modules call this once with their own texts.</summary>
    public static void AddTranslations(IEnumerable<KeyValuePair<string, string>> pairs)
    {
        foreach (var (korean, english) in pairs)
        {
            English[korean] = english;
            Korean[english] = korean;
        }
    }

    /// <summary>The text in the current language. Text without a translation is returned unchanged.</summary>
    public static string Text(string korean) =>
        IsEnglish && English.TryGetValue(korean, out var english) ? english : korean;

    /// <summary>Picks between two texts that are built differently in each language.</summary>
    public static string Pick(string korean, string english) => IsEnglish ? english : korean;

    public static void Set(UiLanguage language)
    {
        if (language == Current) return;
        Current = language;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, language == UiLanguage.English ? "en" : "ko");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The switch still works for this run; only the remembered choice is lost.
        }
        Changed?.Invoke();
    }

    /// <summary>
    /// Switches the text of every control under <paramref name="root"/> that matches a known Korean or English text.
    /// Text the user typed or picked (text boxes, lists, number boxes) is left alone.
    /// </summary>
    public static void Apply(Control root)
    {
        if (root is not (TextBoxBase or ListControl or UpDownBase))
        {
            if (Swap(root.Text) is { } text) root.Text = text;
            if (Swap(root.AccessibleName) is { } name) root.AccessibleName = name;
        }
        foreach (Control child in root.Controls) Apply(child);
    }

    private static string? Swap(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (IsEnglish) return English.TryGetValue(text, out var english) ? english : null;
        return Korean.TryGetValue(text, out var korean) ? korean : null;
    }
}
