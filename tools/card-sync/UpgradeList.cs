namespace JunnCardSync;

/// <summary>Puts into words what the game marks as ready. Card Sync never presses these buttons itself.</summary>
internal static class UpgradeList
{
    private static readonly (Upgrade Upgrade, string Words)[] Kinds =
        [(Upgrade.Awaken, "can be awakened"), (Upgrade.LimitBreak, "can be limit broken"), (Upgrade.Level, "can be levelled up"), (Upgrade.GeneralPieces, "marked, but your general pieces alone could explain it, so check in the game")];

    public static IReadOnlyList<ReadyLine> Cards(Part part, IReadOnlyList<CardReading> readings, Catalog catalog)
    {
        string Name(CardReading reading) => reading.CardId is { } id && catalog.Find(reading.Kind, id) is { } card ? $"{card.Title} ({card.Name})" : $"card {reading.Index + 1}";
        return [.. Kinds.Select(kind => (kind, ready: readings.Where(reading => reading.Upgrades.Contains(kind.Upgrade)).ToArray())).Where(group => group.ready.Length > 0)
            .Select(group => new ReadyLine(part, $"{group.ready.Length} {group.kind.Words}", string.Join(", ", group.ready.Select(Name)), group.kind.Upgrade != Upgrade.GeneralPieces))];
    }

    public static IReadOnlyList<ReadyLine> BandItems(IReadOnlySet<int> ready, Catalog catalog)
    {
        var count = catalog.BandItems.Count(item => ready.Contains(item.Id));
        return count == 0 ? [] : [new(Part.BandItems, $"{count} band item{(count == 1 ? "" : "s")} can be upgraded", BandItemNames(ready, catalog), true)];
    }

    /// <summary>A band's items are usually ready together, so a whole band is named once. The items are named when only some are ready.</summary>
    public static string BandItemNames(IReadOnlySet<int> ready, Catalog catalog) =>
        string.Join(", ", catalog.BandItems.GroupBy(item => item.Band).SelectMany(band =>
            band.All(item => ready.Contains(item.Id)) && catalog.Bands.FirstOrDefault(known => known.Id == band.Key) is { } whole
                ? [whole.Name] : band.Where(item => ready.Contains(item.Id)).Select(item => item.Name)));
}
