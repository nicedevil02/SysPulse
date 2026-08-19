using SysPulse.App.Native;

namespace SysPulse.App.Runtime;

/// <summary>
/// Ensures only one instance of SysPulse runs per user session using a named Win32 Mutex.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private nint _hMutex;
    private readonly bool _isFirstInstance;
    public static readonly uint ShowInstanceMessage = Win32.RegisterWindowMessageW("SysPulse_ShowInstance_Message");

    public bool IsFirstInstance => _isFirstInstance;

    public SingleInstance()
    {
        string mutexName = $"Local\\SysPulse_SingleInstance_{Environment.UserName}";
        _hMutex = Win32.CreateMutexW(0, true, mutexName);
        int error = System.Runtime.InteropServices.Marshal.GetLastPInvokeError();

        // ERROR_ALREADY_EXISTS = 183
        if (error == 183 || _hMutex == 0)
        {
            _isFirstInstance = false;
        }
        else
        {
            _isFirstInstance = true;
        }
    }

    public void NotifyExistingInstance()
    {
        // Broadcast custom message to bring running instance to front
        if (ShowInstanceMessage != 0)
        {
            // HWND_BROADCAST = 0xFFFF
            Win32.PostMessageW(new nint(0xFFFF), ShowInstanceMessage, 0, 0);
        }
    }

    public void Dispose()
    {
        if (_hMutex != 0)
        {
            Win32.ReleaseMutex(_hMutex);
            Win32.CloseHandle(_hMutex);
            _hMutex = 0;
        }
    }
}
