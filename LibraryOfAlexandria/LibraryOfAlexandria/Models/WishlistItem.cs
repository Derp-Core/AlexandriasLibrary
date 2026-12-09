namespace LibraryOfAlexandria.Models;

/// <summary>
/// One game on a user's Steam wishlist, with its current store price.
/// </summary>
public class WishlistItem
{
    #region Steam Data

    /// <summary>The Steam app ID for this game.</summary>
    public int AppId { get; set; }

    /// <summary>The game's name. Falls back to "App 123" if the store didn't return one.</summary>
    public string Name { get; set; } = "";

    /// <summary>Position on the user's wishlist. Lower is higher up. 0 means unknown.</summary>
    public int Priority { get; set; }

    /// <summary>When the user added the game, or null if unknown.</summary>
    public DateTime? DateAdded { get; set; }

    #endregion

    #region Price

    /// <summary>Percent off right now. 0 means not on sale.</summary>
    public int DiscountPercent { get; set; }

    /// <summary>The price right now as the store shows it (for example "$9.99"), or null if there is no price yet.</summary>
    public string? CurrentPrice { get; set; }

    /// <summary>The price before the discount, as the store shows it. Only useful when on sale.</summary>
    public string? OriginalPrice { get; set; }

    /// <summary>True for free games.</summary>
    public bool IsFree { get; set; }

    /// <summary>True when the game is discounted right now.</summary>
    public bool OnSale => DiscountPercent > 0;

    #endregion

    #region Links

    /// <summary>URL of the game's header image on Steam's CDN.</summary>
    public string HeaderUrl => $"https://cdn.cloudflare.steamstatic.com/steam/apps/{AppId}/header.jpg";

    /// <summary>Link to the game's Steam store page. Clicking a sale opens this.</summary>
    public string StoreUrl => $"https://store.steampowered.com/app/{AppId}";

    #endregion
}