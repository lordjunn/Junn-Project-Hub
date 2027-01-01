using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class AccountAndRecorderTests
{
    private static readonly Catalog Band = new([], [], [], [], [])
    {
        Characters = [new(1, "Aoi Tanaka"), new(2, "Hina Mori"), new(3, "Velvet / Rei Kudo"), new(4, "Sāya Abe"), new(5, "Mio Hara")],
        Bonds = [.. from a in Enumerable.Range(1, 5) from b in Enumerable.Range(1, 5) where a < b select new Bond(a * 100 + b, a, b)]
    };

    /// <summary>A pretend game: character pages in a loop, a bond page per character, and a page per pair.</summary>
    private sealed class FakeGame : IPhone, IAccountScreens
    {
        private readonly int[] _order = [2, 4, 1, 5, 3];
        private int _at;
        private int? _partner;
        private string _screen = AccountWalker.DetailsHeader;
        public int PairsOpened, Forbidden;
        public bool SwapHeads;
        private static readonly ScreenImage Frame = new(2664, 1200, new byte[2664 * 1200 * 4]);
        private static readonly ScreenLayout At = new(2664, 1200);
        private int Self => _order[_at];
        private static string Name(int id) => Band.Characters.First(c => c.Id == id).Name.Split(' ', '/')[0];
        public ScreenImage Capture() => Frame;
        public bool IsGameInFront() => true;
        public void Swipe(int a, int b, int c, int d, int e) => Forbidden++;
        public void Tap(int x, int y)
        {
            var heads = At.BondHeads;
            if (_screen == AccountWalker.DetailsHeader && (x, y) == At.NextCharacter) _at = (_at + 1) % 5;
            else if (_screen == AccountWalker.DetailsHeader && (x, y) == At.BondsButton) _screen = AccountWalker.BondsHeader;
            else if (_screen == AccountWalker.BondsHeader && (x, y) == At.Back) _screen = AccountWalker.DetailsHeader;
            else if (_screen == AccountWalker.BondsHeader && Array.IndexOf(heads, (x, y)) is >= 0 and var head)
            {
                var partners = Enumerable.Range(1, 5).Where(id => id != Self).ToArray();
                if (SwapHeads) Array.Reverse(partners);
                _partner = partners[head];
                _screen = "pair";
                PairsOpened++;
            }
            else if (_screen == "pair" && (x, y) == At.BondOk) _screen = AccountWalker.BondsHeader;
            else Forbidden++;
        }
        public bool Shows(ScreenImage image, string header) => _screen == header;
        public string CharacterName(ScreenImage image) => Band.Characters.First(c => c.Id == Self).Name;
        public int? CharacterRank(ScreenImage image) => Self + 10;
        public BondPage? Bond(ScreenImage image) => _screen != "pair" ? null : new($"{Name(Self)} & {Name(_partner!.Value)}", Math.Min(Self, _partner.Value) * 5 + Math.Max(Self, _partner.Value), null, null);
    }

    private static (AccountResult, AccountBonuses) Run(FakeGame game, bool bonds)
    {
        var bonuses = new AccountBonuses();
        return (new AccountWalker(game, game, Band, _ => { }).Run(bonds, bonuses, () => false, _ => { }), bonuses);
    }

    [Fact]
    public void RanksOnlyNeverOpensBonds()
    {
        var game = new FakeGame();
        var (result, bonuses) = Run(game, false);
        Assert.True(result.Finished);
        Assert.Equal(5, bonuses.CharacterRanks.Count);
        Assert.Equal(14, bonuses.CharacterRanks[4]);
        Assert.Equal((0, 0), (game.PairsOpened, game.Forbidden));
    }

    [Fact]
    public void EachBondIsOpenedOnce()
    {
        var game = new FakeGame();
        var (result, bonuses) = Run(game, true);
        Assert.True(result.Finished);
        Assert.Equal((10, 0), (game.PairsOpened, game.Forbidden));
        Assert.Equal(Band.Bonds.ToDictionary(bond => bond.Id, bond => bond.First * 5 + bond.Second), bonuses.BondRanks);
    }

    [Fact]
    public void AChangedHeadOrderStillGivesTheRightPairs()
    {
        var (_, bonuses) = Run(new FakeGame { SwapHeads = true }, true);
        Assert.All(bonuses.BondRanks, pair => Assert.Equal(pair.Key / 100 * 5 + pair.Key % 100, pair.Value));
    }

    [Theory]
    [InlineData("Aoi & Saya", 4)]
    [InlineData("Velvet & Aoi", 3)]
    [InlineData("Aoi & Rei", 3)]
    [InlineData("Aoi & Zzz", null)]
    [InlineData("Hina & Mio", null)]
    public void BondTitlesNameThePartner(string title, int? partner) =>
        Assert.Equal(partner, AccountWalker.FindPartner(title, Band.Characters[0], Band.Bonds.Where(bond => bond.First == 1).ToArray(), Band.Characters)?.Id);

    private sealed class FakeRecording(Func<bool> ended) : IRecording
    {
        public bool HasEnded => ended();
        public bool Finish(string path) => true;
    }

    [Fact]
    public void LongRecordingsAreSplitBeforeAndroidsLimit()
    {
        var now = TimeSpan.Zero;
        var recorder = new PartRecorder(() => new FakeRecording(() => false), () => now, "x", "members", _ => { });
        recorder.Start();
        for (var card = 0; card < 100; card++)
        {
            now += TimeSpan.FromSeconds(4);
            recorder.KeepGoing();
        }

        recorder.Finish();
        Assert.Equal(["members-01.mp4", "members-02.mp4", "members-03.mp4"], recorder.Saved.Select(Path.GetFileName));
        Assert.Empty(recorder.Incomplete);
        Assert.True(PartRecorder.PartLength < TimeSpan.FromSeconds(170));
    }

    [Fact]
    public void ARecordingThatEndedEarlyIsReportedNotSaved()
    {
        var ended = false;
        var messages = new List<string>();
        var recorder = new PartRecorder(() => new FakeRecording(() => ended), () => TimeSpan.Zero, "x", "members", messages.Add);
        recorder.Start();
        ended = true;
        recorder.Finish();
        Assert.Empty(recorder.Saved);
        Assert.Equal("members-01-incomplete.mp4", Path.GetFileName(Assert.Single(recorder.Incomplete)));
        Assert.Contains("incomplete", Assert.Single(messages));
    }
}
