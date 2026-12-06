using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace JeekEasyTierManager;

/// <summary>
/// Named-pipe naming convention shared by the app and the <c>JeekEasyTierManagerMcp</c> stdio
/// adapter. Compiled into both (the adapter links this file), so the two sides can never drift.
///
/// Release builds use the bare pipe name; Debug builds append an instance id derived from the
/// executable directory so parallel worktree instances never answer for each other.
/// </summary>
public static class McpPipeNames
{
    public const string PipeBase = "JeekEasyTierManager.Mcp";

    /// <summary>
    /// Stable 12-hex identity of an installation, hashed from its executable directory.
    /// The adapter lives in the same folder as the app, so it derives the same value
    /// without being told which instance to talk to.
    /// </summary>
    public static string InstanceId(string executableDirectory) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(executableDirectory)))
        )[..12].ToLowerInvariant();

    public static string ForCurrentBuild(string executableDirectory) =>
#if DEBUG
        Resolve(InstanceId(executableDirectory));
#else
        PipeBase;
#endif

    public static string Resolve(string? instanceId) => Compose(PipeBase, instanceId);

    private static string Compose(string baseName, string? instanceId) =>
        string.IsNullOrWhiteSpace(instanceId) ? baseName : $"{baseName}.{instanceId.Trim()}";

    private static string Normalize(string path) =>
        Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .ToUpperInvariant();
}
