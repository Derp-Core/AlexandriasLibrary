using System.Collections.Concurrent;
using System.Text.Json;
using LibraryOfAlexandria.Models;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Talks to the official Steam Web API to resolve users, owned games, and achievements.
/// </summary>
public class SteamService
{
    #region Fields

    private readonly HttpClient _http;
    private readonly string _key;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the service. The API key is read from configuration (user secrets), never hardcoded.
    /// </summary>
    public SteamService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _key = config["Steam:ApiKey"] ?? throw new Exception("Missing Steam:ApiKey");
    }

    #endregion

    #region User Lookup

    /// <summary>
    /// Converts a SteamID64, custom URL name, or full profile link into a SteamID64.
    /// </summary>
    /// <param name="input">A 17-digit ID, a custom name, or a steamcommunity.com link.</param>
    /// <returns>The SteamID64, or null if the user could not be found.</returns>
    public async Task<string?> ResolveSteamIdAsync(string input)
    {
        input = input.Trim().TrimEnd('/');

        // If it's a link, pull out the part we need
        if (input.Contains("steamcommunity.com", StringComparison.OrdinalIgnoreCase))
        {
            if (!input.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                input = "https://" + input;

            if (Uri.TryCreate(input, UriKind.Absolute, out var uri))
            {
                var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 &&
                    (parts[0].Equals("id", StringComparison.OrdinalIgnoreCase) ||
                     parts[0].Equals("profiles", StringComparison.OrdinalIgnoreCase)))
                {
                    input = parts[1];
                }
            }
        }

        // Already a SteamID64
        if (input.Length == 17 && input.All(char.IsDigit)) return input;

        // Otherwise treat it as a custom URL name
        var json = await _http.GetStringAsync(
            $"https://api.steampowered.com/ISteamUser/ResolveVanityURL/v1/?key={_key}&vanityurl={Uri.EscapeDataString(input)}");
        var r = JsonDocument.Parse(json).RootElement.GetProperty("response");
        return r.GetProperty("success").GetInt32() == 1 ? r.GetProperty("steamid").GetString() : null;
    }

    #endregion

    #region Library

    /// <summary>
    /// Gets every game the user owns, including playtime.
    /// </summary>
    /// <param name="steamId">The user's SteamID64.</param>
    /// <returns>The owned games, or an empty list if the profile is private.</returns>
    public async Task<List<OwnedGame>> GetOwnedGamesAsync(string steamId)
    {
        var json = await _http.GetStringAsync(
            $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key={_key}&steamid={steamId}&include_appinfo=true&include_played_free_games=true");
        var r = JsonDocument.Parse(json).RootElement.GetProperty("response");
        if (!r.TryGetProperty("games", out var games)) return new(); // private profile

        return games.EnumerateArray().Select(g => new OwnedGame
        {
            AppId = g.GetProperty("appid").GetInt32(),
            Name = g.GetProperty("name").GetString() ?? "",
            PlaytimeMinutes = g.GetProperty("playtime_forever").GetInt32()
        }).ToList();
    }

    #endregion

    #region Achievements

    /// <summary>
    /// Gets how many achievements the user has earned for one game.
    /// </summary>
    /// <param name="steamId">The user's SteamID64.</param>
    /// <param name="appId">The Steam app ID of the game.</param>
    /// <returns>Earned and total counts, or null if the game has no achievements or they aren't visible.</returns>
    public async Task<(int Earned, int Total)?> GetAchievementsAsync(string steamId, int appId)
    {
        var resp = await _http.GetAsync(
            $"https://api.steampowered.com/ISteamUserStats/GetPlayerAchievements/v1/?key={_key}&steamid={steamId}&appid={appId}");
        if (!resp.IsSuccessStatusCode) return null; // no achievements or not visible

        var json = await resp.Content.ReadAsStringAsync();
        var root = JsonDocument.Parse(json).RootElement;
        if (!root.TryGetProperty("playerstats", out var ps) ||
            !ps.TryGetProperty("achievements", out var list)) return null;

        int total = 0, earned = 0;
        foreach (var a in list.EnumerateArray())
        {
            total++;
            if (a.GetProperty("achieved").GetInt32() == 1) earned++;
        }
        return total == 0 ? null : (earned, total);
    }

    #endregion

    #region Display name

    /// <summary>
    /// Gets a user's Steam display name.
    /// </summary>
    /// <param name="steamId">The user's SteamID64.</param>
    /// <returns>The name, or null if it couldn't be read.</returns>
    public async Task<string?> GetDisplayNameAsync(string steamId)
    {
        try
        {
            var json = await _http.GetStringAsync(
                $"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key={_key}&steamids={steamId}");
            var players = JsonDocument.Parse(json).RootElement.GetProperty("response").GetProperty("players");
            return players.GetArrayLength() > 0 ? players[0].GetProperty("personaname").GetString() : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// Same as <see cref="GetDisplayNameAsync"/>. This older name is kept because the login pages call it.
    /// </summary>
    public Task<string?> GetPlayerNameAsync(string steamId) => GetDisplayNameAsync(steamId);

    #endregion

    #region Wishlist

    /// <summary>Wishlists already fetched, so the bell, the wishlist page and a refresh don't all ask Steam.</summary>
    private static readonly ConcurrentDictionary<string, (DateTime At, List<WishlistItem> Items)> _wishlistCache = new();

    /// <summary>How long a fetched wishlist (and its prices) is reused.</summary>
    private static readonly TimeSpan WishlistLifetime = TimeSpan.FromMinutes(10);

    /// <summary>How many games to price in one request.</summary>
    private const int PriceBatchSize = 50;

    /// <summary>
    /// Gets a user's wishlist with current prices and discounts. Needs the user's Steam
    /// "Game details" privacy to be public.
    /// </summary>
    /// <param name="steamId">The user's SteamID64.</param>
    /// <param name="forceRefresh">True to skip the saved copy and ask Steam again.</param>
    /// <returns>The wishlist (empty if there is nothing on it or it isn't visible), or null if Steam couldn't be reached.</returns>
    public async Task<List<WishlistItem>?> GetWishlistAsync(string steamId, bool forceRefresh = false)
    {
        if (!forceRefresh && _wishlistCache.TryGetValue(steamId, out var saved)
            && DateTime.UtcNow - saved.At < WishlistLifetime)
            return saved.Items;

        // 1. Which games are on the list
        var items = new List<WishlistItem>();
        try
        {
            var json = await _http.GetStringAsync(
                $"https://api.steampowered.com/IWishlistService/GetWishlist/v1/?key={_key}&steamid={steamId}");
            var root = JsonDocument.Parse(json).RootElement;

            if (root.TryGetProperty("response", out var response)
                && response.TryGetProperty("items", out var list)
                && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in list.EnumerateArray())
                {
                    if (!e.TryGetProperty("appid", out var a) || a.ValueKind != JsonValueKind.Number) continue;
                    var item = new WishlistItem { AppId = a.GetInt32(), Name = $"App {a.GetInt32()}" };
                    item.Priority = ReadInt(e, "priority");
                    var added = ReadInt(e, "date_added");
                    if (added > 0) item.DateAdded = DateTimeOffset.FromUnixTimeSeconds(added).UtcDateTime;
                    items.Add(item);
                }
            }
        }
        catch { return null; }

        // 2. Names and prices, 50 games per request
        foreach (var chunk in items.Chunk(PriceBatchSize))
        {
            try { await FillFromStoreAsync(chunk); }
            catch { /* leave these games without prices; the rest still work */ }
        }

        // 3. Anything the store gave no price for gets a second try from the price endpoint
        var unpriced = items.Where(i => i.CurrentPrice is null && !i.IsFree).ToList();
        foreach (var chunk in unpriced.Chunk(PriceBatchSize))
        {
            try { await FillFromPriceOverviewAsync(chunk); }
            catch { /* this endpoint may refuse batches; those games just show "No price yet" */ }
        }

        _wishlistCache[steamId] = (DateTime.UtcNow, items);
        return items;
    }

    /// <summary>Asks Steam's store for the name and best price of a batch of games.</summary>
    private async Task FillFromStoreAsync(WishlistItem[] chunk)
    {
        var input = new
        {
            ids = chunk.Select(i => new { appid = i.AppId }).ToArray(),
            context = new { language = "english", country_code = "US" },
            data_request = new { include_basic_info = true, include_best_purchase_option = true }
        };
        var url = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json="
                  + Uri.EscapeDataString(JsonSerializer.Serialize(input));

        var json = await _http.GetStringAsync(url);
        var root = JsonDocument.Parse(json).RootElement;
        if (!root.TryGetProperty("response", out var response)
            || !response.TryGetProperty("store_items", out var storeItems)
            || storeItems.ValueKind != JsonValueKind.Array) return;

        var byId = chunk.ToDictionary(i => i.AppId);
        foreach (var e in storeItems.EnumerateArray())
        {
            int appId = ReadInt(e, "appid");
            if (appId == 0) appId = ReadInt(e, "id");
            if (!byId.TryGetValue(appId, out var item)) continue;

            var name = ReadString(e, "name");
            if (!string.IsNullOrWhiteSpace(name)) item.Name = name;

            if (e.TryGetProperty("is_free", out var free) && free.ValueKind == JsonValueKind.True)
            {
                item.IsFree = true;
                item.CurrentPrice = "Free";
                continue;
            }

            if (e.TryGetProperty("best_purchase_option", out var best) && best.ValueKind == JsonValueKind.Object)
            {
                item.CurrentPrice = ReadString(best, "formatted_final_price");
                item.OriginalPrice = ReadString(best, "formatted_original_price");
                item.DiscountPercent = ReadInt(best, "discount_pct");
            }
        }
    }

    /// <summary>Fallback: asks the store's price endpoint about a batch of games.</summary>
    private async Task FillFromPriceOverviewAsync(IReadOnlyCollection<WishlistItem> chunk)
    {
        var ids = string.Join(",", chunk.Select(i => i.AppId));
        var json = await _http.GetStringAsync(
            $"https://store.steampowered.com/api/appdetails?appids={ids}&filters=price_overview&cc=us&l=english");
        var root = JsonDocument.Parse(json).RootElement;

        foreach (var item in chunk)
        {
            if (!root.TryGetProperty(item.AppId.ToString(), out var entry)
                || !entry.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Object
                || !data.TryGetProperty("price_overview", out var price)) continue;

            item.CurrentPrice = ReadString(price, "final_formatted");
            item.OriginalPrice = ReadString(price, "initial_formatted");
            item.DiscountPercent = ReadInt(price, "discount_percent");
        }
    }

    /// <summary>Reads a number that Steam may send as a number or as text. Returns 0 if missing.</summary>
    private static int ReadInt(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var parsed)) return parsed;
        return 0;
    }

    /// <summary>Reads a text value, or null if it is missing or empty.</summary>
    private static string? ReadString(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String) return null;
        var s = v.GetString();
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }

    #endregion
}