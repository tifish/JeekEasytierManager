using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace JeekEasyTierManager;

/// <summary>
/// AOT-safe TOML document model, parser, and writer replacing reflection-based Nett.
/// Supports root keys, <c>[table]</c> sections, <c>[[array_of_tables]]</c>, strings
/// (basic and literal), booleans, numbers, and arrays while preserving unknown entries.
/// </summary>
public sealed class TomlTable
{
    private readonly Dictionary<string, object> _entries = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];

    public IReadOnlyList<string> Keys => _order;

    public object this[string key]
    {
        get => _entries[key];
        set
        {
            if (!_entries.ContainsKey(key))
                _order.Add(key);
            _entries[key] = value;
        }
    }

    public bool TryGetValue(string key, out object? value) => _entries.TryGetValue(key, out value);

    public bool Remove(string key)
    {
        if (!_entries.Remove(key))
            return false;
        _order.Remove(key);
        return true;
    }

    public TomlTable CreateEmptyAttachedTable() => new();
}

public static class Toml
{
    public static TomlTable ReadFile(string path) =>
        Parse(File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "");

    public static void WriteFile(TomlTable table, string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, Serialize(table), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static TomlTable Parse(string content)
    {
        var root = new TomlTable();
        var current = root;
        var lines = content.Replace("\r\n", "\n").Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = StripComment(lines[i]).Trim();
            if (line.Length == 0)
                continue;

            if (line.StartsWith("[[", StringComparison.Ordinal) && line.EndsWith("]]", StringComparison.Ordinal))
            {
                var name = line[2..^2].Trim();
                if (name.Length == 0)
                    continue;
                if (!root.TryGetValue(name, out var existing) || existing is not List<TomlTable> list)
                {
                    list = [];
                    root[name] = list;
                }
                var item = new TomlTable();
                list.Add(item);
                current = item;
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var name = line[1..^1].Trim();
                if (name.Length == 0)
                    continue;
                current = GetOrCreateSubTable(root, name);
                continue;
            }

            var eq = FindEqualsOutsideQuotes(line);
            if (eq <= 0)
                continue;

            var key = UnquoteKey(line[..eq].Trim());
            var rawVal = line[(eq + 1)..].Trim();

            // Support multi-line arrays ([ ... ] spanning lines).
            if (rawVal.StartsWith('[') && !IsBalancedArray(rawVal))
            {
                var sb = new StringBuilder(rawVal);
                while (i + 1 < lines.Length && !IsBalancedArray(sb.ToString()))
                {
                    i++;
                    var next = StripComment(lines[i]).Trim();
                    if (next.Length > 0)
                        sb.Append(' ').Append(next);
                }
                rawVal = sb.ToString();
            }

            if (key.Length > 0)
                current[key] = ParseValue(rawVal);
        }

        return root;
    }

    public static string Serialize(TomlTable root)
    {
        var sb = new StringBuilder();

        // 1. Scalar and array keys at root first.
        foreach (var key in root.Keys)
        {
            if (!root.TryGetValue(key, out var value) || value is null)
                continue;
            if (value is TomlTable or List<TomlTable>)
                continue;
            sb.Append(FormatKey(key)).Append(" = ").AppendLine(FormatValue(value));
        }

        // 2. [table] and [[table_array]] sections.
        foreach (var key in root.Keys)
        {
            if (!root.TryGetValue(key, out var value) || value is null)
                continue;

            if (value is TomlTable sub)
            {
                if (sb.Length > 0)
                    sb.AppendLine();
                sb.Append('[').Append(key).AppendLine("]");
                foreach (var subKey in sub.Keys)
                {
                    if (sub.TryGetValue(subKey, out var subVal) && subVal is not null)
                        sb.Append(FormatKey(subKey)).Append(" = ").AppendLine(FormatValue(subVal));
                }
            }
            else if (value is List<TomlTable> tableArray)
            {
                foreach (var item in tableArray)
                {
                    if (sb.Length > 0)
                        sb.AppendLine();
                    sb.Append("[[").Append(key).AppendLine("]]");
                    foreach (var subKey in item.Keys)
                    {
                        if (item.TryGetValue(subKey, out var subVal) && subVal is not null)
                            sb.Append(FormatKey(subKey)).Append(" = ").AppendLine(FormatValue(subVal));
                    }
                }
            }
        }

        return sb.ToString();
    }

