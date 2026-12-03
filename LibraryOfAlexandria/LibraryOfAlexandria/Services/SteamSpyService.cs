using System.Collections.Concurrent;
using System.Text.Json;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Gets community tags for games. The fast route asks Steam's store for 50 games at a time
/// (<see cref="PreloadFromStoreAsync"/>). The slow route is SteamSpy, one game per second, and is
/// only used for games the store doesn't answer for. Everything is cached and saved to disk.
/// </summary>
public class SteamSpyService
{
    #region Fields

    private readonly HttpClient _http;

    /// <summary>How many games to ask Steam's store about in one request.</summary>
    private const int BatchSize = 50;

    /// <summary>How many tags to keep per game, most popular first.</summary>
    public const int TagsPerGame = 12;

    /// <summary>Steam's tag names by tag ID. Fetched once per run of the app.</summary>
    private static Dictionary<int, string>? _tagNames;

    /// <summary>Stops two requests for the tag names from running at once.</summary>
    private static readonly SemaphoreSlim _namesLock = new(1, 1);

    /// <summary>
    /// Tags by app ID, ordered by votes. Shared by every user. Loaded from a file on startup
    /// and saved back to it, so tags survive restarts.
    /// The database teammate can replace this with MongoDB later.
    /// </summary>
    private static readonly ConcurrentDictionary<int, List<string>> _cache = Load();

