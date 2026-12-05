using LibraryOfAlexandria.Models;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using System.Text.Json;
using static System.Net.WebRequestMethods;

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
        // !!!! Merge Conflict !!!!
            //return games.EnumerateArray().Select(g => new OwnedGame
            //{
            //    AppId = g.GetProperty("appid").GetInt32(),
            //    Name = g.GetProperty("name").GetString() ?? "",
            //    PlaytimeMinutes = g.GetProperty("playtime_forever").GetInt32()
            //}).ToList();
        //}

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

    public async Task<string?> GetPlayerNameAsync(string steamId)
    {
        var r = await _http.GetAsync($"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v0002/?key={_key}&steamids={steamId}");
        if (!r.IsSuccessStatusCode) return null;

        var json = await r.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("response", out var response) ||
            !response.TryGetProperty("players", out var players) ||
            players.GetArrayLength() == 0) return null;

        return players[0].GetProperty("personaname").GetString();
    }
}