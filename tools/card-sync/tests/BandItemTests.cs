using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class BandItemTests
{
    private static readonly Catalog Game = ReadingTests.Cards with
    {
        BandItems = [.. Enumerable.Range(1, 5).SelectMany(band => Enumerable.Range(1, 5).Select(place => new BandItem(band * 100 + place, $"Item {band}{place}", band, place, 30)))]
    };

    private sealed class FakeGame : IPhone, IBandItemScreens
    {
        private static readonly ScreenLayout At = new(2664, 1200);
        private static readonly ScreenImage Frame = new(2664, 1200, new byte[2664 * 1200 * 4]);
        public int Band = 1, Taps, Wrong, MissedTaps;
        public int? NeverRead, ReadLate, Ready;
        public bool Lost;
        public ScreenImage Capture() => Frame;
        public bool IsGameInFront() => true;
        public void Swipe(int a, int b, int c, int d, int e) => Wrong++;
        public void Tap(int x, int y)
        {
            Taps++;
            var tab = Array.IndexOf(At.BandTabs, (x, y));
            if (tab < 0) Wrong++;
            else if (MissedTaps > 0) MissedTaps--;
            else Band = tab + 1;
        }
        public bool Shows(ScreenImage image, string header) => !Lost && header == "Band Upgrade";
        public IReadOnlyList<BandItemReading> BandItems(ScreenImage image, IReadOnlyList<BandItem> known)
        {
            var late = ReadLate;
            ReadLate = null;
            return [.. known.Where(item => item.Band == Band).Select(item => new BandItemReading(item, item.Id == NeverRead || item.Id == late ? null : item.Place + 10, item.Id == Ready))];
        }
    }

    private static (AccountResult, AccountBonuses, List<string>) Run(FakeGame game)
    {
        var (bonuses, log) = (new AccountBonuses(), new List<string>());
        return (new BandItemWalker(game, game, Game, _ => { }).Run(bonuses, () => false, log.Add), bonuses, log);
    }

    [Fact]
    public void ReadsEveryBandAndOnlyTapsTabs()
    {
        var game = new FakeGame();
        var (result, bonuses, log) = Run(game);
        Assert.Equal((true, 25, 13, 4, 0), (result.Finished, bonuses.BandItems.Count, bonuses.BandItems[403], game.Taps, game.Wrong));
        Assert.Empty(log);
    }

    [Fact]
    public void AMissedTapOrAnUnclearLevelIsTriedAgain()
    {
        var game = new FakeGame { MissedTaps = 2, ReadLate = 102 };
        Assert.Equal((25, 0), (Run(game).Item2.BandItems.Count, game.Wrong));
    }

    [Fact]
    public void AnUnreadLevelStaysEmptyAndIsReported()
    {
        var (_, bonuses, log) = Run(new FakeGame { NeverRead = 204 });
        Assert.Equal(24, bonuses.BandItems.Count);
        Assert.False(bonuses.BandItems.ContainsKey(204));
        Assert.Equal(["Item 24: level not read."], log);
    }

    [Fact]
    public void AnItemTheGameMarksIsReportedAndNotTapped()
    {
        var game = new FakeGame { Ready = 303 };
        var (_, bonuses, log) = Run(game);
        Assert.Equal([303], bonuses.ReadyBandItems);
        Assert.Equal(["Can be upgraded: Item 33."], log);
        Assert.Equal((4, 0), (game.Taps, game.Wrong));
    }

    [Theory]
    [InlineData(1625, 1155, true)]
    [InlineData(1500, 1155, false)]
    public void ARedMarkAtTheButtonsCornerIsSeen(int x, int y, bool seen)
    {
        var pixels = new byte[2560 * 1600 * 4];
        for (var dy = -26; dy <= 26; dy++)
        {
            for (var dx = -26; dx <= 26; dx++)
            {
                if (dx * dx + dy * dy <= 26 * 26) (pixels[((y + dy) * 2560 + x + dx) * 4], pixels[((y + dy) * 2560 + x + dx) * 4 + 1], pixels[((y + dy) * 2560 + x + dx) * 4 + 2]) = (70, 45, 215);
            }
        }

        Assert.Equal(seen, new ScreenLayout(2560, 1600).HasEnhanceBadge(new(2560, 1600, pixels), (1480, 1232)));
    }

    [Fact]
    public void AnotherScreenIsNeverTapped()
    {
        var game = new FakeGame { Lost = true };
        Assert.Empty(Run(game).Item2.BandItems);
        Assert.Equal(0, game.Taps);
    }
}
