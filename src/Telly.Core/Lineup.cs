namespace Telly;

/// <summary>
/// The channels of each category as the viewer arranged them in "Mes chaînes": hidden and unavailable ones
/// left out, the custom order first, then by number. Favoris keeps the order the viewer chose.
/// </summary>
public static class Lineup
{
    /// <summary>The channels shown in a category.</summary>
    public static List<Channel> For(IEnumerable<Channel> all, string cat) => cat == Categories.Fav
        ? Favorites.Ids.Select(id => all.FirstOrDefault(c => c.Id == id)).OfType<Channel>().Where(c => !c.Unavailable).ToList()
        : Arrange(cat, all.Where(c => (c.Category ?? Categories.Tnt) == cat && !Prefs.Current.Hidden.Contains(c.Id) && !c.Unavailable));

    /// <summary>Custom order of the category first (Réglages › Mes chaînes), then channel numbers.</summary>
    public static List<Channel> Arrange(string cat, IEnumerable<Channel> items)
    {
        var order = Prefs.Current.Order.TryGetValue(cat, out var o) ? o : [];
        return [.. items.OrderBy(c => { var i = order.IndexOf(c.Id); return i < 0 ? int.MaxValue : i; }).ThenBy(c => c.Number)];
    }

    /// <summary>
    /// "Retour à la télé" from the Radio screen: the last TV channel watched, never a radio (Telly may have
    /// opened straight on a radio, and going "back" to it would trap the viewer on the Radio screen).
    /// </summary>
    public static Channel? TvToReturnTo(IEnumerable<Channel> all, string? lastTvId)
    {
        var tv = all.Where(c => c.Kind == "tv" && !c.Unavailable).ToList();
        return tv.FirstOrDefault(c => c.Id == lastTvId) ?? tv.OrderBy(c => c.Number).FirstOrDefault();
    }

    /// <summary>The categories to show: Favoris always (it explains how to add some), the others when not empty.</summary>
    public static IEnumerable<string> Visible(IEnumerable<Channel> all) =>
        Categories.All.Where(k => k == Categories.Fav || For(all, k).Count > 0);
}
