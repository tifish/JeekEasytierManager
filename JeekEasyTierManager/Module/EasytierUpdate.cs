using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using JeekTools;

namespace JeekEasyTierManager;

public static partial class EasyTierUpdate
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly HttpClient DownloadHttp = new() { Timeout = TimeSpan.FromMinutes(10) };

    [GeneratedRegex(@"/EasyTier/EasyTier/releases/tag/v?([^""'\s<>/?#]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseTagRegex();

    public static string RemoteVersion { get; private set; } = "";
    public static string LocalVersion { get; private set; } = "";

    public static async Task<bool> HasUpdate()
    {
        try
        {
            LocalVersion = "";
            RemoteVersion = "";

            RemoteVersion = await GetLastestVersion();
            if (RemoteVersion == "")
                return false;

            if (!File.Exists(AppSettings.EasyTierCliPath))
                return true;

            var output = await Executor.RunWithOutput(AppSettings.EasyTierCliPath, "--version");
            // easytier-cli 2.3.2-42c98203
            LocalVersion = output.Split(' ')[1].Split('-')[0];

            return RemoteVersion != LocalVersion;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<string> GetLastestVersion()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, AppSettings.EasyTierLatestReleasePageUrl);
        request.Headers.UserAgent.ParseAdd($"JeekEasyTierManager/{AutoUpdate.LocalCommitCount}");

        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // GitHub redirects /releases/latest to /releases/tag/vX.Y.Z
        var finalUri = response.RequestMessage?.RequestUri?.AbsolutePath ?? "";
        var uriMatch = ReleaseTagRegex().Match(finalUri);
        if (uriMatch.Success)
            return uriMatch.Groups[1].Value;

        var html = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var htmlMatch = ReleaseTagRegex().Match(html);
        return htmlMatch.Success ? htmlMatch.Groups[1].Value : "";
    }

    public static Task<string> GetLastestDownloadUrl()
    {
        if (RemoteVersion == "")
            return Task.FromResult("");

        // https://github.com/EasyTier/EasyTier/releases/download/v2.3.2/easytier-windows-x86_64-v2.3.2.zip
        var downloadUrl =
            $"https://github.com/EasyTier/EasyTier/releases/download/v{RemoteVersion}/easytier-windows-x86_64-v{RemoteVersion}.zip";

        return Task.FromResult(downloadUrl);
    }

    public static string DownloadUrl { get; private set; } = "";

    public static async Task<bool> Update(Action<double>? progressCallback = null)
    {
        try
        {
            DownloadUrl = await GetLastestDownloadUrl();
            if (DownloadUrl == "")
                return false;

            var fileName = Path.GetFileName(new Uri(DownloadUrl).AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = $"easytier-v{RemoteVersion}.zip";
            var downloadPath = Path.Combine(Path.GetTempPath(), fileName);
            var tempDownloadPath = downloadPath + ".part";
            var lastReported = -1.0;
            var progress = progressCallback is null
                ? null
                : new Progress<float>(fraction =>
                {
                    var percent = Math.Clamp(fraction * 100.0, 0.0, 100.0);
                    if (percent >= 100.0 || percent - lastReported >= 1.0)
                    {
                        lastReported = percent;
                        progressCallback(percent);
                    }
                });

            await using (var fs = new FileStream(tempDownloadPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await DownloadHttp.DownloadAsync(DownloadUrl, fs, progress).ConfigureAwait(false);
            }
            File.Move(tempDownloadPath, downloadPath, overwrite: true);

            if (Directory.Exists(AppSettings.EasyTierDirectory))
                Directory.Delete(AppSettings.EasyTierDirectory, true);

            ZipFile.ExtractToDirectory(downloadPath, AppSettings.AppDirectory);

            // Rename easytier-windows-x86_64\ to EasyTier\
            var easytierDirectory = Path.Join(AppSettings.AppDirectory, "easytier-windows-x86_64");
            if (Directory.Exists(easytierDirectory))
                Directory.Move(easytierDirectory, AppSettings.EasyTierDirectory);

            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return false;
        }
    }

    public static string LastError { get; private set; } = "";
}
