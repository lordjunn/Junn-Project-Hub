using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class UpgradeListTests
{
    private static CardReading Member(int id, params Upgrade[] upgrades) => new() { Kind = CardKind.Member, Index = id, CardId = id, Upgrades = upgrades };

    [Fact]
    public void KeepsSureAwakeningsApartFromGeneralPieces()
    {
        var lines = UpgradeList.Cards(Part.Members, [Member(1, Upgrade.Awaken), Member(2, Upgrade.GeneralPieces, Upgrade.Level), Member(3)], ReadingTests.Cards);
        Assert.Equal(3, lines.Count);
        Assert.Equal(new(Part.Members, "1 can be awakened", "Morning Encore (Aoi Tanaka)", true), lines[0]);
        Assert.Equal(("1 can be levelled up", true), (lines[1].Words, lines[1].Sure));
        Assert.Equal(("Morning Encore (Hina Mori)", false), (lines[2].Names, lines[2].Sure));
        Assert.Contains("general pieces alone could explain it", lines[2].Words);
    }

    [Fact]
    public void NamesACardByItsPlaceWhenItWasNotRecognised() =>
        Assert.Equal("card 5", Assert.Single(UpgradeList.Cards(Part.Snapshots, [new() { Kind = CardKind.Snapshot, Index = 4, Upgrades = [Upgrade.LimitBreak] }], ReadingTests.Cards)).Names);

    [Fact]
    public void ListsBandItemsToo()
    {
        Assert.Equal(new(Part.BandItems, "2 band items can be upgraded", "Aoi's Triangle, Mio's Kazoo", true), Assert.Single(UpgradeList.BandItems(new HashSet<int> { 21, 11 }, ReadingTests.Cards)));
        Assert.Equal("1 band item can be upgraded", Assert.Single(UpgradeList.BandItems(new HashSet<int> { 12 }, ReadingTests.Cards)).Words);
        Assert.Empty(UpgradeList.BandItems(new HashSet<int>(), ReadingTests.Cards));
    }

    /// <summary>Items 11 and 12 are the first band's, and 21 is the second's only one.</summary>
    [Theory]
    [InlineData(new[] { 11, 12, 21 }, "3 band items can be upgraded", "First Band, Second Band")]
    [InlineData(new[] { 11, 12 }, "2 band items can be upgraded", "First Band")]
    [InlineData(new[] { 12, 21 }, "2 band items can be upgraded", "Hina's Kazoo, Second Band")]
    [InlineData(new[] { 11 }, "1 band item can be upgraded", "Aoi's Triangle")]
    public void AWholeBandIsNamedOnceAndAPartlyReadyOneItemByItem(int[] ready, string words, string names)
    {
        var catalog = ReadingTests.Cards with { Bands = [new(2, "Second Band"), new(1, "First Band")] };
        Assert.Equal(new(Part.BandItems, words, names, true), Assert.Single(UpgradeList.BandItems(ready.ToHashSet(), catalog)));
    }

    [Fact]
    public void ANewReadingReplacesOnlyItsOwnLines()
    {
        var board = new RunBoard();
        ReadyLine members = new(Part.Members, "1 can be awakened", "A", true), items = new(Part.BandItems, "1 band item can be upgraded", "B", true);
        board.Ready(Part.BandItems, [items]);
        board.Ready(Part.Members, [members]);
        board.Ready(Part.Members, []);
        Assert.Equal([items], board.State.Ready);
    }
}
