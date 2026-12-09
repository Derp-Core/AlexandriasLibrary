using System.Collections.Concurrent;

namespace LibraryOfAlexandria.Services;

/// <summary>
/// Stores the completion statuses users set by hand. A game with no entry here
/// uses its automatic status.
/// Data is kept in memory for now, so it is lost when the app restarts.
/// The database teammate can replace the dictionary with MongoDB calls
/// without changing Get, Set, or Clear.
/// </summary>
public class CompletionService
{
    #region Fields

    private readonly ConcurrentDictionary<string, string> _manual = new();

    #endregion

    #region Helpers

    /// <summary>Builds the dictionary key for one user and one game.</summary>
    private static string Key(string steamId, int appId) => $"{steamId}:{appId}";

    #endregion

    #region Public API

    /// <summary>Gets the status the user set by hand, or null if the game is automatic.</summary>
    public string? Get(string steamId, int appId) =>
        _manual.TryGetValue(Key(steamId, appId), out var status) ? status : null;

    /// <summary>Saves a status the user chose by hand.</summary>
    public void Set(string steamId, int appId, string status) =>
        _manual[Key(steamId, appId)] = status;

    /// <summary>Removes the manual status so the game goes back to automatic.</summary>
    public void Clear(string steamId, int appId) =>
        _manual.TryRemove(Key(steamId, appId), out _);

    /// <summary>Removes every status one user has saved. Used when the user deletes their account.</summary>
    public void ClearAll(string steamId)
    {
        var prefix = steamId + ":";
        foreach (var key in _manual.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _manual.TryRemove(key, out _);
    }
    #endregion
}