    private static TomlTable GetOrCreateSubTable(TomlTable root, string dottedName)
    {
        var table = root;
        foreach (var segment in dottedName.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var key = UnquoteKey(segment);
            if (!table.TryGetValue(key, out var existing) || existing is not TomlTable child)
            {
                child = new TomlTable();
                table[key] = child;
            }
            table = child;
        }
        return table;
    }

    private static string StripComment(string line)
    {
        var inDouble = false;
        var inSingle = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && inDouble && i + 1 < line.Length)
            {
                i++;
                continue;
            }
            if (c == '"' && !inSingle) inDouble = !inDouble;
            else if (c == '\'' && !inDouble) inSingle = !inSingle;
            else if (c == '#' && !inDouble && !inSingle) return line[..i];
        }
        return line;
    }

    private static int FindEqualsOutsideQuotes(string line)
    {
        var inDouble = false;
        var inSingle = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && inDouble && i + 1 < line.Length) { i++; continue; }
            if (c == '"' && !inSingle) inDouble = !inDouble;
            else if (c == '\'' && !inDouble) inSingle = !inSingle;
            else if (c == '=' && !inDouble && !inSingle) return i;
        }
        return -1;
    }

    private static bool IsBalancedArray(string text)
    {
        var depth = 0;
        var inDouble = false;
        var inSingle = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && inDouble && i + 1 < text.Length) { i++; continue; }
            if (c == '"' && !inSingle) inDouble = !inDouble;
            else if (c == '\'' && !inDouble) inSingle = !inSingle;
            else if (!inDouble && !inSingle)
            {
                if (c == '[') depth++;
                else if (c == ']') depth--;
            }
        }
        return depth <= 0;
    }

    private static string UnquoteKey(string key) =>
        key.Length >= 2 && ((key[0] == '"' && key[^1] == '"') || (key[0] == '\'' && key[^1] == '\''))
            ? UnescapeBasicString(key[1..^1])
            : key;

    private static object ParseValue(string raw)
    {
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
            return UnescapeBasicString(raw[1..^1]);
        if (raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\'')
            return raw[1..^1];
        if (raw.Equals("true", StringComparison.Ordinal))
            return true;
        if (raw.Equals("false", StringComparison.Ordinal))
            return false;
        if (raw.StartsWith('[') && raw.EndsWith(']'))
            return ParseArray(raw[1..^1]);
        if (long.TryParse(raw.Replace("_", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
            return l;
        if (double.TryParse(raw.Replace("_", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return d;
        return raw;
    }

    private static List<object> ParseArray(string inner)
    {
        var items = new List<object>();
        var current = new StringBuilder();
        var inDouble = false;
        var inSingle = false;
        var depth = 0;
        for (var i = 0; i < inner.Length; i++)
        {
            var c = inner[i];
            if (c == '\\' && inDouble && i + 1 < inner.Length)
            {
                current.Append(c).Append(inner[++i]);
                continue;
            }
            if (c == '"' && !inSingle) inDouble = !inDouble;
            else if (c == '\'' && !inDouble) inSingle = !inSingle;
            else if (!inDouble && !inSingle)
            {
                if (c == '[') depth++;
                else if (c == ']') depth--;
                else if (c == ',' && depth == 0)
                {
                    var part = current.ToString().Trim();
                    if (part.Length > 0)
                        items.Add(ParseValue(part));
                    current.Clear();
                    continue;
                }
            }
            current.Append(c);
        }
        var last = current.ToString().Trim();
        if (last.Length > 0)
            items.Add(ParseValue(last));
        return items;
    }

    private static string UnescapeBasicString(string value)
    {
        if (!value.Contains('\\'))
            return value;
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                sb.Append(value[++i] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    '\\' => '\\',
                    '"' => '"',
                    var other => other,
                });
            }
            else
            {
                sb.Append(value[i]);
            }
        }
        return sb.ToString();
    }

    private static string FormatKey(string key) =>
        key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? key
            : FormatString(key);

    private static string FormatString(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('"');
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                default: sb.Append(c); break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    private static string FormatValue(object value) => value switch
    {
        string s => FormatString(s),
        bool b => b ? "true" : "false",
        long l => l.ToString(CultureInfo.InvariantCulture),
        int n => n.ToString(CultureInfo.InvariantCulture),
        double d => d.ToString(CultureInfo.InvariantCulture),
        float f => f.ToString(CultureInfo.InvariantCulture),
        IEnumerable<string> list => "[" + string.Join(", ", list.Select(FormatString)) + "]",
        IEnumerable<object> list => "[" + string.Join(", ", list.Select(FormatValue)) + "]",
        _ => FormatString(value.ToString() ?? ""),
    };
}

public static class TomlTableExt
{
    public static string Get(this TomlTable? table, string key, string defaultValue) =>
        table is not null && table.TryGetValue(key, out var value) && value is not null
            ? value as string ?? value.ToString() ?? defaultValue
            : defaultValue;

    public static bool Get(this TomlTable? table, string key, bool defaultValue)
    {
        if (table is null || !table.TryGetValue(key, out var value) || value is null)
            return defaultValue;
        return value switch
        {
            bool b => b,
            string s when bool.TryParse(s, out var parsed) => parsed,
            _ => defaultValue,
        };
    }

    public static long Get(this TomlTable? table, string key, long defaultValue)
    {
        if (table is null || !table.TryGetValue(key, out var value) || value is null)
            return defaultValue;
        return value switch
        {
            long l => l,
            int n => n,
            double d => (long)d,
            string s when long.TryParse(s, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => defaultValue,
        };
    }

    public static void Set(this TomlTable table, string key, bool value) => table[key] = value;

    public static void Set(this TomlTable table, string key, string value) => table[key] = value;

    public static void Set(this TomlTable table, string key, long value) => table[key] = value;

    public static void Set(this TomlTable table, string key, double value) => table[key] = value;

    public static void Set(this TomlTable table, string key, IDictionary<string, object> tableData)
    {
        var sub = new TomlTable();
        foreach (var (k, v) in tableData)
            sub[k] = v;
        table[key] = sub;
    }

    public static void Set(this TomlTable table, string key, IEnumerable<string> array) =>
        table[key] = array.ToList();

    public static void Set(this TomlTable table, string key, bool value, bool defaultValue)
    {
        if (value == defaultValue) table.Remove(key);
        else table[key] = value;
    }

    public static void Set(this TomlTable table, string key, string value, string defaultValue)
    {
        if (value == defaultValue) table.Remove(key);
        else table[key] = value;
    }

    public static void Set(this TomlTable table, string key, long value, long defaultValue)
    {
        if (value == defaultValue) table.Remove(key);
        else table[key] = value;
    }

    public static TomlTable? GetTable(this TomlTable? table, string key) =>
        table is not null && table.TryGetValue(key, out var value) && value is TomlTable sub ? sub : null;

    public static string GetMultiLinesTextFromArray(this TomlTable? table, string key)
    {
        if (table is null || !table.TryGetValue(key, out var value) || value is null)
            return "";
        return value switch
        {
            IEnumerable<string> strings => string.Join("\n", strings),
            IEnumerable<object> objs => string.Join("\n", objs.Select(o => o?.ToString() ?? "")),
            _ => "",
        };
    }

    public static void SetMultiLinesTextToArray(this TomlTable table, string key, string value)
    {
        var array = value
            .Split('\n')
            .Select(item => item.Trim())
            .Where(item => !string.IsNullOrEmpty(item))
            .ToList();
        if (array.Count == 0)
            table.Remove(key);
        else
            table[key] = array;
    }

    public static string GetMultiLinesTextFromTableArray(
        this TomlTable? table,
        string tableArrayKey,
        string propertyKey)
    {
        if (table is null || !table.TryGetValue(tableArrayKey, out var value) || value is not List<TomlTable> list)
            return "";
        return string.Join("\n", list.Select(item => item.Get(propertyKey, "")));
    }

    public static void SetMultiLinesTextToTableArray(
        this TomlTable table,
        string tableArrayKey,
        string propertyKey,
        string value)
    {
        var items = value
            .Split('\n')
            .Select(item => item.Trim())
            .Where(item => !string.IsNullOrEmpty(item))
            .ToList();

        if (items.Count == 0)
        {
            table.Remove(tableArrayKey);
            return;
        }

        var tableArray = new List<TomlTable>(items.Count);
        foreach (var item in items)
        {
            var entry = new TomlTable();
            entry.Set(propertyKey, item);
            tableArray.Add(entry);
        }
        table[tableArrayKey] = tableArray;
    }
}
