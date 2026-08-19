using System.Globalization;
using SysPulse.App.Broker;
using SysPulse.App.Features;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.App.Settings;
using SysPulse.App.Ui;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;

namespace SysPulse.App;

public static class Program
{
    public static int Main(string[] args)
    {
        // 1. Check for command-line broker mode
        if (args.Length > 0 && args[0].Equals("--broker", StringComparison.OrdinalIgnoreCase))
        {
            Log.Initialize();
            BrokerServer.RunAsync().GetAwaiter().GetResult();
            return 0;
        }

        // 2. Check for command-line diagnostic mode
        if (args.Length > 0 && (args[0].Equals("--diag", StringComparison.OrdinalIgnoreCase) ||
                                args[0].Equals("--diag csv", StringComparison.OrdinalIgnoreCase) ||
                                (args.Length > 1 && args[0].Equals("--diag", StringComparison.OrdinalIgnoreCase) && args[1].Equals("csv", StringComparison.OrdinalIgnoreCase))))
        {
            return RunDiagnosticCsvMode();
        }

        // 3. Initialize Logging and Global Exception Handlers
        Log.Initialize();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error($"Unhandled Domain Exception: {e.ExceptionObject}");
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error($"Unobserved Task Exception: {e.Exception}");
            e.SetObserved();
        };

        // 4. Single Instance Enforcement
        using var singleInstance = new SingleInstance();
        if (!singleInstance.IsFirstInstance)
        {
            singleInstance.NotifyExistingInstance();
            return 0;
        }

        // 5. Focus Mode Startup Crash Recovery
        FocusMode.PerformStartupRecovery();

        // 6. Load Settings & Localization
        SettingsStore.Initialize();
        Strings.Initialize(typeof(Program).Assembly);
        Strings.CurrentLanguage = SettingsStore.Current.Language;

        // 7. Setup UI Components
        TrayIcons? trayIcons = null;
        Flyout? flyout = null;
        FloatingWidget? widget = null;
        DockedBar? dockedBar = null;
        DashboardWindow? dashboard = null;
        MetricsSampler? sampler = null;

        using var messageWindow = new MessageWindow((msg, wParam, lParam) =>
        {
            SystemEvents.HandleMessage(msg, wParam, lParam);

            if (msg == SingleInstance.ShowInstanceMessage && SingleInstance.ShowInstanceMessage != 0)
            {
                dashboard?.Show();
            }
            else if (msg == Win32.WM_APP_METRICS)
            {
                if (sampler != null)
                {
                    var snapshot = sampler.CurrentSnapshot;
                    trayIcons?.UpdateMetrics(snapshot);
                    if (widget != null && widget.IsVisible)
                    {
                        widget.Render(snapshot);
                    }
                    if (dockedBar != null && dockedBar.IsVisible)
                    {
                        dockedBar.Render(snapshot);
                    }
                    if (flyout != null && flyout.IsVisible)
                    {
                        flyout.Render(snapshot);
                    }
                    if (dashboard != null && dashboard.IsVisible)
                    {
                        dashboard.UpdateMetrics(snapshot);
                    }
                }
            }
            else if (msg == Win32.WM_APP_TRAY)
            {
                trayIcons?.HandleTrayMessage(wParam, lParam);
            }
        });

        flyout = new Flyout();
        dashboard = new DashboardWindow();

