using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using JeekTools;
using Microsoft.Extensions.Logging;
using ZLogger;

namespace JeekEasyTierManager;

/// <summary>
/// Lightweight AOT-safe HTTP + source-generated JSON sync transport replacing MagicOnion/gRPC.
/// Keeps the same port (16666) and shared-secret <c>Authorization</c> header check.
/// </summary>
public static class RemoteCall
{
    private static readonly ILogger Log = LogManager.CreateLogger(nameof(RemoteCall));
    private static HttpListener? _listener;
    private static CancellationTokenSource? _cts;

    public static void StartServer(string url)
    {
        StopServer();

        var prefix = NormalizeListenerPrefix(url);
        var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        try
        {
            listener.Start();
        }
        catch (Exception ex)
        {
            Log.ZLogWarning($"Could not start sync HTTP listener on {prefix}: {ex.Message}");
            try { listener.Close(); } catch { /* ignore */ }
            return;
        }

        _listener = listener;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => AcceptLoopAsync(listener, token), token);
    }

    public static void StopServer()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        var listener = Interlocked.Exchange(ref _listener, null);
        try { cts?.Cancel(); } catch { /* ignore */ }
        try { listener?.Stop(); listener?.Close(); } catch { /* ignore */ }
        cts?.Dispose();
    }

    public static ISyncService? GetClient(string url)
    {
        try
        {
            return new HttpSyncClient(url);
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizeListenerPrefix(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var host = uri.Host is "0.0.0.0" or "*" or "+" ? "+" : uri.Host;
            return $"{uri.Scheme}://{host}:{uri.Port}/";
        }

        return url.EndsWith('/') ? url : url + "/";
    }

    private static async Task AcceptLoopAsync(HttpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException) { break; }
            catch (HttpListenerException) { break; }
            catch { continue; }

            _ = Task.Run(() => HandleRequestAsync(context), ct);
        }
    }

    private static async Task HandleRequestAsync(HttpListenerContext context)
    {
        var req = context.Request;
        var res = context.Response;
        try
        {
            var token = req.Headers["Authorization"] ?? "";
            if (string.IsNullOrEmpty(token) || token != Settings.SyncPassword)
            {
                res.StatusCode = (int)HttpStatusCode.Unauthorized;
                return;
            }

            var path = (req.Url?.AbsolutePath ?? "").TrimEnd('/').ToLowerInvariant();
            switch (path)
            {
                case "/sync/ping":
                    await WriteJsonAsync(res, "true").ConfigureAwait(false);
                    break;

                case "/sync/list":
                {
                    var list = MainViewModel.Instance.GetConfigFileInfoList();
                    var json = JsonSerializer.Serialize(list, EasyTierJsonContext.Default.ListConfigFileInfo);
                    await WriteJsonAsync(res, json).ConfigureAwait(false);
                    break;
                }

                case "/sync/get":
                {
                    var names = await JsonSerializer.DeserializeAsync(
                        req.InputStream,
                        EasyTierJsonContext.Default.ListString).ConfigureAwait(false) ?? [];
                    var files = await MainViewModel.Instance.GetConfigFileContent(names).ConfigureAwait(false);
                    var json = JsonSerializer.Serialize(files, EasyTierJsonContext.Default.ListConfigFileInfo);
                    await WriteJsonAsync(res, json).ConfigureAwait(false);
                    break;
                }

                case "/sync/send":
                {
                    var files = await JsonSerializer.DeserializeAsync(
                        req.InputStream,
                        EasyTierJsonContext.Default.ListConfigFileInfo).ConfigureAwait(false) ?? [];
                    Dispatcher.UIThread.Post(async () =>
                        await MainViewModel.Instance.WriteConfigFileContent(files));
                    res.StatusCode = (int)HttpStatusCode.OK;
                    break;
                }

                case "/sync/delete":
                {
                    var names = await JsonSerializer.DeserializeAsync(
                        req.InputStream,
                        EasyTierJsonContext.Default.ListString).ConfigureAwait(false) ?? [];
                    Dispatcher.UIThread.Post(async () =>
                        await MainViewModel.Instance.DeleteExtraConfigs(names));
                    res.StatusCode = (int)HttpStatusCode.OK;
                    break;
                }

                case "/sync/refresh":
                    Dispatcher.UIThread.Post(() => MainViewModel.Instance.RefreshConfigs());
                    res.StatusCode = (int)HttpStatusCode.OK;
                    break;

                default:
                    res.StatusCode = (int)HttpStatusCode.NotFound;
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.ZLogWarning($"Sync request error: {ex.Message}");
            try { res.StatusCode = (int)HttpStatusCode.InternalServerError; } catch { /* ignore */ }
        }
        finally
        {
            try { res.Close(); } catch { /* ignore */ }
        }
    }

    private static async Task WriteJsonAsync(HttpListenerResponse res, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        res.StatusCode = (int)HttpStatusCode.OK;
        res.ContentType = "application/json; charset=utf-8";
        res.ContentLength64 = bytes.Length;
        await res.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
    }

    private sealed class HttpSyncClient : ISyncService
    {
        private readonly string _baseUrl;
        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

        public HttpSyncClient(string url)
        {
            _baseUrl = url.TrimEnd('/');
        }

        private HttpRequestMessage CreateRequest(HttpMethod method, string path, HttpContent? content = null)
        {
            var req = new HttpRequestMessage(method, _baseUrl + path) { Content = content };
            req.Headers.TryAddWithoutValidation("Authorization", Settings.SyncPassword);
            return req;
        }

        public async Task<bool> PingAsync(CancellationToken ct = default)
        {
            using var req = CreateRequest(HttpMethod.Get, "/sync/ping");
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            return res.IsSuccessStatusCode;
        }

        public async Task<List<ConfigFileInfo>> GetConfigFileInfoListAsync(CancellationToken ct = default)
        {
            using var req = CreateRequest(HttpMethod.Get, "/sync/list");
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync(
                EasyTierJsonContext.Default.ListConfigFileInfo, ct).ConfigureAwait(false) ?? [];
        }

        public async Task<List<ConfigFileInfo>> GetConfigFileContentAsync(
            List<string> fileNames, CancellationToken ct = default)
        {
            using var content = JsonContent.Create(fileNames, EasyTierJsonContext.Default.ListString);
            using var req = CreateRequest(HttpMethod.Post, "/sync/get", content);
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync(
                EasyTierJsonContext.Default.ListConfigFileInfo, ct).ConfigureAwait(false) ?? [];
        }

        public async Task SendConfigFileContentAsync(
            List<ConfigFileInfo> fileContentList, CancellationToken ct = default)
        {
            using var content = JsonContent.Create(fileContentList, EasyTierJsonContext.Default.ListConfigFileInfo);
            using var req = CreateRequest(HttpMethod.Post, "/sync/send", content);
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
        }

        public async Task DeleteExtraConfigsAsync(List<string> fileNames, CancellationToken ct = default)
        {
            using var content = JsonContent.Create(fileNames, EasyTierJsonContext.Default.ListString);
            using var req = CreateRequest(HttpMethod.Post, "/sync/delete", content);
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
        }

        public async Task RefreshConfigsAsync(CancellationToken ct = default)
        {
            using var req = CreateRequest(HttpMethod.Post, "/sync/refresh");
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            res.EnsureSuccessStatusCode();
        }
    }
}
