using System.Runtime.InteropServices;
using SysPulse.App.Native;

namespace SysPulse.App.Runtime;

/// <summary>
/// Hidden message-only window for routing OS events, metric ticks, and tray callbacks.
/// </summary>
public sealed class MessageWindow : IDisposable
{
    private const string WindowClassName = "SysPulse_MessageWindow_Class";
    private readonly nint _hwnd;
    private readonly Win32.WndProc _wndProcDelegate;
    private readonly Action<uint, nuint, nint> _messageHandler;

    public nint Hwnd => _hwnd;

    public unsafe MessageWindow(Action<uint, nuint, nint> messageHandler)
    {
        _messageHandler = messageHandler;
        _wndProcDelegate = CustomWndProc;

        fixed (char* pClassName = WindowClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                style = 0,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                cbClsExtra = 0,
                cbWndExtra = 0,
                hInstance = 0,
                hIcon = 0,
                hCursor = 0,
                hbrBackground = 0,
                lpszMenuName = null,
                lpszClassName = pClassName,
                hIconSm = 0
            };

            Win32.RegisterClassExW(in wc);
        }

        _hwnd = Win32.CreateWindowExW(
            0,
            WindowClassName,
            "SysPulseMessageWindow",
            Win32.WS_POPUP,
            0, 0, 0, 0,
            0,
            0,
            0,
            0);
    }

    private nint CustomWndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        _messageHandler(msg, wParam, lParam);

        if (msg == Win32.WM_DESTROY)
        {
            Win32.PostQuitMessage(0);
            return 0;
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hwnd != 0)
        {
            Win32.DestroyWindow(_hwnd);
        }
        Win32.UnregisterClassW(WindowClassName, 0);
    }
}
