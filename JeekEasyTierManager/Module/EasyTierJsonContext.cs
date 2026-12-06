using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace JeekEasyTierManager;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(LocalSettings))]
[JsonSerializable(typeof(List<PeerInfo>))]
[JsonSerializable(typeof(List<RouteInfo>))]
[JsonSerializable(typeof(List<ConfigFileInfo>))]
[JsonSerializable(typeof(List<string>))]
internal partial class EasyTierJsonContext : JsonSerializerContext;
