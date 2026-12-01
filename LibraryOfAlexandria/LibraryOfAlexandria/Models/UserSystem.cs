namespace LibraryOfAlexandria.Models;

/// <summary>
/// The user's PC specs. Some are detected by the browser, and every one can be edited by hand.
/// </summary>
public class UserSystem
{
    #region Detected by the browser

    /// <summary>Logical CPU threads. This is not the CPU model.</summary>
    public int Cores { get; set; }

    /// <summary>Browser-reported RAM in GB. Capped at 8 and Chromium-only, so only a starting guess.</summary>
    public double DeviceMemory { get; set; }

    /// <summary>GPU name reported by WebGL, or "Unknown".</summary>
    public string Gpu { get; set; } = "Unknown";

    #endregion

    #region Entered by the user

    /// <summary>Installed RAM in GB. Prefilled from DeviceMemory, then confirmed by the user.</summary>
    public double RamGb { get; set; }

    /// <summary>Free disk space in GB. Browsers can't read this, so it is always typed in.</summary>
    public double FreeStorageGb { get; set; }

    #endregion
}