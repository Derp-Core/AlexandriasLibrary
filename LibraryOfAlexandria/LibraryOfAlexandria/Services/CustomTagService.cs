using System.Collections.Concurrent;
using System.Text.Json;

using LibraryOfAlexandria.Models;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Stores the personal tags each user adds to their own games. They are kept apart from the
/// Steam community tags, which are never changed.
/// Tags are saved to App_Data/custom-tags.json, and auto tag rules to App_Data/auto-tag-rules.json,
/// so they survive restarts.
/// The database teammate can replace the dictionary and the file with MongoDB calls
/// without changing Get, Add, or Remove.
/// </summary>
public class CustomTagService
{
    #region Fields

    /// <summary>The longest tag allowed, so a tag can't break the layout.</summary>
    public const int MaxLength = 30;

    private readonly ConcurrentDictionary<string, List<string>> _tags = new();

    /// <summary>Where the tags are saved, in the project folder. Add App_Data/ to .gitignore.</summary>
    private static readonly string FilePath =
        Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "custom-tags.json");

    /// <summary>Stops two saves from writing the file at the same time.</summary>
    private static readonly object _saveLock = new();

    /// <summary>The user's auto tag rules, by Steam ID.</summary>
    private readonly ConcurrentDictionary<string, List<AutoTagRule>> _rules = new();

    /// <summary>Where the auto tag rules are saved.</summary>
    private static readonly string RulesPath =
        Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "auto-tag-rules.json");

    #endregion

    #region Saving

    /// <summary>Reads the saved tags from disk. A missing or damaged file just means no tags yet.</summary>
    public CustomTagService()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(FilePath));
                if (saved is not null)
                    foreach (var (key, list) in saved) _tags[key] = list;
            }
        }
        catch { /* start fresh if the file can't be read */ }

        try
        {
            if (File.Exists(RulesPath))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<string, List<AutoTagRule>>>(File.ReadAllText(RulesPath));
                if (saved is not null)
                    foreach (var (key, list) in saved) _rules[key] = list;
            }
        }
        catch { /* start fresh if the file can't be read */ }
    }

    /// <summary>Writes every tag to disk. Called after each change, since changes are rare and small.</summary>
    private void Save()
    {
        lock (_saveLock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var snapshot = _tags.ToDictionary(k => k.Key, k => { lock (k.Value) return k.Value.ToList(); });
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(snapshot));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch { /* saving is a bonus; the app still works without it */ }
        }
    }

    #endregion

    #region Helpers

    /// <summary>Builds the dictionary key for one user and one game.</summary>
    private static string Key(string steamId, int appId) => $"{steamId}:{appId}";

    /// <summary>Trims a tag, collapses extra spaces, and cuts it to the maximum length.</summary>
    public static string Clean(string tag)
    {
        var cleaned = string.Join(' ', tag.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return cleaned.Length > MaxLength ? cleaned[..MaxLength].TrimEnd() : cleaned;
    }

    #endregion

    #region Public API

    /// <summary>Gets a copy of the user's tags for one game (empty if none).</summary>
    public List<string> Get(string steamId, int appId)
    {
        if (!_tags.TryGetValue(Key(steamId, appId), out var list)) return new List<string>();
        lock (list) return list.ToList();
    }

    /// <summary>Adds a tag to a game. Does nothing if the game already has it (ignoring case).</summary>
    public void Add(string steamId, int appId, string tag)
    {
        tag = Clean(tag);
        if (tag == "") return;

        var list = _tags.GetOrAdd(Key(steamId, appId), _ => new List<string>());
        lock (list)
        {
            if (!list.Any(t => t.Equals(tag, StringComparison.OrdinalIgnoreCase)))
                list.Add(tag);
        }
        Save();
    }

    /// <summary>Removes a tag from a game.</summary>
    public void Remove(string steamId, int appId, string tag)
    {
        if (!_tags.TryGetValue(Key(steamId, appId), out var list)) return;
        lock (list) list.RemoveAll(t => t.Equals(tag, StringComparison.OrdinalIgnoreCase));
        Save();
    }

    #endregion

    #region Auto tag rules

    /// <summary>Writes every rule to disk.</summary>
    private void SaveRules()
    {
        lock (_saveLock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RulesPath)!);
                var snapshot = _rules.ToDictionary(k => k.Key, k => { lock (k.Value) return k.Value.ToList(); });
                var temp = RulesPath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(snapshot));
                File.Move(temp, RulesPath, overwrite: true);
            }
            catch { /* saving is a bonus; the app still works without it */ }
        }
    }

    /// <summary>Gets copies of the user's auto tag rules (empty if none).</summary>
    public List<AutoTagRule> GetRules(string steamId)
    {
        if (!_rules.TryGetValue(steamId, out var list)) return new List<AutoTagRule>();
        lock (list) return list.Select(r => r.Clone()).ToList();
    }

    /// <summary>Saves a rule: replaces the one with the same ID, or adds it if it is new.</summary>
    public void SaveRule(string steamId, AutoTagRule rule)
    {
        var list = _rules.GetOrAdd(steamId, _ => new List<AutoTagRule>());
        lock (list)
        {
            var copy = rule.Clone();
            var i = list.FindIndex(r => r.Id == copy.Id);
            if (i >= 0) list[i] = copy; else list.Add(copy);
        }
        SaveRules();
    }

    /// <summary>Deletes a rule. The tag it gave out disappears from every game.</summary>
    public void DeleteRule(string steamId, string ruleId)
    {
        if (!_rules.TryGetValue(steamId, out var list)) return;
        lock (list) list.RemoveAll(r => r.Id == ruleId);
        SaveRules();
    }

    #endregion

    #region Account deletion

    /// <summary>
    /// Removes every hand-made tag and every auto tag rule that belongs to one user.
    /// Used when the user deletes their account.
    /// </summary>
    public void DeleteAll(string steamId)
    {
        var prefix = steamId + ":";
        foreach (var key in _tags.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _tags.TryRemove(key, out _);
        _rules.TryRemove(steamId, out _);

        Save();
        SaveRules();
    }

    #endregion
}