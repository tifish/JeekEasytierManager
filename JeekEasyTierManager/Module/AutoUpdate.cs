using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using JeekTools.Update;

namespace JeekEasyTierManager;

public enum UpdateCheckOutcome
{
    Available,
    UpToDate,
    Failed,
}

/// <summary>
/// App-specific wrapper over <see cref="AppUpdateClient"/> from JeekTools.Update:
/// fixed CNB + GitHub <c>latest</c> channel, Debug builds disabled, and EXE <c>--apply-update</c>
/// self-replacement.
/// </summary>
public static class AutoUpdate
{
    public const string GitHubRepo = "tifish/JeekEasytierManager";
    public const string CnbRepo = "tifish-dev/JeekEasytierManager";
    public const string ReleaseTag = "latest";
    public const string ManifestFileName = "latest.json";
    public const string PackageFileName = "JeekEasyTierManager-win-x64.zip";

    private static readonly string[] PreservedPrefixes =
    [
        "config/",
        "settings/",
        "easytier/",
        "logs/",
        "nssm/",
        "data/",
    ];

    private static readonly bool IsDebugBuild =
#if DEBUG
        true;
#else
        false;
#endif

    private static readonly string LocalAppRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        StorageManager.AppName
    );

    public static string UpdateRoot { get; } = Path.Combine(LocalAppRoot, "Update");

    public static string PreferredSourceCachePath { get; } =
        Path.Combine(LocalAppRoot, "update-source.json");

    public static int LocalCommitCount { get; } = UpdateVersion.ReadEntryAssemblyMajor();

    public static DateTimeOffset? BuildTime { get; } =
        UpdateVersion.ReadBuildTime(Assembly.GetEntryAssembly());

    public static string? BuildTimeText { get; } = UpdateVersion.FormatBuildTime(BuildTime);

    public static string DisplayVersion { get; } =
        UpdateVersion.FormatVersionDisplay(LocalCommitCount, BuildTime);

    public static string DownloadUrl { get; private set; } = "";
    public static int RemoteCommitCount { get; private set; }
    public static string FailureReason { get; private set; } = "";

    private static readonly AppUpdateClient DefaultClient = CreateClient(disableMirror: false);
    private static readonly AppUpdateClient DirectClient = CreateClient(disableMirror: true);

    private static UpdateCheckResult? _lastCheck;

    private static AppUpdateClient CreateClient(bool disableMirror)
    {
        var sources = UpdateSources.ForGitHubAndCnb(
            githubRepo: GitHubRepo,
            cnbRepo: CnbRepo,
            releaseTag: ReleaseTag,
            manifestFileName: ManifestFileName,
            packageFileName: PackageFileName
        );
        if (disableMirror)
        {
            sources = sources
                .Where(s =>
                    string.Equals(
                        s.Name,
                        UpdateSources.GitHubName,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                .ToArray();
        }

        return new AppUpdateClient(
            new UpdateOptions
            {
                Sources = sources,
                AppExeName = "JeekEasyTierManager.exe",
                StagingRoot = UpdateRoot,
                PreferredSourceCachePath = PreferredSourceCachePath,
                UserAgent = $"JeekEasyTierManager/{LocalCommitCount}",
                Disabled = IsDebugBuild,
            }
        );
    }

    private static AppUpdateClient ActiveClient =>
        Settings.DisableMirrorDownload ? DirectClient : DefaultClient;

    public static bool IsUpdatePayloadFile(string relativePath)
    {
        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        foreach (var prefix in PreservedPrefixes)
        {
            if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    public static void CleanUp() => DefaultClient.CleanUp(AppSettings.AppDirectory);

    public static int GetLocalCommitCount() => LocalCommitCount;

    public static async Task<UpdateCheckOutcome> CheckForUpdate(
        CancellationToken cancellationToken = default
    )
    {
        DownloadUrl = "";
        RemoteCommitCount = 0;
        FailureReason = "";
        _lastCheck = null;

        if (IsDebugBuild || LocalCommitCount <= 0)
        {
            FailureReason = "local version unavailable (development build)";
            return UpdateCheckOutcome.Failed;
        }

        try
        {
            var result = await ActiveClient
                .CheckAsync(allowDevCheck: false, cancellationToken)
                .ConfigureAwait(false);
            if (result is null)
            {
                RemoteCommitCount = LocalCommitCount;
                return UpdateCheckOutcome.UpToDate;
            }

            _lastCheck = result;
            RemoteCommitCount = result.Manifest.Version;
            DownloadUrl = result.ManifestSource.PackageUrl;
            return UpdateCheckOutcome.Available;
        }
        catch (Exception ex)
        {
            FailureReason = ex.Message;
            return UpdateCheckOutcome.Failed;
        }
    }

    public static async Task<string?> DownloadAndStage(
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default
    )
    {
        FailureReason = "";
        if (_lastCheck is not { } check)
        {
            FailureReason = "No update check result available.";
            return null;
        }

        try
        {
            var (stagedExe, chosenSource) = await ActiveClient
                .DownloadAndStageAsync(check, progress, cancellationToken)
                .ConfigureAwait(false);
            DownloadUrl = chosenSource.PackageUrl;
            return stagedExe;
        }
        catch (Exception ex)
        {
            FailureReason = ex.Message;
            return null;
        }
    }

    /// <summary>Launches the staged executable in self-update mode and exits the app.</summary>
    public static bool Install(string stagedExePath)
    {
        if (IsDebugBuild || string.IsNullOrEmpty(stagedExePath))
            return false;

        try
        {
            if (!SelfUpdateApplier.IsDirectoryWritable(AppSettings.AppDirectory))
            {
                FailureReason = $"Program directory is not writable: {AppSettings.AppDirectory}";
                return false;
            }

            ActiveClient.LaunchApplyUpdate(stagedExePath, AppSettings.AppDirectory);
            App.ExitApplication();
            return true;
        }
        catch (Exception ex)
        {
            FailureReason = ex.Message;
            return false;
        }
    }
}
