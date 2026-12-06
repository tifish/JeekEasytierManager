using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace JeekEasyTierManager;

public interface ISyncService
{
    Task<bool> PingAsync(CancellationToken ct = default);
    Task<List<ConfigFileInfo>> GetConfigFileInfoListAsync(CancellationToken ct = default);
    Task<List<ConfigFileInfo>> GetConfigFileContentAsync(List<string> fileNames, CancellationToken ct = default);
    Task SendConfigFileContentAsync(List<ConfigFileInfo> fileContentList, CancellationToken ct = default);
    Task DeleteExtraConfigsAsync(List<string> fileNames, CancellationToken ct = default);
    Task RefreshConfigsAsync(CancellationToken ct = default);
}

public class ConfigFileInfo
{
    public string FileName { get; set; } = "";

    public DateTime FileTimeUtc { get; set; }

    public string Content { get; set; } = "";
}
