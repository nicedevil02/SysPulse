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
        int headerHeight = 74;
        int rowHeight = 44;

        // 1. Toolbar Action Buttons
        int toolY = bounds.top + 16;
        if (y >= toolY && y <= toolY + 36)
        {
            // Close Selected Button
            int btnCloseSelX = bounds.left + 90;
            if (x >= btnCloseSelX && x <= btnCloseSelX + 110)
            {
                _ = EndSelectedProcessesAsync(parentHwnd);
                return;
            }

            // Close All Button
            int btnCloseAllX = bounds.left + 210;
            if (x >= btnCloseAllX && x <= btnCloseAllX + 90)
            {
                SelectAll();
                _ = EndSelectedProcessesAsync(parentHwnd);
                return;
            }
        }

        // 2. Process Rows
        var displayList = _showSystemProcesses ? _userApps.Concat(_systemProcesses).ToList() : _userApps;

        int tableTop = bounds.top + headerHeight;
        if (y >= tableTop && y < bounds.bottom - 40)
        {
            int index = _scrollOffset + (y - tableTop) / rowHeight;
            if (index >= 0 && index < displayList.Count)
            {
                uint pid = displayList[index].ProcessId;
                ToggleSelect(pid);
                return;
            }
        }

        // 3. System Processes Accordion Toggle
        if (y >= bounds.bottom - 36 && y <= bounds.bottom)
        {
            ToggleShowSystemProcesses();
        }
    }

    public void Render(nint hdc, RECT bounds)
    {
        // 1. Panel Container Base Card
        DrawKit.DrawCard(hdc, bounds);

        bool isPersian = Strings.IsRtl;

        // 2. Top Header Bar
        int headerH = 74;
        var headerRect = new RECT(bounds.left, bounds.top, bounds.right, bounds.top + headerH);

        // Active Apps Title & Subtitle (RTL Right side)
        int titleRight = bounds.right - 20;
        DrawKit.DrawGdiText(hdc, "برنامه‌های باز", new RECT(titleRight - 150, bounds.top + 12, titleRight, bounds.top + 36), 16, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "برنامه‌های در حال اجرا در حال حاضر", new RECT(titleRight - 220, bounds.top + 38, titleRight, bounds.top + 58), 10, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        // Count Pill ("۱۲ برنامه فعال")
        string countText = $"{_userApps.Count} برنامه فعال";
        var countPillRect = new RECT(titleRight - 330, bounds.top + 18, titleRight - 230, bounds.top + 46);
        nint countPillBrush = Win32Gdi.CreateSolidBrush(Theme.ColorPillBg);
        Win32Gdi.FillRect(hdc, in countPillRect, countPillBrush);
        Win32Gdi.DeleteObject(countPillBrush);
        DrawKit.DrawGdiText(hdc, countText, countPillRect, 10, Theme.ColorTextSecondary, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        // Action Toolbar (Left side of header)
        int toolLeft = bounds.left + 16;
        var btnOptRect = new RECT(toolLeft, bounds.top + 16, toolLeft + 36, bounds.top + 48);
        DrawKit.DrawPillButton(hdc, btnOptRect, "...", false);

        var btnCloseSelRect = new RECT(toolLeft + 44, bounds.top + 16, toolLeft + 150, bounds.top + 48);
        DrawKit.DrawPillButton(hdc, btnCloseSelRect, "بستن انتخاب‌شده", _selectedPids.Count > 0, Theme.ColorPillBg, 10);

        var btnCloseAllRect = new RECT(toolLeft + 158, bounds.top + 16, toolLeft + 248, bounds.top + 48);
        DrawKit.DrawPillButton(hdc, btnCloseAllRect, "بستن همه", false, Theme.ColorPillBg, 10);

        // 3. Table Column Headers
        int colHeaderY = bounds.top + headerH;
        int colHeaderH = 32;
        var colHeaderRect = new RECT(bounds.left + 14, colHeaderY, bounds.right - 14, colHeaderY + colHeaderH);
        nint chBrush = Win32Gdi.CreateSolidBrush(Theme.ColorSidebar);
        Win32Gdi.FillRect(hdc, in colHeaderRect, chBrush);
        Win32Gdi.DeleteObject(chBrush);

        int curRight = bounds.right - 24;

        // Checkbox header column
        curRight -= 30;

        // App Name column
        int colNameW = 200;
        DrawKit.DrawGdiText(hdc, "نام برنامه", new RECT(curRight - colNameW, colHeaderY, curRight, colHeaderY + colHeaderH), 10, Theme.ColorTextSecondary, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        curRight -= colNameW;

        // CPU column
        int colCpuW = 75;
        DrawKit.DrawGdiText(hdc, "CPU", new RECT(curRight - colCpuW, colHeaderY, curRight, colHeaderY + colHeaderH), 10, Theme.ColorTextSecondary, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        curRight -= colCpuW;

        // Memory column
        int colMemW = 100;
        DrawKit.DrawGdiText(hdc, "حافظه", new RECT(curRight - colMemW, colHeaderY, curRight, colHeaderY + colHeaderH), 10, Theme.ColorTextSecondary, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        curRight -= colMemW;

        // Network column (Renamed to I/O Activity because it shows Disk I/O)
        int colNetW = 100;
        DrawKit.DrawGdiText(hdc, "دیسک / شبکه", new RECT(curRight - colNetW, colHeaderY, curRight, colHeaderY + colHeaderH), 10, Theme.ColorTextSecondary, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        // 4. Render Rows
        var displayList = _showSystemProcesses ? _userApps.Concat(_systemProcesses).ToList() : _userApps;

        int rowHeight = 44;
        int y = colHeaderY + colHeaderH + 4;
        int maxRows = (bounds.Height - headerH - colHeaderH - 50) / rowHeight;
        int startIndex = Math.Min(_scrollOffset, Math.Max(0, displayList.Count - 1));
        int endIndex = Math.Min(displayList.Count, startIndex + maxRows);

        Span<char> span = stackalloc char[32];

        for (int i = startIndex; i < endIndex; i++)
        {
            var item = displayList[i];
            bool isChecked = _selectedPids.Contains(item.ProcessId);

            var rowRect = new RECT(bounds.left + 14, y, bounds.right - 14, y + rowHeight);

            if (isChecked)
            {
                nint selBrush = Win32Gdi.CreateSolidBrush(Theme.ColorSelection);
                Win32Gdi.FillRect(hdc, in rowRect, selBrush);
                Win32Gdi.DeleteObject(selBrush);
            }

            int rowRight = bounds.right - 24;

            // Checkbox
            var chkRect = new RECT(rowRight - 20, y + 13, rowRight - 2, y + 31);
            DrawKit.DrawCheckbox(hdc, chkRect, isChecked);
            rowRight -= 30;

            // Real App Icon (24x24)
            IconCache.DrawAppIcon(hdc, item.ProcessId, item.Name, rowRight - 28, y + 10, 24);
            rowRight -= 38;

            // 2-Line App Name & Category
            var (friendly, category, _) = AppClassifier.Classify(item.Name, isPersian);
            string nameDisplay = friendly.Length > 18 ? friendly[..18] + ".." : friendly;

            DrawKit.DrawGdiText(hdc, nameDisplay, new RECT(rowRight - 160, y + 4, rowRight, y + 24), 11, Theme.ColorTextPrimary, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            DrawKit.DrawGdiText(hdc, category, new RECT(rowRight - 160, y + 24, rowRight, y + 40), 9, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= 160;

            // CPU %
            string cpuStr = $"{item.CpuPercent:F1}%";
            uint cpuColor = item.CpuPercent > 10.0 ? Theme.ColorNeonCoral : Theme.ColorNeonGreen;
            DrawKit.DrawGdiText(hdc, cpuStr, new RECT(rowRight - colCpuW, y, rowRight, y + rowHeight), 10, cpuColor, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= colCpuW;

            // Memory (MB)
            int memLen = ValueFormatter.FormatBytes(span, item.WorkingSetBytes);
            string memStr = span[..memLen].ToString();
            DrawKit.DrawGdiText(hdc, memStr, new RECT(rowRight - colMemW, y, rowRight, y + rowHeight), 10, Theme.ColorTextPrimary, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= colMemW;

            // Network Rate (e.g. "1.2 MB/s" in Neon Green)
            int netLen = ValueFormatter.FormatRate(span, item.ReadTransferBytes + item.WriteTransferBytes);
            string netStr = span[..netLen].ToString();
            DrawKit.DrawGdiText(hdc, netStr, new RECT(rowRight - colNetW, y, rowRight, y + rowHeight), 10, Theme.ColorNeonGreen, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            rowRight -= colNetW;

            // Context Menu button `⋮`
            var optRect = new RECT(bounds.left + 20, y + 10, bounds.left + 42, y + 34);
            DrawKit.DrawGdiText(hdc, "⋮", optRect, 12, Theme.ColorTextSecondary, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

            y += rowHeight;
        }

        // 5. Bottom System Processes Accordion
        int accY = bounds.bottom - 34;
        string accText = _showSystemProcesses
            ? $"بستن پردازه‌های سیستمی ({_systemProcesses.Count} پردازه) ∧"
            : $"نمایش برنامه‌های سیستمی ({_systemProcesses.Count} پردازه) ∨";

        DrawKit.DrawGdiText(hdc, accText, new RECT(bounds.left, accY, bounds.right, bounds.bottom), 10, Theme.ColorTextSecondary, 600, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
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
