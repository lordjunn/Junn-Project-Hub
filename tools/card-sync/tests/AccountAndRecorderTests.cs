using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class AccountAndRecorderTests
{
    private static readonly string[] Names = ["Aoi Tanaka", "Hina Mori", "Velvet / Rei Kudo", "Sāya Abe", "Mio Hara"];

    // Five invented bands of five. Later bands reuse the names with a band letter in front.
    private static readonly Catalog Game = new([], [], [], [], [])
    {
        Characters = [.. from band in Enumerable.Range(0, 5) from n in Enumerable.Range(1, 5) select new Character(band * 5 + n, band == 0 ? Names[n - 1] : $"{"QWXZ"[band - 1]}{band}{Names[n - 1]}")],
        Bonds = [.. from band in Enumerable.Range(0, 5) from a in Enumerable.Range(1, 5) from b in Enumerable.Range(1, 5) where a < b select new Bond((band * 5 + a) * 100 + band * 5 + b, band * 5 + a, band * 5 + b)]
    };

    /// <summary>A pretend game: band tabs, character pages that loop within a band, and a page per pair.</summary>
    private sealed class FakeGame : IPhone, IAccountScreens
    {
        private static readonly int[] Order = [2, 4, 1, 5, 3];
        private int _band, _at;
        private int? _partner;
        private string _screen = AccountWalker.ListHeader;
        public int PairsOpened, Forbidden;
        public bool SwapHeads;
        public int? RewardOnBand;
        public bool RaisesRank;
        public string Screen => _screen;
        private static readonly ScreenImage Frame = new(2664, 1200, new byte[2664 * 1200 * 4]);
        private static readonly ScreenLayout At = new(2664, 1200);
        private int Self => _band * 5 + Order[_at];
        private static string Name(int id) => Game.Characters.First(c => c.Id == id).Name.Split(' ', '/')[0];
        public ScreenImage Capture() => Frame;
        public bool IsGameInFront() => true;
        public void Swipe(int a, int b, int c, int d, int e) => Forbidden++;
        public void Tap(int x, int y)
        {
            switch (_screen)
            {
                case AccountWalker.ListHeader when Array.IndexOf(At.BandTabs, (x, y)) is >= 0 and var tab: (_band, _at) = (tab, 0); break;
                case AccountWalker.ListHeader when (x, y) == At.FirstPortrait: _screen = RewardOnBand == _band ? "reward" : AccountWalker.DetailsHeader; break;
                case "reward" when (x, y) == At.RewardClose: (RewardOnBand, _screen) = (null, RaisesRank ? "rankup" : AccountWalker.DetailsHeader); break;
                case "rankup" when (x, y) == (11, 22): _screen = AccountWalker.DetailsHeader; break;
                case AccountWalker.DetailsHeader when (x, y) == At.NextCharacter: _at = (_at + 1) % 5; break;
                case AccountWalker.DetailsHeader when (x, y) == At.BondsButton: _screen = AccountWalker.BondsHeader; break;
                case AccountWalker.DetailsHeader when (x, y) == At.Back: _screen = AccountWalker.ListHeader; break;
                case AccountWalker.BondsHeader when (x, y) == At.Back: _screen = AccountWalker.DetailsHeader; break;
                case AccountWalker.BondsHeader when Array.IndexOf(At.BondHeads, (x, y)) is >= 0 and var head:
                    var partners = Enumerable.Range(1, 5).Select(n => _band * 5 + n).Where(id => id != Self).ToArray();
                    if (SwapHeads) Array.Reverse(partners);
                    _partner = partners[head];
                    _screen = "pair";
                    PairsOpened++;
                    break;
                case "pair" when (x, y) == At.BondOk: _screen = AccountWalker.BondsHeader; break;
                default: Forbidden++; break;
            }
        }
        public bool Shows(ScreenImage image, string header) => _screen == header;
        public bool IsRewardBox(ScreenImage image) => _screen == "reward";
        public (int X, int Y)? RankUpOk(ScreenImage image) => _screen == "rankup" ? (11, 22) : null;
        public string CharacterName(ScreenImage image) => Game.Characters.First(c => c.Id == Self).Name;
        public int? CharacterRank(ScreenImage image) => Self + 10;
        public BondPage? Bond(ScreenImage image) => _screen != "pair" ? null : new($"{Name(Self)} & {Name(_partner!.Value)}", RankOf(Math.Min(Self, _partner.Value), Math.Max(Self, _partner.Value)));
        public static int RankOf(int a, int b) => a + b;
    }

    private static (AccountResult, AccountBonuses) Run(FakeGame game, bool bonds)
    {
        var bonuses = new AccountBonuses();
        return (new AccountWalker(game, game, Game, _ => { }).Run(bonds, bonuses, () => false, _ => { }), bonuses);
    }

    [Fact]
    public void RanksOnlyNeverOpensBonds()
    {
        var game = new FakeGame();
        var (result, bonuses) = Run(game, false);
        Assert.True(result.Finished);
        Assert.Equal(25, bonuses.CharacterRanks.Count);
        Assert.Equal(14, bonuses.CharacterRanks[4]);
        Assert.Equal((0, 0), (game.PairsOpened, game.Forbidden));
        Assert.Equal(AccountWalker.ListHeader, game.Screen);
    }

    [Fact]
    public void EachBondIsOpenedOnce()
    {
        var game = new FakeGame();
        var (result, bonuses) = Run(game, true);
        Assert.True(result.Finished);
        Assert.Equal((50, 0), (game.PairsOpened, game.Forbidden));
        Assert.Equal(Game.Bonds.ToDictionary(bond => bond.Id, bond => FakeGame.RankOf(bond.First, bond.Second)), bonuses.BondRanks);
    }

    [Fact]
    public void ARewardBoxTheGameOpensIsClosedAndReported()
    {
        var game = new FakeGame { RewardOnBand = 3 };
        var messages = new List<string>();
        var bonuses = new AccountBonuses();
        Assert.True(new AccountWalker(game, game, Game, _ => { }).Run(false, bonuses, () => false, messages.Add).Finished);
        Assert.Equal((25, 0), (bonuses.CharacterRanks.Count, game.Forbidden));
        Assert.Single(messages, message => message.Contains("claimed a waiting character reward"));
    }

    [Fact]
    public void ARankRaisedByThatRewardIsClosedToo()
    {
        var game = new FakeGame { RewardOnBand = 3, RaisesRank = true };
        var messages = new List<string>();
        var bonuses = new AccountBonuses();
        Assert.True(new AccountWalker(game, game, Game, _ => { }).Run(false, bonuses, () => false, messages.Add).Finished);
        Assert.Equal((25, 0), (bonuses.CharacterRanks.Count, game.Forbidden));
        Assert.Single(messages, message => message.Contains("raised the character's rank"));
    }

    [Fact]
    public void AChangedHeadOrderStillGivesTheRightPairs()
    {
        var (_, bonuses) = Run(new FakeGame { SwapHeads = true }, true);
        Assert.All(bonuses.BondRanks, pair => Assert.Equal(FakeGame.RankOf(pair.Key / 100, pair.Key % 100), pair.Value));
    }

    [Theory]
    [InlineData("Aoi & Saya", 4)]
    [InlineData("Velvet & Aoi", 3)]
    [InlineData("Aoi & Rei", 3)]
    [InlineData("Aoi & Zzz", null)]
    [InlineData("Aoi &", null)]
    [InlineData("Hina & Mio", null)]
    public void BondTitlesNameThePartner(string title, int? partner) =>
        Assert.Equal(partner, AccountWalker.FindPartner(title, Game.Characters[0], Game.Bonds.Where(bond => bond.First == 1).ToArray(), Game.Characters)?.Id);

    [Fact]
    public void LookAlikeLettersStillMatch()
    {
        Character[] people = [new(1, "Umi Sato"), new(2, "Mai Ito")];
        Assert.Equal(2, AccountWalker.FindPartner("IJmi & Mai", people[0], [new(102, 1, 2)], people)?.Id);
        Assert.Equal(1, AccountWalker.FindPartner("Mai & Urnj", people[1], [new(102, 1, 2)], people)?.Id);
        Assert.Equal(1, AccountWalker.FindPartner("Mai & I-Jmi", people[1], [new(102, 1, 2)], people)?.Id);
    }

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
