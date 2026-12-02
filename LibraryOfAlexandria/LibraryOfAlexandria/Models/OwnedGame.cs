namespace LibraryOfAlexandria.Models;

/// <summary>
/// A game owned by a Steam user, along with achievement, tag, and completion details.
/// </summary>
public class OwnedGame
{
<<<<<<< Updated upstream
    public class OwnedGame
    {
        public int AppId { get; set; }
        public string Name { get; set; } = "";
        public int PlaytimeMinutes { get; set; }
        public string HeaderUrl => $"https://cdn.cloudflare.steamstatic.com/steam/apps/{AppId}/header.jpg";
        public int? AchievementsEarned { get; set; }
        public int? AchievementsTotal { get; set; }
        public List<string> Tags { get; set; } = new();
    }
}
=======
    #region Steam Data

    /// <summary>The Steam app ID for this game.</summary>
    public int AppId { get; set; }

    /// <summary>The display name of the game.</summary>
    public string Name { get; set; } = "";

    /// <summary>Total playtime in minutes.</summary>
    public int PlaytimeMinutes { get; set; }

    /// <summary>URL of the game's header image on Steam's CDN.</summary>
    public string HeaderUrl => $"https://cdn.cloudflare.steamstatic.com/steam/apps/{AppId}/header.jpg";

    /// <summary>Link to the game's Steam store page.</summary>
    public string StoreUrl => $"https://store.steampowered.com/app/{AppId}";

    #endregion

    #region Details (loaded on demand)

    /// <summary>Achievements the user has earned. Null if not loaded or the game has none.</summary>
    public int? AchievementsEarned { get; set; }

    /// <summary>Total achievements available. Null if not loaded or the game has none.</summary>
    public int? AchievementsTotal { get; set; }

    /// <summary>Top community tags for the game, from SteamSpy.</summary>
    public List<string> Tags { get; set; } = new();

    #endregion

    #region Completion status

    /// <summary>A status the user chose by hand, or null to use the automatic one.</summary>
    public string? ManualStatus { get; set; }

    /// <summary>True when the user has set the status themselves, so it no longer updates on its own.</summary>
    public bool IsManual => ManualStatus is not null;

    /// <summary>
    /// The status worked out from achievements and playtime: all achievements earned,
    /// then no playtime, then everything else. "Playing" is never automatic, because
    /// the app can't tell whether a game is installed.
    /// </summary>
    public string AutoStatus =>
        AchievementsTotal > 0 && AchievementsEarned == AchievementsTotal ? CompletionStatuses.Hundred
        : PlaytimeMinutes == 0 ? CompletionStatuses.NotStarted
        : CompletionStatuses.NotCurrentlyPlaying;

    /// <summary>The status to show: the manual one if set, otherwise the automatic one.</summary>
    public string Status => ManualStatus ?? AutoStatus;

    #endregion
}
>>>>>>> Stashed changes
