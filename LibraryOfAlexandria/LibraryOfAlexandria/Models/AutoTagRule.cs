namespace LibraryOfAlexandria.Models;

/// <summary>
/// A rule that tags many games at once. Every game that matches gets a tag with the rule's name.
/// A rule can use any mix of three checks (other tags, hours played, achievement percentage),
/// and a game must pass every check the rule uses.
/// </summary>
public class AutoTagRule
{
    #region Settings

    /// <summary>Unique ID, so a rule can be renamed without losing track of it.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>The tag name games receive, for example "any-Multiplayer".</summary>
    public string Name { get; set; } = "";

    /// <summary>Check 1: the game must have these tags (Steam tags or the user's own).</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>True: a game needs every tag listed. False: any one of them is enough.</summary>
    public bool MatchAll { get; set; }

    /// <summary>Check 2 is on: the game's hours played must be in range.</summary>
    public bool UseHours { get; set; }

    /// <summary>Fewest hours played, or null for no lower limit.</summary>
    public double? MinHours { get; set; }

    /// <summary>Most hours played, or null for no upper limit.</summary>
    public double? MaxHours { get; set; }

    /// <summary>Check 3 is on: the game's achievement percentage must be in range.</summary>
    public bool UseAchievements { get; set; }

    /// <summary>Lowest achievement percentage, or null for no lower limit.</summary>
    public double? MinPercent { get; set; }

    /// <summary>Highest achievement percentage, or null for no upper limit.</summary>
    public double? MaxPercent { get; set; }

    #endregion

    #region Matching

    /// <summary>
    /// True if the game passes every check this rule uses. A rule with no checks matches nothing.
    /// Games whose achievements aren't loaded yet (or that have none) fail the achievement check.
    /// </summary>
    public bool Matches(OwnedGame g)
    {
        if (Tags.Count == 0 && !UseHours && !UseAchievements) return false;

        if (Tags.Count > 0)
        {
            var has = g.Tags.Concat(g.CustomTags).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool ok = MatchAll ? Tags.All(has.Contains) : Tags.Any(has.Contains);
            if (!ok) return false;
        }

        if (UseHours)
        {
            double hours = g.PlaytimeMinutes / 60.0;
            if (MinHours is double lo && hours < lo) return false;
            if (MaxHours is double hi && hours > hi) return false;
        }

        if (UseAchievements)
        {
            if (g.AchievementsTotal is not > 0) return false;
            double pct = (g.AchievementsEarned ?? 0) * 100.0 / g.AchievementsTotal.Value;
            if (MinPercent is double lo && pct < lo) return false;
            if (MaxPercent is double hi && pct > hi) return false;
        }

        return true;
    }

    #endregion

    #region Helpers

    /// <summary>A copy, so the editor can change it without touching the saved rule until Save.</summary>
    public AutoTagRule Clone() => new()
    {
        Id = Id,
        Name = Name,
        Tags = Tags.ToList(),
        MatchAll = MatchAll,
        UseHours = UseHours,
        MinHours = MinHours,
        MaxHours = MaxHours,
        UseAchievements = UseAchievements,
        MinPercent = MinPercent,
        MaxPercent = MaxPercent
    };

    /// <summary>A short plain-English summary of the rule, shown when hovering over it.</summary>
    public string Describe()
    {
        var parts = new List<string>();
        if (Tags.Count > 0)
            parts.Add((MatchAll ? "has all of: " : "has any of: ") + string.Join(", ", Tags));
        if (UseHours)
            parts.Add($"played {MinHours?.ToString("0.#") ?? "0"} to {MaxHours?.ToString("0.#") ?? "any number of"} hours");
        if (UseAchievements)
            parts.Add($"achievements {MinPercent?.ToString("0.#") ?? "0"}% to {MaxPercent?.ToString("0.#") ?? "100"}%");
        return string.Join(" and ", parts);
    }

    #endregion
}