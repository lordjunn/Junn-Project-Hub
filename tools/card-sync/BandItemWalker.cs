namespace JunnCardSync;

/// <summary>One column of the Band Upgrade screen. Ready means its button has the game's red "!".</summary>
internal sealed record BandItemReading(BandItem Item, int? Level, bool Ready = false);

internal interface IBandItemScreens
{
    bool Shows(ScreenImage image, string header);
    /// <summary>The items of the band that is showing. A level is null when it was not clearly readable.</summary>
    IReadOnlyList<BandItemReading> BandItems(ScreenImage image, IReadOnlyList<BandItem> known);
}

/// <summary>
/// Goes through the band tabs on the Band Upgrade screen, where every item shows its name and level. It taps only the
/// tabs at the left, and never the Lv. Enhance buttons.
/// </summary>
internal sealed class BandItemWalker(IPhone phone, IBandItemScreens screens, Catalog catalog, Action<TimeSpan> wait)
{
    public const string Header = "Band Upgrade";
    private const int Looks = 4;
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1.8);

    public AccountResult Run(AccountBonuses bonuses, Func<bool> stop, Action<string> log)
    {
        bonuses.ReadyBandItems.Clear();
        foreach (var (band, tab) in catalog.BandItems.GroupBy(item => item.Band).OrderBy(group => group.Key).Select((group, tab) => (group.ToArray(), tab)))
        {
            if (stop())
            {
                return new(false, "Stopped.");
            }

            var found = new Dictionary<int, int>();
            for (var look = 0; look < Looks && found.Count < band.Length; look++)
            {
                if (!phone.IsGameInFront() || phone.Capture() is not { } image || !screens.Shows(image, Header))
                {
                    wait(Settle);
                    continue;
                }

                var tabs = new ScreenLayout(image.Width, image.Height).BandTabs;
                if (tab >= tabs.Length)
                {
                    return new(false, "There are more bands than this version knows.");
                }

                // A page that shows another band means its tab still has to be tapped.
                var read = screens.BandItems(image, catalog.BandItems);
                if (!read.Any(row => band.Contains(row.Item)))
                {
                    phone.Tap(tabs[tab].X, tabs[tab].Y);
                    wait(Settle);
                    image = phone.Capture();
                    read = screens.Shows(image, Header) ? screens.BandItems(image, catalog.BandItems) : [];
                }

                foreach (var (item, level, ready) in read.Where(row => band.Contains(row.Item)))
                {
                    if (ready)
                    {
                        bonuses.ReadyBandItems.Add(item.Id);
                    }

                    if (level is { } value)
                    {
                        found[item.Id] = value;
                    }
                }
            }

            foreach (var item in band)
            {
                if (found.TryGetValue(item.Id, out var level))
                {
                    bonuses.BandItems[item.Id] = level;
                }
                else
                {
                    log($"{item.Name}: level not read.");
                }
            }
        }

        if (bonuses.ReadyBandItems.Count > 0)
        {
            log($"Can be upgraded: {string.Join(", ", catalog.BandItems.Where(item => bonuses.ReadyBandItems.Contains(item.Id)).Select(item => item.Name))}.");
        }

        return new(true, $"Done: {bonuses.BandItems.Count} of {catalog.BandItems.Count} band items.");
    }
}
