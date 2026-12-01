namespace LibraryOfAlexandria.Models;

/// <summary>
/// One block of PC requirements (minimum or recommended) for a game.
/// Fields are kept as text because Steam stores them as free text.
/// </summary>
public class RequirementSet
{
    #region Text fields

    /// <summary>Operating system line, or null if not listed.</summary>
    public string? Os { get; set; }

    /// <summary>CPU line, or null if not listed.</summary>
    public string? Processor { get; set; }

    /// <summary>Memory line, such as "8 GB RAM", or null if not listed.</summary>
    public string? Memory { get; set; }

    /// <summary>GPU line, or null if not listed.</summary>
    public string? Graphics { get; set; }

    /// <summary>Storage line, such as "50 GB available space", or null if not listed.</summary>
    public string? Storage { get; set; }

    /// <summary>The whole block as plain text, for display when parsing misses something.</summary>
    public string RawText { get; set; } = "";

    #endregion

    #region Parsed numbers

    /// <summary>Required RAM in GB, or null if it couldn't be parsed.</summary>
    public double? RamGb { get; set; }

    /// <summary>Required storage in GB, or null if it couldn't be parsed.</summary>
    public double? StorageGb { get; set; }

    #endregion
}

/// <summary>
/// The minimum and recommended requirements for a game.
/// </summary>
public class GameRequirements
{
    /// <summary>Minimum requirements, or null if Steam lists none.</summary>
    public RequirementSet? Minimum { get; set; }

    /// <summary>Recommended requirements, or null if Steam lists none.</summary>
    public RequirementSet? Recommended { get; set; }
}