using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Focus;

namespace SysPulse.App.Broker;

/// <summary>
/// Elevated helper broker service with hardened IPC, caller validation, and strict command verification.
/// </summary>
public static class BrokerServer
{
    public static string GetPipeName()
    {
        int sessionId = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        string userSid = WindowsIdentity.GetCurrent().User?.Value ?? "UNKNOWN";
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userSid))).ToLowerInvariant();
        return $"SysPulse.{sessionId}.{hash}";
    }

    public static async Task RunAsync()
    {
        Log.Info("SysPulse Broker Server starting...");
        string pipeName = GetPipeName();

        var pipeSecurity = new PipeSecurity();
        var currentIdentity = WindowsIdentity.GetCurrent();
        if (currentIdentity.User != null)
        {
            pipeSecurity.AddAccessRule(new PipeAccessRule(currentIdentity.User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
        }
        pipeSecurity.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));

        while (true)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                using var pipeServer = NamedPipeServerStreamAcl.Create(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    4096,
                    4096,
                    pipeSecurity);

                Log.Info("Broker waiting for client connection...");
                await pipeServer.WaitForConnectionAsync(cts.Token);

                // Caller verification
                if (!ValidateClient(pipeServer.SafePipeHandle.DangerousGetHandle()))
                {
                    Log.Warn("Unauthorized pipe client rejected.");
                    pipeServer.Disconnect();
                    continue;
                }

                using var reader = new StreamReader(pipeServer, Encoding.UTF8, leaveOpen: true);
                using var writer = new StreamWriter(pipeServer, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

                string? requestLine;
                while ((requestLine = await reader.ReadLineAsync(cts.Token)) != null)
                {
                    if (string.IsNullOrWhiteSpace(requestLine)) continue;

                    var request = JsonSerializer.Deserialize(requestLine, BrokerJsonContext.Default.BrokerRequest);
                    var response = HandleRequest(request);
                    string responseJson = JsonSerializer.Serialize(response, BrokerJsonContext.Default.BrokerResponse);
                    await writer.WriteLineAsync(responseJson);

                    if (request?.Command == "Shutdown")
                    {
                        Log.Info("Broker shutting down per command.");
                        return;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Log.Info("Broker idle timeout expired (60s). Exiting.");
                break;
            }
            catch (Exception ex)
            {
                Log.Error($"Broker server exception: {ex.Message}");
                break;
            }
        }
    }

    private static bool ValidateClient(nint hPipe)
    {
        if (!Win32.GetNamedPipeClientProcessId(hPipe, out uint clientPid))
        {
            return false;
        }

        try
        {
            var clientProc = System.Diagnostics.Process.GetProcessById((int)clientPid);
            string? clientPath = clientProc.MainModule?.FileName;
            string ownPath = Environment.ProcessPath ?? string.Empty;

            return string.Equals(clientPath, ownPath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static BrokerResponse HandleRequest(BrokerRequest? request)
    {
        if (request == null)
        {
            return new BrokerResponse { Success = false, Message = "Null request" };
        }

        switch (request.Command)
        {
            case "Ping":
                return new BrokerResponse { Success = true, Message = "Pong" };

            case "SetEcoQos":
                return SetEcoQos(request.ProcessId, request.ProcessCreateTimeUtcTicks);

            case "SetPriority":
                return SetPriority(request.ProcessId, request.ProcessCreateTimeUtcTicks, request.PriorityClass);

            case "SetPowerScheme":
                return SetPowerScheme(request.PowerSchemeGuid);

            case "Shutdown":
                return new BrokerResponse { Success = true };

            default:
                return new BrokerResponse { Success = false, Message = $"Unknown command '{request.Command}'" };
        }
    }

    private static BrokerResponse SetEcoQos(uint pid, long createTimeTicks)
    {
        // Re-verify PID against blocklist
        if (FocusPolicy.IsBlocked(pid, null))
        {
            return new BrokerResponse { Success = false, Message = "Process is protected." };
        }

        nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_INFORMATION | Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == 0)
        {
            return new BrokerResponse { Success = false, Message = "OpenProcess failed" };
        }

        try
        {
            // Verify creation timestamp
            if (createTimeTicks > 0 && Win32.GetProcessTimes(hProc, out ulong cTime, out _, out _, out _))
            {
                if ((long)cTime != createTimeTicks)
                {
                    return new BrokerResponse { Success = false, Message = "PID reuse detected." };
                }
            }

            var throttling = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_EXECUTION_SPEED
            };

            bool ok = Win32.SetProcessInformation(
                hProc,
                Win32.ProcessPowerThrottling,
                in throttling,
                (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());

            return new BrokerResponse { Success = ok };
        }
        finally
        {
            Win32.CloseHandle(hProc);
        }
    }

    private static BrokerResponse SetPriority(uint pid, long createTimeTicks, uint priorityClass)
    {
        // Re-verify PID against blocklist
        if (FocusPolicy.IsBlocked(pid, null))
        {
            return new BrokerResponse { Success = false, Message = "Process is protected." };
        }

        // Only allow IDLE or ABOVE_NORMAL (HIGH/REALTIME are forbidden)
        if (priorityClass != Win32.IDLE_PRIORITY_CLASS && priorityClass != Win32.ABOVE_NORMAL_PRIORITY_CLASS && priorityClass != Win32.NORMAL_PRIORITY_CLASS)
        {
            return new BrokerResponse { Success = false, Message = "Priority class not allowed." };
        }

        nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_INFORMATION | Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == 0)
        {
            return new BrokerResponse { Success = false, Message = "OpenProcess failed" };
        }

        try
        {
            if (createTimeTicks > 0 && Win32.GetProcessTimes(hProc, out ulong cTime, out _, out _, out _))
            {
                if ((long)cTime != createTimeTicks)
                {
                    return new BrokerResponse { Success = false, Message = "PID reuse detected." };
                }
            }

            bool ok = Win32.SetPriorityClass(hProc, priorityClass);
            return new BrokerResponse { Success = ok };
        }
        finally
        {
            Win32.CloseHandle(hProc);
        }
    }

    private static BrokerResponse SetPowerScheme(string? guidStr)
    {
        if (string.IsNullOrEmpty(guidStr) || !Guid.TryParse(guidStr, out var schemeGuid))
        {
            return new BrokerResponse { Success = false, Message = "Invalid GUID" };
        }

        uint res = Win32Perf.PowerSetActiveScheme(0, in schemeGuid);
        return new BrokerResponse { Success = (res == 0) };
    }
}
