using System.Linq;
using System.Text.Json.Nodes;

namespace JeekEasyTierManager;

/// <summary>
/// Tool schemas of the unified JeekEasyTierManager MCP surface. Every tool registered on the host
/// must appear here — a tool missing from this list is invisible to clients.
/// </summary>
public static class DebugMcpContract
{
    public static JsonArray BuildToolList() => new(
        Tool(
            "describe",
            "Overview of the running app: instance, windows, storage location, and log file. Start here.",
            new()),
        Tool(
            "configs_snapshot",
            "Read current EasyTier configurations, service statuses, and settings summary.",
            new()),
        Tool(
            "visual_tree",
            "Dump the visual tree below the main window or a named control ('#Name').",
            new()
            {
                ["path"] = Prop("string", "Starting visual ('MainWindow' or '#ControlName'; default 'MainWindow')."),
                ["max_depth"] = Prop("integer", "Maximum depth (default 12)."),
            }),
        Tool("screenshot", "Render the main window to PNG.", new()),
        Tool(
            "read_logs",
            "Read the current app log tail.",
            new()
            {
                ["lines"] = Prop("integer", "Lines, 1-2000 (default 200)."),
                ["filter"] = Prop("string", "Case-insensitive filter."),
            }));

    private static JsonObject Tool(
        string name,
        string description,
        JsonObject properties,
        string[]? required = null
    )
    {
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required is { Length: > 0 })
            schema["required"] = new JsonArray(required.Select(r => (JsonNode)JsonValue.Create(r)!).ToArray());
        return new JsonObject
        {
            ["name"] = name,
            ["description"] = description,
            ["inputSchema"] = schema,
        };
    }

    private static JsonObject Prop(string type, string description) =>
        new() { ["type"] = type, ["description"] = description };
}
