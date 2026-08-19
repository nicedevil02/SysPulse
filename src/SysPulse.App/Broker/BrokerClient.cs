using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SysPulse.App.Native;
using SysPulse.App.Runtime;

namespace SysPulse.App.Broker;

/// <summary>
/// IPC client for issuing elevated commands to the background Broker service.
/// Spawns the broker on-demand via ShellExecuteExW(runas) if required.
/// </summary>
public sealed class BrokerClient : IDisposable
{
    private NamedPipeClientStream? _pipeClient;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public async Task<bool> ConnectOrSpawnAsync()
    {
        string pipeName = BrokerServer.GetPipeName();

        for (int retry = 0; retry < 2; retry++)
        {
            try
            {
                _pipeClient = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                await _pipeClient.ConnectAsync(1000);

                _reader = new StreamReader(_pipeClient, Encoding.UTF8);
                _writer = new StreamWriter(_pipeClient, Encoding.UTF8) { AutoFlush = true };

                var pingResp = await SendRequestAsync(new BrokerRequest { Command = "Ping" });
                if (pingResp?.Success == true)
                {
                    return true;
                }
            }
            catch
            {
                if (retry == 0)
                {
                    // Spawn elevated broker
                    SpawnElevatedBroker();
                    await Task.Delay(1000);
                }
            }
        }

        return false;
    }

    public async Task<BrokerResponse?> SendRequestAsync(BrokerRequest request)
    {
        if (_writer == null || _reader == null)
        {
            bool ok = await ConnectOrSpawnAsync();
            if (!ok || _writer == null || _reader == null) return null;
        }

        try
        {
            string json = JsonSerializer.Serialize(request, BrokerJsonContext.Default.BrokerRequest);
            await _writer.WriteLineAsync(json);

            string? responseLine = await _reader.ReadLineAsync();
            if (responseLine == null) return null;

            return JsonSerializer.Deserialize(responseLine, BrokerJsonContext.Default.BrokerResponse);
        }
        catch (Exception ex)
        {
            Log.Warn($"Broker IPC communication failed: {ex.Message}");
            return null;
        }
    }

    private unsafe void SpawnElevatedBroker()
    {
        try
        {
            string exePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
            string parameters = "--broker";

            fixed (char* pVerb = "runas")
            fixed (char* pFile = exePath)
            fixed (char* pParams = parameters)
            {
                var sei = new Win32Shell.SHELLEXECUTEINFOW
                {
                    cbSize = (uint)sizeof(Win32Shell.SHELLEXECUTEINFOW),
                    fMask = 0,
                    hwnd = 0,
                    lpVerb = pVerb,
                    lpFile = pFile,
                    lpParameters = pParams,
                    lpDirectory = null,
                    nShow = 0 /* SW_HIDE */,
                    hInstApp = 0,
                    lpIDList = 0,
                    lpClass = null,
                    hkeyClass = 0,
                    dwHotKey = 0,
                    hIconOrMonitor = 0,
                    hProcess = 0
                };

                Win32Shell.ShellExecuteExW(ref sei);
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Failed to spawn elevated broker: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _reader?.Dispose();
        _writer?.Dispose();
        _pipeClient?.Dispose();
    }
}
