namespace LibraryOfAlexandria.Models;

/// <summary>
/// The completion statuses a game can have. Not started, Not currently playing and
/// One-hundred percented are assigned automatically; all of them can be set by hand.
/// "Playing" is only ever set by hand, to mean the game is installed.
/// </summary>
public static class CompletionStatuses
{
    #region Names

    public const string NotStarted = "Not started";
    public const string NotCurrentlyPlaying = "Not currently playing";
    public const string Playing = "Playing";
    public const string Completed = "Completed";
    public const string Hundred = "One-hundred percented";
    public const string Dropped = "Dropped";
    public const string OnHold = "On hold";

    #endregion

    #region Lists

    /// <summary>Every status, in the order shown in dropdowns.</summary>
    public static readonly string[] All =
    {
        NotStarted, NotCurrentlyPlaying, Playing, Completed, Hundred, Dropped, OnHold
    };

    #endregion

    #region Helpers

    /// <summary>Returns the CSS class used to color a status badge.</summary>
    public static string CssClass(string status) => status switch
    {
        Hundred => "s-hundred",
        Completed => "s-completed",
        Playing => "s-playing",
        NotCurrentlyPlaying => "s-idle",
        Dropped => "s-dropped",
        OnHold => "s-hold",
        _ => "s-none"
    };

    #endregion
}