using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.Core.Focus;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;

namespace SysPulse.App.Ui;

/// <summary>
/// 2026 Process & Application Manager Table matching the exact layout,
/// real executable icons, multi-selection, and category badges of the reference design.
/// </summary>
public sealed class ProcessListView
{
    private List<ProcessInfoItem> _items = new(256);
    private List<ProcessInfoItem> _userApps = new(128);
    private List<ProcessInfoItem> _systemProcesses = new(128);
    private readonly HashSet<uint> _selectedPids = new();

    private string _filterQuery = string.Empty;
    private bool _showSystemProcesses;
    private int _scrollOffset;

    public int SelectedCount => _selectedPids.Count;
    public int UserAppCount => _userApps.Count;
    public int SystemProcessCount => _systemProcesses.Count;

    public void SetProcesses(List<ProcessInfoItem> processes)
    {
        _items = processes;
        CategorizeAndFilter();
    }

    public void SetFilter(string query)
    {
        _filterQuery = query.Trim();
        CategorizeAndFilter();
    }

    public void ToggleShowSystemProcesses()
    {
        _showSystemProcesses = !_showSystemProcesses;
    }

    private void CategorizeAndFilter()
    {
        _userApps.Clear();
        _systemProcesses.Clear();

        bool isPersian = Strings.IsRtl;

        foreach (var item in _items)
        {
            if (item.ProcessId == 0) continue; // Exclude idle

            var (friendly, cat, isUser) = AppClassifier.Classify(item.Name, isPersian);

            if (!string.IsNullOrEmpty(_filterQuery))
            {
                if (!friendly.Contains(_filterQuery, StringComparison.OrdinalIgnoreCase) &&
                    !item.Name.Contains(_filterQuery, StringComparison.OrdinalIgnoreCase) &&
                    !cat.Contains(_filterQuery, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            if (isUser)
            {
                _userApps.Add(item);
            }
            else
            {
                _systemProcesses.Add(item);
            }
        }

        // Sort user apps by RAM usage descending (like reference image)
        _userApps = _userApps.OrderByDescending(p => p.WorkingSetBytes).ToList();
        _systemProcesses = _systemProcesses.OrderByDescending(p => p.WorkingSetBytes).ToList();
    }

    public void Scroll(int delta)
    {
        _scrollOffset = Math.Max(0, _scrollOffset - delta);
    }

    public void SelectAll()
    {
        if (_selectedPids.Count == _userApps.Count)
        {
            _selectedPids.Clear();
        }
        else
        {
            foreach (var app in _userApps)
            {
                _selectedPids.Add(app.ProcessId);
            }
        }
    }

    public void ToggleSelect(uint pid)
    {
        if (!_selectedPids.Add(pid))
        {
            _selectedPids.Remove(pid);
        }
    }

    public void HandleClick(int x, int y, RECT bounds, nint parentHwnd)
    {
        const int headerHeight = 92;
        const int rowHeight = 56;

        int toolY = bounds.top + 22;
        if (y >= toolY && y <= toolY + 34)
        {
            int closeSelectedX = bounds.left + 116;
            if (x >= closeSelectedX && x <= closeSelectedX + 116)
            {
                _ = EndSelectedProcessesAsync(parentHwnd);
                return;
            }

            int closeAllX = bounds.left + 240;
            if (x >= closeAllX && x <= closeAllX + 88)
            {
                SelectAll();
                _ = EndSelectedProcessesAsync(parentHwnd);
                return;
            }
        }

        var displayList = _showSystemProcesses ? _userApps.Concat(_systemProcesses).ToList() : _userApps;
        int tableTop = bounds.top + headerHeight;
        int footerTop = bounds.bottom - 44;
        if (y >= tableTop && y < footerTop)
        {
            int index = _scrollOffset + (y - tableTop) / rowHeight;
            if (index >= 0 && index < displayList.Count)
            {
                ToggleSelect(displayList[index].ProcessId);
                return;
            }
        }

        if (y >= footerTop && y <= bounds.bottom)
            ToggleShowSystemProcesses();
    }

    public void Render(nint hdc, RECT bounds)
    {
        DrawKit.DrawCard(hdc, bounds, Theme.ColorCard, Theme.ColorCardBorder);

        bool isPersian = Strings.IsRtl;
        const int headerH = 92;
        const int rowHeight = 56;

        // Header / title
        DrawKit.DrawCardHeader(hdc, bounds, "برنامه‌های باز", "برنامه‌های در حال اجرا در حال حاضر", $"{_userApps.Count} فعال");

        // Header actions, left aligned for a desktop command bar feel.
        var more = new RECT(bounds.left + 20, bounds.top + 22, bounds.left + 56, bounds.top + 56);
        DrawKit.DrawPillButton(hdc, more, "•••", false, Theme.ColorPillBg, 9);
        var closeSelected = new RECT(bounds.left + 66, bounds.top + 22, bounds.left + 182, bounds.top + 56);
        DrawKit.DrawPillButton(hdc, closeSelected, "بستن انتخاب‌شده", _selectedPids.Count > 0, Theme.ColorPillBg, 8);
        var closeAll = new RECT(bounds.left + 192, bounds.top + 22, bounds.left + 280, bounds.top + 56);
        DrawKit.DrawPillButton(hdc, closeAll, "بستن همه", false, Theme.ColorPillBg, 8);

        // Table header
        int tableTop = bounds.top + headerH;
        var tableHeader = new RECT(bounds.left + 14, tableTop, bounds.right - 14, tableTop + 34);
        DrawKit.DrawCard(hdc, tableHeader, Theme.ColorHeaderBar, Theme.ColorDivider);

        int right = bounds.right - 28;
        var checkHeader = new RECT(right - 22, tableTop + 8, right, tableTop + 28);
        DrawKit.DrawGdiText(hdc, "□", checkHeader, 10, Theme.ColorTextDim, 500, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        right -= 32;

        const int nameW = 260;
        const int cpuW = 90;
        const int memW = 118;
        const int ioW = 118;
        DrawKit.DrawGdiText(hdc, "نام برنامه", new RECT(right - nameW, tableTop, right, tableTop + 34), 8, Theme.ColorTextMuted, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        right -= nameW;
        DrawKit.DrawGdiText(hdc, "CPU", new RECT(right - cpuW, tableTop, right, tableTop + 34), 8, Theme.ColorTextMuted, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        right -= cpuW;
        DrawKit.DrawGdiText(hdc, "حافظه", new RECT(right - memW, tableTop, right, tableTop + 34), 8, Theme.ColorTextMuted, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        right -= memW;
        DrawKit.DrawGdiText(hdc, "شبکه / دیسک", new RECT(right - ioW, tableTop, right, tableTop + 34), 8, Theme.ColorTextMuted, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        var displayList = _showSystemProcesses ? _userApps.Concat(_systemProcesses).ToList() : _userApps;
        int y = tableTop + 38;
        int footerTop = bounds.bottom - 44;
        int maxRows = Math.Max(1, (footerTop - y - 4) / rowHeight);
        int startIndex = Math.Min(_scrollOffset, Math.Max(0, displayList.Count - 1));
        int endIndex = Math.Min(displayList.Count, startIndex + maxRows);
        Span<char> span = stackalloc char[32];

        for (int i = startIndex; i < endIndex; i++)
        {
            var item = displayList[i];
            bool selected = _selectedPids.Contains(item.ProcessId);
            var row = new RECT(bounds.left + 14, y, bounds.right - 14, y + rowHeight - 2);

            DrawKit.DrawCard(hdc, row, selected ? Theme.ColorSelection : Theme.ColorCardRaised, selected ? Theme.ColorAccentCyan : Theme.ColorDivider);

            int rowRight = bounds.right - 30;
            DrawKit.DrawCheckbox(hdc, new RECT(rowRight - 20, y + 18, rowRight, y + 38), selected);
            rowRight -= 32;

            IconCache.DrawAppIcon(hdc, item.ProcessId, item.Name, rowRight - 34, y + 11, 34);
            rowRight -= 46;

            var (friendly, category, _) = AppClassifier.Classify(item.Name, isPersian);
            string displayName = friendly.Length > 28 ? friendly[..28] + "…" : friendly;
            DrawKit.DrawGdiText(hdc, displayName, new RECT(rowRight - 214, y + 8, rowRight, y + 30), 10,
                Theme.ColorTextPrimary, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            DrawKit.DrawGdiText(hdc, category, new RECT(rowRight - 214, y + 29, rowRight, y + 48), 7,
                Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= nameW;

            string cpu = $"{item.CpuPercent:F1}%";
            uint cpuColor = item.CpuPercent > 10 ? Theme.ColorNeonCoral : Theme.ColorNeonGreen;
            DrawKit.DrawGdiText(hdc, cpu, new RECT(rowRight - cpuW, y, rowRight, y + rowHeight), 9,
                cpuColor, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= cpuW;

            int memLen = ValueFormatter.FormatBytes(span, item.WorkingSetBytes);
            DrawKit.DrawGdiText(hdc, span[..memLen].ToString(), new RECT(rowRight - memW, y, rowRight, y + rowHeight), 9,
                Theme.ColorTextSecondary, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= memW;

            int ioLen = ValueFormatter.FormatRate(span, item.ReadTransferBytes + item.WriteTransferBytes);
            DrawKit.DrawGdiText(hdc, span[..ioLen].ToString(), new RECT(rowRight - ioW, y, rowRight, y + rowHeight), 9,
                Theme.ColorAccentCyan, 650, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

            // tiny activity bars make the dense table easier to scan.
            int bars = Math.Clamp((int)Math.Round(item.CpuPercent / 4), 1, 10);
            for (int b = 0; b < bars; b++)
            {
                var bar = new RECT(row.left + 16 + b * 5, row.bottom - 9, row.left + 19 + b * 5, row.bottom - 4);
                nint brush = Win32Gdi.CreateSolidBrush(b > 6 ? Theme.ColorNeonAmber : Theme.ColorAccentCyan);
                Win32Gdi.FillRect(hdc, in bar, brush);
                Win32Gdi.DeleteObject(brush);
            }

            y += rowHeight;
        }

        string footer = _showSystemProcesses
            ? $"بستن پردازه‌های سیستمی  ·  {_systemProcesses.Count} پردازه  ∧"
            : $"نمایش برنامه‌های سیستمی  ·  {_systemProcesses.Count} پردازه  ∨";
        DrawKit.DrawGdiText(hdc, footer, new RECT(bounds.left + 16, bounds.bottom - 42, bounds.right - 16, bounds.bottom - 14),
            8, Theme.ColorTextMuted, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    public async Task EndSelectedProcessesAsync(nint parentHwnd)
    {
        await Task.Yield();
        if (_selectedPids.Count == 0) return;

        int choice = Win32.MessageBoxW(
            parentHwnd,
            $"آیا از بستن {_selectedPids.Count} برنامه انتخاب‌شده اطمینان دارید؟",
            "SysPulse - بستن برنامه‌ها",
            Win32.MB_YESNO | Win32.MB_ICONEXCLAMATION);

        if (choice != Win32.IDYES) return;

        foreach (var pid in _selectedPids)
        {
            if (FocusPolicy.IsBlocked(pid, string.Empty)) continue;

            nint hProc = Win32.OpenProcess(Win32.PROCESS_TERMINATE, false, pid);
            if (hProc != 0)
            {
                Win32.TerminateProcess(hProc, 1);
                Win32.CloseHandle(hProc);
            }
        }

        _selectedPids.Clear();
    }
}
