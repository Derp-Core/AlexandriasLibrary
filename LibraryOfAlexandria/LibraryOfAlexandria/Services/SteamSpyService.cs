using System.Collections.Concurrent;
using System.Text.Json;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Gets community tags from SteamSpy, since Steam's official API doesn't provide them.
/// SteamSpy is rate limited to about one request per second, so results are cached.
/// </summary>
public class SteamSpyService
{
    #region Fields

    private readonly HttpClient _http;

    /// <summary>
    /// Tags by app ID, ordered by votes. Shared by every user until the app restarts.
    /// The database teammate can replace this with MongoDB later.
    /// </summary>
    private static readonly ConcurrentDictionary<int, List<string>> _cache = new();

    #endregion

    #region Constructor

    /// <summary>Creates the service with an injected HttpClient.</summary>
    public SteamSpyService(HttpClient http) => _http = http;

    #endregion

    #region Tags

    /// <summary>True if this game's tags are already cached, so no web request is needed.</summary>
    public bool IsCached(int appId) => _cache.ContainsKey(appId);

    /// <summary>
    /// Gets the most-voted tags for a game.
    /// </summary>
    /// <param name="appId">The Steam app ID of the game.</param>
    /// <param name="count">How many top tags to return.</param>
    /// <returns>Tag names ordered by votes, or an empty list if the game has none.</returns>
    public async Task<List<string>> GetTopTagsAsync(int appId, int count = 8)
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
        return all.Take(count).ToList();
    }

    #endregion
}