        bool isStartupLaunch = args.Length > 0 && args.Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));
        if (!isStartupLaunch)
        {
            dashboard.Show();
        }
        else
        {
            dashboard.Hide();
        }

        widget = new FloatingWidget(onRightClick: () =>
        {
            ShowMainContextMenu(messageWindow.Hwnd, dashboard, widget, dockedBar, flyout);
        });

        dockedBar = new DockedBar(onRightClick: () =>
        {
            ShowMainContextMenu(messageWindow.Hwnd, dashboard, widget, dockedBar, flyout);
        });

        if (SettingsStore.Current.ShowWidget)
        {
            widget.SetVisible(true);
        }

        if (SettingsStore.Current.ShowDockedBar)
        {
            dockedBar.SetVisible(true);
        }

        trayIcons = new TrayIcons(
            messageWindow.Hwnd,
            onLeftClick: () =>
            {
                flyout.Toggle();
                if (flyout.IsVisible && sampler != null)
                {
                    flyout.Render(sampler.CurrentSnapshot);
                }
            },
            onRightClick: () =>
            {
                ShowMainContextMenu(messageWindow.Hwnd, dashboard, widget, dockedBar, flyout);
            },
            onDoubleClick: () =>
            {
                dashboard.Show();
            }
        );

        SystemEvents.OnResume += () =>
        {
            sampler?.ResetBaselines();
        };

        SystemEvents.OnSessionLocked += () =>
        {
            if (sampler != null) sampler.IsPaused = true;
        };

        SystemEvents.OnSessionUnlocked += () =>
        {
            if (sampler != null) sampler.IsPaused = false;
        };

        sampler = new MetricsSampler(messageWindow.Hwnd);
        sampler.Start();

        Log.Info("SysPulse runtime initialized successfully (Phase P4 Final).");

        // 8. Win32 Message Loop
        try
        {
            while (Win32.GetMessageW(out var msg, 0, 0, 0) > 0)
            {
                Win32.TranslateMessage(in msg);
                Win32.DispatchMessageW(in msg);
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Fatal Message Loop Exception: {ex}");
        }
        finally
        {
            FocusMode.Disable();
            sampler?.Dispose();
            trayIcons?.Dispose();
            widget?.Dispose();
            dockedBar?.Dispose();
            flyout?.Dispose();
            dashboard?.Dispose();
        }

        return 0;
    }

    private static void ShowMainContextMenu(nint hwnd, DashboardWindow? dashboard, FloatingWidget? widget, DockedBar? dockedBar, Flyout? flyout)
    {
        ContextMenu.Show(
            hwnd,
            onOpenDashboard: () =>
            {
                dashboard?.Show();
            },
            onToggleWidget: () =>
            {
                widget?.Toggle();
            },
            onToggleDockedBar: () =>
            {
                dockedBar?.Toggle();
            },
            onOpenSettings: () =>
            {
                dashboard?.Show();
            },
            onExit: () =>
            {
                Win32.PostMessageW(hwnd, Win32.WM_DESTROY, 0, 0);
            }
        );
    }

    private static int RunDiagnosticCsvMode()
    {
        try
        {
            Win32.AttachConsole(0xFFFFFFFF); // ATTACH_PARENT_PROCESS
            var stdOut = Console.OpenStandardOutput();
            using var writer = new StreamWriter(stdOut, System.Text.Encoding.UTF8, bufferSize: 1024, leaveOpen: true) { AutoFlush = true };
            Console.SetOut(writer);

            writer.WriteLine("TimestampUtc,CpuPercent,RamPercent,RamUsedMB,RamTotalMB,DiskReadMBps,DiskWriteMBps,NetRecvKBps,NetSentKBps");

            var cpuReader = new CpuReader();
            var memReader = new MemoryReader();
            using var diskReader = new DiskReader();
            var netReader = new NetworkReader();

            // Baseline initialization
            cpuReader.ReadTotalCpu(1000);
            diskReader.ReadDiskMetrics();
            netReader.ReadNetworkMetrics();

            Thread.Sleep(1000);

            for (int i = 0; i < 5; i++)
            {
                double cpu = cpuReader.ReadTotalCpu(1000);
                var mem = memReader.ReadMemory();
                var disk = diskReader.ReadDiskMetrics();
                var net = netReader.ReadNetworkMetrics();

                string timestamp = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                double ramUsedMb = mem.UsedBytes / (1024.0 * 1024.0);
                double ramTotalMb = mem.TotalBytes / (1024.0 * 1024.0);
                double diskReadMb = disk.ReadBytesPerSec / (1024.0 * 1024.0);
                double diskWriteMb = disk.WriteBytesPerSec / (1024.0 * 1024.0);
                double netRecvKb = net.RecvBytesPerSec / 1024.0;
                double netSentKb = net.SentBytesPerSec / 1024.0;

                string line = string.Create(CultureInfo.InvariantCulture,
                    $"{timestamp},{cpu:F1},{mem.RamPercent:F1},{ramUsedMb:F1},{ramTotalMb:F1},{diskReadMb:F2},{diskWriteMb:F2},{netRecvKb:F1},{netSentKb:F1}");

                writer.WriteLine(line);

                Thread.Sleep(1000);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Diag Error] {ex}");
            return 1;
        }

        return 0;
    }
}
