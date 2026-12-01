using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using LibraryOfAlexandria.Models;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Reads game system requirements from the Steam Store API (no key needed).
/// </summary>
public class SteamStoreService
{
    #region Fields

    private readonly HttpClient _http;

    /// <summary>Temporary in-memory cache. The database teammate can replace this later.</summary>
    private static readonly ConcurrentDictionary<int, GameRequirements?> _cache = new();

    #endregion

    #region Constructor

    /// <summary>Creates the service with an injected HttpClient.</summary>
    public SteamStoreService(HttpClient http) => _http = http;

    #endregion

    #region Public API

    /// <summary>
    /// Gets the PC requirements for one game.
    /// </summary>
    /// <param name="appId">The Steam app ID.</param>
    /// <returns>The requirements, or null if Steam lists none.</returns>
    public async Task<GameRequirements?> GetRequirementsAsync(int appId)
    {
        if (_cache.TryGetValue(appId, out var cached)) return cached;

        var json = await _http.GetStringAsync(
            $"https://store.steampowered.com/api/appdetails?appids={appId}&cc=us&l=english");
        var root = JsonDocument.Parse(json).RootElement.GetProperty(appId.ToString());

        GameRequirements? result = null;

        if (root.GetProperty("success").GetBoolean()
            && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("pc_requirements", out var req) && req.ValueKind == JsonValueKind.Object)
        {
            result = new GameRequirements
            {
                Minimum = ParseSet(req, "minimum"),
                Recommended = ParseSet(req, "recommended")
            };
        }

        // Only reached when Steam answered, so a failed request is never cached
        _cache[appId] = result;
        return result;
    }

    #endregion

    #region Parsing helpers

    /// <summary>Turns one "minimum" or "recommended" HTML string into a RequirementSet.</summary>
    private static RequirementSet? ParseSet(JsonElement req, string name)
    {
        if (!req.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String) return null;
        var html = el.GetString() ?? "";

        // Turn line-ending tags into newlines, strip every other tag, then read "Label: value" lines
        var withBreaks = Regex.Replace(html, @"<\s*(br\s*/?|/li|/p|/ul|/div)\s*>", "\n",
            RegexOptions.IgnoreCase);
        var text = WebUtility.HtmlDecode(Regex.Replace(withBreaks, "<.*?>", ""))
            .Replace('\u00A0', ' ');

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split('\n'))
        {
            var idx = line.IndexOf(':');
            if (idx <= 0) continue;

            var label = line[..idx].Replace("*", "").Trim();
            var value = line[(idx + 1)..].Trim();
            if (value.Length > 0) fields[label] = value;
        }

        var memory = Pick(fields, "Memory", "RAM");
        var storage = Pick(fields, "Storage", "Hard Drive", "Hard Disk Space", "Disk Space");

        return new RequirementSet
        {
            Os = Pick(fields, "OS"),
            Processor = Pick(fields, "Processor", "CPU"),
            Memory = memory,
            Graphics = Pick(fields, "Graphics", "Video Card"),
            Storage = storage,
            RawText = Clean(html),
            RamGb = ParseGb(memory),
            StorageGb = ParseGb(storage)
        };
    }

    /// <summary>Returns the first field that exists under any of the given labels.</summary>
    private static string? Pick(Dictionary<string, string> fields, params string[] labels)
    {
        foreach (var l in labels)
            if (fields.TryGetValue(l, out var v) && v.Length > 0) return v;
        return null;
    }

    /// <summary>Strips HTML tags, decodes entities, and collapses whitespace.</summary>
    private static string Clean(string html) =>
        Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<.*?>", " ")), @"\s+", " ").Trim();

    /// <summary>Finds a size like "8 GB" or "512 MB" and returns it in GB, or null.</summary>
    private static double? ParseGb(string? text)
    {
        if (text is null) return null;
        var m = Regex.Match(text, @"(\d+(?:\.\d+)?)\s*(MB|GB|TB)", RegexOptions.IgnoreCase);
        if (!m.Success) return null;

        var value = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        return m.Groups[2].Value.ToUpperInvariant() switch
        {
            "MB" => value / 1024,
            "TB" => value * 1024,
            _ => value
        };
    }

    #endregion
}