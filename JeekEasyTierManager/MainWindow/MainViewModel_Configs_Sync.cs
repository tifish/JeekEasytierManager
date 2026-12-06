using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jeek.Avalonia.Localization;
using JeekTools;

namespace JeekEasyTierManager;

public partial class MainViewModel : ObservableObject, IDisposable
{
    class LatestFileInfo
    {
        public string FileName = "";
        public DateTime FileTimeUtc = DateTime.MinValue;
        public bool IsLatest = false;
        public int RpcClientIndex = -1;
    }

    [RelayCommand]
    public async Task SyncConfigs()
    {
        UpdateAllServicesStatus();

        // Get all rpc clients
        var (rpcClients, rpcClientIps) = await GetAllRpcClients();
        if (rpcClients.Count == 0)
        {
            AddMessage(Localizer.Get("Configs_NoRpcClientsFound"));
            return;
        }

        // Get local file info list
        var localFileInfoList = GetConfigFileInfoList();
        var localFileNameIndexDict = new Dictionary<string, int>();
        for (var i = 0; i < localFileInfoList.Count; i++)
        {
            localFileNameIndexDict.Add(localFileInfoList[i].FileName, i);
        }

        var localNeedRefresh = false;

        // Get all file info list from all rpc clients
        for (var i = 0; i < rpcClients.Count; i++)
        {
            var rpcClient = rpcClients[i];
            var rpcClientIp = rpcClientIps[i];

            AddMessage(string.Format(Localizer.Get("Configs_SyncingConfigsWith"), rpcClientIp));

            var remoteFileInfoList = await rpcClient.GetConfigFileInfoListAsync();
            var remoteFileNameIndexDict = new Dictionary<string, int>();
            for (var j = 0; j < remoteFileInfoList.Count; j++)
            {
                remoteFileNameIndexDict.Add(remoteFileInfoList[j].FileName, j);
            }

            // Find local only files
            var localOnlyFileInfos = localFileInfoList
                .Where(fileInfo => !remoteFileNameIndexDict.ContainsKey(fileInfo.FileName))
                .ToList();

            // Find remote only files
            var remoteOnlyFileInfos = remoteFileInfoList
                .Where(fileInfo => !localFileNameIndexDict.ContainsKey(fileInfo.FileName))
                .ToList();

            // Find local newer files (files that exist on both local and remote, but local version is newer)
            var localNewerFileInfos = new List<ConfigFileInfo>();
            foreach (var localFileInfo in localFileInfoList)
            {
                if (
                    remoteFileNameIndexDict.TryGetValue(localFileInfo.FileName, out var remoteIndex)
                )
                {
                    var remoteFileInfo = remoteFileInfoList[remoteIndex];
                    if (localFileInfo.FileTimeUtc > remoteFileInfo.FileTimeUtc)
                        localNewerFileInfos.Add(localFileInfo);
                }
            }

            // Find remote newer files (files that exist on both local and remote, but remote version is newer)
            var remoteNewerFileInfos = new List<ConfigFileInfo>();
            foreach (var remoteFileInfo in remoteFileInfoList)
            {
                if (localFileNameIndexDict.TryGetValue(remoteFileInfo.FileName, out var localIndex))
                {
                    var localFileInfo = localFileInfoList[localIndex];
                    if (remoteFileInfo.FileTimeUtc > localFileInfo.FileTimeUtc)
                        remoteNewerFileInfos.Add(remoteFileInfo);
                }
            }

            var remoteNeedRefresh = false;

            // Send local only files and local newer files to remote
            if (localOnlyFileInfos.Count > 0 || localNewerFileInfos.Count > 0)
            {
                var fileNames = localOnlyFileInfos
                    .Concat(localNewerFileInfos)
                    .Select(f => f.FileName)
                    .ToList();
                var fileContentList = await GetConfigFileContent(fileNames);
                await rpcClient.SendConfigFileContentAsync(fileContentList);
                remoteNeedRefresh = localOnlyFileInfos.Count > 0;

                AddMessage(
                    string.Format(Localizer.Get("Configs_SentFilesTo"), fileNames.Count, rpcClientIp)
                );
            }

            if (DeleteExtraConfigsOnOtherNodesWhenNextSync)
            {
                // Get remote newer files from remote
                if (remoteNewerFileInfos.Count > 0)
                {
                    var fileNames = remoteNewerFileInfos
                        .Select(fileInfo => fileInfo.FileName)
                        .ToList();
                    var remoteFileContentList = await rpcClient.GetConfigFileContentAsync(fileNames);
                    await WriteConfigFileContent(remoteFileContentList);

                    AddMessage(
                        string.Format(
                            Localizer.Get("Configs_ReceivedFilesFrom"),
                            fileNames.Count,
                            rpcClientIp
                        )
                    );
                }

                // Delete remote only files on other nodes
                if (remoteOnlyFileInfos.Count > 0)
                {
                    var fileNames = remoteOnlyFileInfos
                        .Select(fileInfo => fileInfo.FileName)
                        .ToList();
                    await rpcClient.DeleteExtraConfigsAsync(fileNames);
                    remoteNeedRefresh = true;

                    AddMessage(
                        string.Format(
                            Localizer.Get("Configs_DeletedFilesIn"),
                            fileNames.Count,
                            rpcClientIp
                        )
                    );
                }
            }
            else
            {
                // Get remote only files and remote newer files from remote
                if (remoteOnlyFileInfos.Count > 0 || remoteNewerFileInfos.Count > 0)
                {
                    var fileNames = remoteOnlyFileInfos
                        .Concat(remoteNewerFileInfos)
                        .Select(fileInfo => fileInfo.FileName)
                        .ToList();
                    var remoteFileContentList = await rpcClient.GetConfigFileContentAsync(fileNames);
                    await WriteConfigFileContent(remoteFileContentList);
                    localNeedRefresh = remoteOnlyFileInfos.Count > 0;

                    AddMessage(
                        string.Format(
                            Localizer.Get("Configs_ReceivedFilesFrom"),
                            fileNames.Count,
                            rpcClientIp
                        )
                    );
                }
            }

            // Refresh configs on remote
            if (remoteNeedRefresh)
                await rpcClient.RefreshConfigsAsync();

            AddMessage(string.Format(Localizer.Get("Configs_SyncedConfigsWith"), rpcClientIp));
        }

        DeleteExtraConfigsOnOtherNodesWhenNextSync = false;

        // Refresh configs
        if (localNeedRefresh)
            RefreshConfigs();
    }

