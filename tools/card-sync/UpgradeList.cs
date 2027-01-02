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
        var names = catalog.BandItems.Where(item => ready.Contains(item.Id)).Select(item => item.Name).ToArray();
        return names.Length == 0 ? [] : [new(Part.BandItems, $"{names.Length} band item{(names.Length == 1 ? "" : "s")} can be upgraded", string.Join(", ", names), true)];
    }
}
