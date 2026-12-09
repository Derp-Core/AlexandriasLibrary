using System.Text.RegularExpressions;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Tells whether a Steam game is on Archipelago's supported-games list.
/// Archipelago has no web API and its list isn't keyed by Steam app ID, so games are matched by
/// name. A few games can be missed (or matched wrongly) because the two sides spell titles
/// differently. Fix those by editing <see cref="Aliases"/> or <see cref="Ignored"/> below.
/// </summary>
public class ArchipelagoService
{
    #region Data

    /// <summary>
    /// The games listed at https://archipelago.gg/games (81 games, copied on 2026-12-03).
    /// Update this list when Archipelago adds games.
    /// </summary>
    private static readonly string[] SupportedGames =
    {
        "Adventure", "APQuest", "Aquaria", "Blasphemous", "Bomb Rush Cyberfunk", "Bumper Stickers",
        "Castlevania - Circle of the Moon", "Castlevania 64", "Celeste (Open World)", "Celeste 64",
        "ChecksFinder", "Choo-Choo Charles", "Civilization VI", "Dark Souls III", "DLCQuest",
        "DOOM 1993", "DOOM II", "EarthBound", "Factorio", "Faxanadu", "Final Fantasy",
        "Final Fantasy Mystic Quest", "Gauntlet Legends", "A Hat in Time", "Heretic", "Hollow Knight",
        "Hylics 2", "Inscryption", "Jak and Daxter: The Precursor Legacy", "Kingdom Hearts",
        "Kingdom Hearts 2", "Kirby's Dream Land 3", "Landstalker - The Treasures of King Nole",
        "The Legend of Zelda", "Lingo", "A Link to the Past", "Links Awakening DX",
        "Lufia II Ancient Cave", "Mario & Luigi Superstar Saga", "Mega Man 2", "Mega Man 3",
        "MegaMan Battle Network 3", "Meritous", "The Messenger", "Muse Dash", "Noita",
        "Ocarina of Time", "Old School Runescape", "Overcooked! 2", "Paint", "Pokemon Emerald",
        "Pokemon Red and Blue", "Raft", "Risk of Rain 2", "Satisfactory", "Saving Princess",
        "Secret of Evermore", "shapez", "Shivers", "A Short Hike", "SMZ3", "Sonic Adventure 2 Battle",
        "Starcraft 2", "Stardew Valley", "Subnautica", "Super Mario 64", "Super Mario Land 2",
        "Super Mario World", "Super Metroid", "Terraria", "Timespinner", "TUNIC", "Undertale",
        "VVVVVV", "Wargroove", "The Wind Waker", "The Witness", "Yacht Dice", "Yoshi's Island",
        "Yu-Gi-Oh! 2006", "Zillion"
    };

    /// <summary>
    /// Archipelago entries that are never matched, because their name is generic or they are
    /// console games, so a same-named Steam game is almost certainly a different game.
    /// </summary>
    private static readonly HashSet<string> Ignored = new()
    {
        "Adventure", "Paint", "Final Fantasy"
    };

    /// <summary>
    /// Steam names that differ from Archipelago's. The key is the Steam name in simplified form
    /// (lower case, letters and digits only); the value is the Archipelago name.
    /// </summary>
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["ultimatedoom"] = "DOOM 1993",
        ["sonicadventure2"] = "Sonic Adventure 2 Battle"
    };

    /// <summary>Words Steam adds to a title that Archipelago leaves out.</summary>
    private static readonly string[] EditionWords =
    {
        "game of the year edition", "goty edition", "goty", "deluxe edition", "definitive edition",
        "complete edition", "special edition", "ultimate edition", "gold edition",
        "enhanced edition", "director's cut", "remastered"
    };

    /// <summary>Simplified name to Archipelago name, built once at startup.</summary>
    private readonly Dictionary<string, string> _byKey = new();

    /// <summary>Simplified forms of <see cref="Ignored"/>, so generic names never even count as "maybe".</summary>
    private readonly HashSet<string> _ignoredKeys = new();

    /// <summary>The three answers <see cref="Lookup"/> can give.</summary>
    public const string Supported = "supported", Maybe = "maybe", None = "none";

    #endregion

    #region Constructor

    /// <summary>Builds the lookup table from the supported-games list.</summary>
    public ArchipelagoService()
    {
        foreach (var game in SupportedGames.Where(g => !Ignored.Contains(g)))
            _byKey[Normalize(game)] = game;

        foreach (var game in Ignored) _ignoredKeys.Add(Normalize(game));
    }

    #endregion

    #region Public API

    /// <summary>
    /// Finds the Archipelago entry for a Steam game name.
    /// </summary>
    /// <param name="steamName">The game's name as Steam lists it.</param>
    /// <returns>The Archipelago name, or null if the game isn't on the list.</returns>
    public string? Match(string steamName)
    {
        var key = Normalize(steamName);
        if (_byKey.TryGetValue(key, out var hit)) return hit;
        return Aliases.TryGetValue(key, out var alias) ? alias : null;
    }

    /// <summary>
    /// Like <see cref="Match"/>, but also reports near misses. "Maybe" means the names are close
    /// (one contains the other, or only a letter or two differ) but not close enough to be sure.
    /// </summary>
    /// <param name="steamName">The game's name as Steam lists it.</param>
    /// <returns>
    /// Kind is "supported", "maybe" or "none". Name is the Archipelago name for the first two,
    /// and null for "none".
    /// </returns>
    public (string Kind, string? Name) Lookup(string steamName)
    {
        var exact = Match(steamName);
        if (exact is not null) return (Supported, exact);

        var key = Normalize(steamName);
        if (key.Length < 5 || _ignoredKeys.Contains(key)) return (None, null);

        string? best = null;
        int bestScore = int.MaxValue;

        foreach (var (candidate, name) in _byKey)
        {
            int score;
            if (candidate.Length >= 5 && (candidate.Contains(key) || key.Contains(candidate)))
            {
                score = Math.Abs(candidate.Length - key.Length);   // one name sits inside the other
            }
            else
            {
                int longer = Math.Max(candidate.Length, key.Length);
                if (longer < 6) continue;
                score = Distance(candidate, key);
                if (score > Math.Max(2, longer / 5)) continue;     // too different
            }

            if (score < bestScore) { bestScore = score; best = name; }
        }

        return best is null ? (None, null) : (Maybe, best);
    }

    #endregion

    #region Helpers

    /// <summary>The number of single-letter edits needed to turn one string into the other.</summary>
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }

    /// <summary>
    /// Reduces a title to lower-case letters and digits so small spelling differences
    /// (trademark signs, punctuation, "The", edition names) don't stop a match.
    /// </summary>
    private static string Normalize(string name)
    {
        var s = name.ToLowerInvariant()
            .Replace('’', '\'')
            .Replace("™", "").Replace("®", "").Replace("©", "")
            .Replace("&", " and ")
            .Replace("sid meier's", "");

        foreach (var word in EditionWords) s = s.Replace(word, " ");

        s = Regex.Replace(s, @"[\(\[].*?[\)\]]", " ");     // drop anything in brackets
        s = Regex.Replace(s.Trim(), @"^(the|a)\s+", "");   // drop a leading "the" or "a"
        return Regex.Replace(s, "[^a-z0-9]", "");          // keep only letters and digits
    }

    #endregion
}