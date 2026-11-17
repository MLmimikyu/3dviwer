namespace MotionSickness.Common;

internal static class WindowChoiceList
{
    internal static void Replace(ComboBox comboBox, IEnumerable<WindowChoice> choices, IntPtr preferredHandle = default, bool selectFirstWhenMissing = true)
    {
        WindowChoice[] items = choices.OrderBy(choice => choice.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        comboBox.BeginUpdate();
        try
        {
            comboBox.Items.Clear();
            comboBox.Items.AddRange(items);
            int preferredIndex = Array.FindIndex(items, choice => choice.Handle == preferredHandle);
            comboBox.SelectedIndex = preferredIndex >= 0 ? preferredIndex : selectFirstWhenMissing && items.Length > 0 ? 0 : -1;
        }
        finally { comboBox.EndUpdate(); }
    }

    internal static void ReplaceWithSingle(ComboBox comboBox, IntPtr handle, string title) =>
        Replace(comboBox, [new WindowChoice(handle, title)]);
}
