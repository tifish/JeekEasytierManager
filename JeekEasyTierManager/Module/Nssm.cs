using System.Diagnostics;
using JeekTools;

namespace JeekEasyTierManager;

public static class Nssm
{
    public static string NssmPath { get; set; } =
        Path.Join(AppPaths.ProgramDir, "Nssm", "nssm.exe");

    private static Process? CallNssm(string command)
    {
        return Process.Start(
            new ProcessStartInfo(NssmPath, command)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        );
    }

    public static string LastOutput { get; private set; } = "";
    public static string LastError { get; private set; } = "";

    private static async Task<bool> CallNssmAndWait(string command)
    {
        using var process = CallNssm(command);
        if (process is null)
            return false;

        // Drain stdout and stderr concurrently before WaitForExitAsync to avoid pipe buffer deadlocks.
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync()).ConfigureAwait(false);
        LastOutput = outputTask.Result;
        LastError = errorTask.Result;
        return process.ExitCode == 0;
    }

    public static Task<bool> InstallService(string serviceName, string fileName, string arguments) =>
        CallNssmAndWait($"""install "{serviceName}" "{fileName}" {arguments}""");

    public static Task<bool> UninstallService(string serviceName) =>
        CallNssmAndWait($"""remove "{serviceName}" confirm""");

    public static Task<bool> StartService(string serviceName) =>
        CallNssmAndWait($"""start "{serviceName}" """);

    public static Task<bool> StopService(string serviceName) =>
        CallNssmAndWait($"""stop "{serviceName}" """);

    public static Task<bool> RestartService(string serviceName) =>
        CallNssmAndWait($"""restart "{serviceName}" """);

    public static async Task<ServiceStatus> GetServiceStatus(string serviceName)
    {
        var statusString = (
            await Executor.RunWithOutput(NssmPath, $"""status "{serviceName}" """).ConfigureAwait(false)
        ).Trim();
        return statusString switch
        {
            "SERVICE_STOPPED" => ServiceStatus.Stopped,
            "SERVICE_START_PENDING" => ServiceStatus.StartPending,
            "SERVICE_STOP_PENDING" => ServiceStatus.StopPending,
            "SERVICE_RUNNING" => ServiceStatus.Running,
            "SERVICE_CONTINUE_PENDING" => ServiceStatus.ContinuePending,
            "SERVICE_PAUSE_PENDING" => ServiceStatus.PausePending,
            "SERVICE_PAUSED" => ServiceStatus.Paused,
            _ => ServiceStatus.None,
        };
    }
}

public enum ServiceStatus
{
    None = 0,
    Stopped = 1,
    StartPending = 2,
    StopPending = 3,
    Running = 4,
    ContinuePending = 5,
    PausePending = 6,
    Paused = 7,
}