    private async Task<(List<ISyncService>, List<string>)> GetAllRpcClients()
    {
        var rpcPeerIps = new List<string>();

        foreach (var config in Configs)
        {
            if (config.Status != ServiceStatus.Running)
                continue;

            var peers = await GetPeers(config);
            if (peers.Count == 0)
                continue;

            foreach (var peer in peers)
            {
                if (peer.Cost == "Local")
                    continue;

                rpcPeerIps.Add(peer.Ipv4);
            }
        }

        var rpcClients = new List<ISyncService>();
        var rpcClientIps = new List<string>();
        var untestedRpcClients = new List<(ISyncService?, string)>();

        foreach (var rpcPeerIp in rpcPeerIps)
        {
            var rpcClient = RemoteCall.GetClient($"http://{rpcPeerIp}:16666");
            if (rpcClient != null)
            {
                untestedRpcClients.Add((rpcClient, rpcPeerIp));
            }
        }

        // Parallel test all rpc clients
        var tasks = untestedRpcClients.Select(
            async (rpcClientAndIp) =>
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    var result = await rpcClientAndIp.Item1!.PingAsync(cts.Token);
                    if (result)
                    {
                        return rpcClientAndIp;
                    }
                }
                catch { }

                return (null, "");
            }
        );

        var results = await Task.WhenAll(tasks);

        foreach (var result in results)
        {
            if (result.Item1 != null)
            {
                rpcClients.Add(result.Item1);
                rpcClientIps.Add(result.Item2);
            }
        }

        return (rpcClients, rpcClientIps);
    }

    private async Task<List<PeerInfo>> GetPeers(ConfigInfo config)
    {
        var rpcSocket = GetRpcSocket(config.Name);
        var peersJson = await Executor.RunWithOutput(
            AppSettings.EasyTierCliPath,
            $"-p {rpcSocket} -o json peer",
            Encoding.UTF8
        );
        var peers = string.IsNullOrWhiteSpace(peersJson)
            ? []
            : JsonSerializer.Deserialize(peersJson, EasyTierJsonContext.Default.ListPeerInfo);
        return peers ?? [];
    }

    public List<ConfigFileInfo> GetConfigFileInfoList()
    {
        // Can run on any thread
        var result = new List<ConfigFileInfo>();

        foreach (var configFile in Directory.GetFiles(AppSettings.ConfigDirectory))
        {
            var fileInfo = new ConfigFileInfo
            {
                FileName = Path.GetFileName(configFile),
                FileTimeUtc = File.GetLastWriteTimeUtc(configFile),
            };
            result.Add(fileInfo);
        }

        return result;
    }

    public async Task<List<ConfigFileInfo>> GetConfigFileContent(List<string> fileNames)
    {
        // Can run on any thread
        var result = new List<ConfigFileInfo>();

        foreach (var fileName in fileNames)
        {
            var filePath = Path.Join(AppSettings.ConfigDirectory, fileName);
            result.Add(
                new ConfigFileInfo
                {
                    FileName = fileName,
                    FileTimeUtc = File.GetLastWriteTimeUtc(filePath),
                    Content = await File.ReadAllTextAsync(filePath),
                }
            );
        }

        return result;
    }

    public async Task WriteConfigFileContent(List<ConfigFileInfo> fileContentList)
    {
        foreach (var fileContent in fileContentList)
        {
            var filePath = Path.Join(AppSettings.ConfigDirectory, fileContent.FileName);
            StorageManager.TouchSelfWrite();
            await File.WriteAllTextAsync(filePath, fileContent.Content);
            File.SetLastWriteTimeUtc(filePath, fileContent.FileTimeUtc);
        }
    }

    public async Task DeleteExtraConfigs(List<string> fileNames)
    {
        foreach (var fileName in fileNames)
        {
            var filePath = Path.Join(AppSettings.ConfigDirectory, fileName);
            if (File.Exists(filePath))
                File.Delete(filePath);

            var configName = Path.GetFileNameWithoutExtension(fileName);
            var configIndex = Configs.ToList().FindIndex(config => config.Name == configName);
            if (configIndex != -1)
            {
                var config = Configs[configIndex];

                await UninstallService(config);

                Configs.RemoveAt(configIndex);
            }
        }
    }
}