    /// <summary>Where the cache is saved, in the project folder. Add App_Data/ to .gitignore.</summary>
    private static readonly string CachePath =
        Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "steamspy-tags.json");

    /// <summary>Stops two saves from writing the file at the same time.</summary>
    private static readonly object _saveLock = new();

    /// <summary>How many tags were added since the last save.</summary>
    private static int _unsaved = 0;

    #endregion

    #region Saving

    /// <summary>Reads the saved tags from disk. A missing or damaged file just means an empty cache.</summary>
    private static ConcurrentDictionary<int, List<string>> Load()
    {
        try
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "steamspy-tags.json");
            if (File.Exists(path))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<int, List<string>>>(File.ReadAllText(path));
                if (saved is not null) return new ConcurrentDictionary<int, List<string>>(saved);
            }
        }
        catch { /* start fresh if the file can't be read */ }

        return new ConcurrentDictionary<int, List<string>>();
    }

    /// <summary>Writes the cache to disk now. Safe to call as often as you like.</summary>
    public void Flush()
    {
        lock (_saveLock)
        {
            if (_unsaved == 0) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
                var temp = CachePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_cache.ToDictionary(k => k.Key, k => k.Value)));
                File.Move(temp, CachePath, overwrite: true);
                _unsaved = 0;
            }
            catch { /* saving is a bonus; the app still works without it */ }
        }
    }

    #endregion

    #region Constructor

    /// <summary>Creates the service with an injected HttpClient.</summary>
    public SteamSpyService(HttpClient http) => _http = http;

    #endregion

    #region Tags

    /// <summary>True if this game's tags are already cached, so no web request is needed.</summary>
    public bool IsCached(int appId) => _cache.ContainsKey(appId);

    /// <summary>The cached tags for a game, or null if it isn't cached yet.</summary>
    public List<string>? GetCached(int appId) =>
        _cache.TryGetValue(appId, out var tags) ? tags.Take(TagsPerGame).ToList() : null;

    /// <summary>
    /// Gets the most-voted tags for a game.
    /// </summary>
    /// <param name="appId">The Steam app ID of the game.</param>
    /// <param name="count">How many top tags to return.</param>
    /// <returns>Tag names ordered by votes, or an empty list if the game has none.</returns>
    public async Task<List<string>> GetTopTagsAsync(int appId, int count = TagsPerGame)
    {
        if (_cache.TryGetValue(appId, out var cached))
            return cached.Take(count).ToList();

        var json = await _http.GetStringAsync(
            $"https://steamspy.com/api.php?request=appdetails&appid={appId}");
        var root = JsonDocument.Parse(json).RootElement;

        // SteamSpy returns [] instead of {} when a game has no tags
        var all = new List<string>();
        if (root.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Object)
        {
            all = tags.EnumerateObject()
                .OrderByDescending(t => t.Value.GetInt32())
                .Select(t => t.Name)
                .ToList();
        }

        // Only reached when SteamSpy answered, so a failed request is never cached
        _cache[appId] = all;
        if (Interlocked.Increment(ref _unsaved) >= 25) Flush();   // save in batches
        return all.Take(count).ToList();
    }

    #endregion

    #region Fast route: Steam's store

    /// <summary>
    /// Fills the cache for many games at once by asking Steam's store for 50 games per request.
    /// A library of 1,000 games takes about 20 requests instead of 1,000. Games the store
    /// doesn't answer for are left uncached, so <see cref="GetTopTagsAsync"/> can fall back to SteamSpy.
    /// </summary>
    /// <param name="appIds">The games to look up. Games already cached are skipped.</param>
    /// <param name="onBatch">Called after each batch, so the page can show tags as they arrive.</param>
    /// <param name="ct">Stops the loading, for example when a new library is loaded.</param>
    /// <returns>How many games were filled in.</returns>
    public async Task<int> PreloadFromStoreAsync(IEnumerable<int> appIds, Func<Task>? onBatch, CancellationToken ct)
    {
        var todo = appIds.Where(id => !_cache.ContainsKey(id)).Distinct().ToList();
        if (todo.Count == 0) return 0;

        Dictionary<int, string> names;
        try { names = await GetTagNamesAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch { return 0; }   // the store is unreachable, so the slow route takes over
        if (names.Count == 0) return 0;

        int filled = 0;
        foreach (var chunk in todo.Chunk(BatchSize))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var input = new
                {
                    ids = chunk.Select(id => new { appid = id }).ToArray(),
                    context = new { language = "english", country_code = "US" },
                    data_request = new { include_tag_count = 20 }
                };
                var url = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json="
                          + Uri.EscapeDataString(JsonSerializer.Serialize(input));

                var json = await _http.GetStringAsync(url, ct);
                filled += ReadBatch(json, names);
            }
            catch (OperationCanceledException) { throw; }
            catch { /* skip this batch; its games fall back to the slow route */ }

            if (onBatch is not null) await onBatch();
            await Task.Delay(150, ct);   // be polite to the store
        }

        Flush();
        return filled;
    }

    /// <summary>Reads one store response and caches the tags of every game in it. Returns how many were cached.</summary>
    private static int ReadBatch(string json, Dictionary<int, string> names)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("response", out var response)
            || !response.TryGetProperty("store_items", out var items)
            || items.ValueKind != JsonValueKind.Array)
            return 0;

        int count = 0;
        foreach (var item in items.EnumerateArray())
        {
            // success is 1 when the store knows the game; other values mean hidden or delisted
            if (item.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.Number && ok.GetInt32() != 1)
                continue;

            int appId;
            if (item.TryGetProperty("appid", out var a) && a.ValueKind == JsonValueKind.Number) appId = a.GetInt32();
            else if (item.TryGetProperty("id", out var i2) && i2.ValueKind == JsonValueKind.Number) appId = i2.GetInt32();
            else continue;

            var ids = ReadTagIds(item);
            if (ids is null) continue;   // no tag field at all: unknown, leave it for the slow route

            _cache[appId] = ids.Where(names.ContainsKey).Select(id => names[id]).Distinct().Take(TagsPerGame).ToList();
            Interlocked.Increment(ref _unsaved);
            count++;
        }
        return count;
    }

    /// <summary>Reads a game's tag IDs, most popular first. Returns null if the response has no tag field.</summary>
    private static List<int>? ReadTagIds(JsonElement item)
    {
        if (item.TryGetProperty("tagids", out var ids) && ids.ValueKind == JsonValueKind.Array)
            return ids.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => e.GetInt32()).ToList();

        if (item.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
            return tags.EnumerateArray()
                .Select(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("tagid", out var t) && t.ValueKind == JsonValueKind.Number
                    ? t.GetInt32() : -1)
                .Where(id => id >= 0)
                .ToList();

        return null;
    }

    /// <summary>Gets Steam's list of tag names, once per run of the app.</summary>
    private async Task<Dictionary<int, string>> GetTagNamesAsync(CancellationToken ct)
    {
        if (_tagNames is not null) return _tagNames;

        await _namesLock.WaitAsync(ct);
        try
        {
            if (_tagNames is not null) return _tagNames;

            var json = await _http.GetStringAsync(
                "https://api.steampowered.com/IStoreService/GetTagList/v1/?language=english", ct);
            using var doc = JsonDocument.Parse(json);

            var names = new Dictionary<int, string>();
            if (doc.RootElement.TryGetProperty("response", out var response)
                && response.TryGetProperty("tags", out var tags)
                && tags.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in tags.EnumerateArray())
                {
                    if (t.TryGetProperty("tagid", out var id) && id.ValueKind == JsonValueKind.Number
                        && t.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                        names[id.GetInt32()] = name.GetString() ?? "";
                }
            }

            if (names.Count > 0) _tagNames = names;   // an empty answer is never kept
            return names;
        }
        finally { _namesLock.Release(); }
    }

    #endregion
}