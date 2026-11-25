using MotionSickness.Common;

namespace ControlCenter;

public sealed partial class MainForm
{
    private void OpenTab(int index)
    {
        if (index < 0 || index >= pages.Length || (index < 2 && targetPicker.SelectedItem is not WindowChoice)) return;
        if (drawerOpen && selectedTab == index) { CollapseDrawer(); return; }
        drawerAnimationTimer.Stop();
        revealingSectionsSequentially = false;
        accordionAnimationTarget = null;
        selectedTab = index;
        drawerOpen = true;
        drawer.Visible = true;
        Opacity = 1.0;
        for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].BackColor = i == index ? Color.FromArgb(27, 83, 73) : Color.FromArgb(31, 49, 74);
            tabs[i].ForeColor = i == index ? Color.White : TextMain;
        }
        UpdateDrawerHeight();
        if (!drawerPopup.Visible) drawerPopup.Show(this);
        drawerPopup.BringToFront();
        if (index == 0) BeginIntegratedReveal();
        if (index == 2) RefreshAutoFitReports();
        if (index == HistoryTabIndex) RefreshHistoryView();
    }

    private void CollapseDrawer()
    {
        drawerAnimationTimer.Stop();
        revealingSectionsSequentially = false;
        accordionAnimationTarget = null;
        foreach (AccordionSection section in integratedSections)
        {
            section.IsExpanded = false;
            section.Body.Visible = false;
            section.Root.Height = AccordionHeaderHeight;
            UpdateAccordionHeader(section);
        }
        drawerOpen = false;
        drawer.Visible = false;
        drawerPopup.Hide();
        drawerPopup.ClientSize = new Size(1, 1);
        Opacity = 1.0;
        UpdateDrawerHeight();
    }

    private void ToggleExpanded()
    {
        large = !large;
        if (!drawerOpen)
        {
            OpenTab(targetPicker.SelectedItem is WindowChoice ? Math.Max(selectedTab, 0) : 3);
            return;
        }
        UpdateDrawerHeight();
    }

    private int GetDrawerHeight()
    {
        if (large) return ExpandedHeight();
        return selectedTab switch { 0 => 740, HistoryTabIndex => 720, _ => 590 };
    }

    private static int ExpandedHeight() => Math.Max(500, Screen.PrimaryScreen?.WorkingArea.Height - 30 ?? 760);

    private void UpdateDrawerHeight()
    {
        drawerPreferredHeight = GetDrawerHeight();
        PositionDrawerPopup();
    }

    private void PositionDrawerPopup()
    {
        var area = Screen.FromControl(this).WorkingArea;
        int maxWidth = Math.Max(1, area.Width - 16);
        int popupWidth = Math.Min(550, maxWidth);
        int spaceAbove = Math.Max(0, Top - area.Top - 8);
        int spaceBelow = Math.Max(0, area.Bottom - Bottom - 8);
        bool openAbove = spaceBelow < drawerPreferredHeight && spaceAbove > spaceBelow;
        int availableHeight = openAbove ? spaceAbove : spaceBelow;
        int popupHeight = Math.Min(drawerPreferredHeight, availableHeight);
        if (popupHeight <= 0) return;

        drawerPopup.ClientSize = new Size(popupWidth, popupHeight);
        int minX = area.Left + 8;
        int maxX = Math.Max(minX, area.Right - popupWidth - 8);
        int x = Math.Clamp(Left, minX, maxX);
        int y = openAbove ? Top - popupHeight : Bottom;
        y = Math.Clamp(y, area.Top + 8, area.Bottom - popupHeight - 8);
        drawerPopup.Location = new Point(x, y);
    }

    private void DockToTopRight()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 14, area.Top + 14);
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || sender is Button) return;
        dragging = true;
        dragStart = Cursor.Position;
        formStart = Location;
    }

    private void ContinueDrag(object? sender, MouseEventArgs e)
    {
        if (!dragging) return;
        Point now = Cursor.Position;
        Location = new Point(formStart.X + now.X - dragStart.X, formStart.Y + now.Y - dragStart.Y);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
    }
}
