namespace LibraryOfAlexandria.Models;

/// <summary>
/// A game owned by a Steam user, along with achievement, tag, completion and Archipelago details.
/// </summary>
public class OwnedGame
{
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

    #region Custom tags

    /// <summary>Tags the user added to this game by hand. Never touched by the SteamSpy loader.</summary>
    public List<string> CustomTags { get; set; } = new();

    /// <summary>Tags this game got from the user's auto tag rules. Recalculated whenever data changes.</summary>
    public List<string> AutoTags { get; set; } = new();

    /// <summary>
    /// Steam tags, hand-made tags and auto tags together, with no repeats.
    /// Filters and the picker use this.
    /// </summary>
    public IEnumerable<string> AllTags =>
        Tags.Concat(CustomTags).Concat(AutoTags).Distinct(StringComparer.OrdinalIgnoreCase);

    #endregion

    #region Archipelago

    /// <summary>
    /// The game's name on Archipelago's supported list. For a "maybe" it is the closest name.
    /// Null when nothing on the list is close.
    /// </summary>
    public string? ArchipelagoName { get; set; }

    /// <summary>"supported", "maybe" (the name is close but not certain) or "none".</summary>
    public string ArchipelagoStatus { get; set; } = "none";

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