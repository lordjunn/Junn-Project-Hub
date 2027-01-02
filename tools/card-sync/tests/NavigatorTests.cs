using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class NavigatorTests
{
    /// <summary>A pretend game that only knows the ways between its screens. Any other tap is counted as wrong.</summary>
    private sealed class FakeGame(string screen, int width = 2664) : IPhone, IGameScreens
    {
        private readonly ScreenImage _image = new(width, 1200, new byte[width * 1200 * 4]);
        private readonly ScreenLayout _at = new(width, 1200);
        public string Screen { get; private set; } = screen;
        public int Taps, Wrong;
        public bool InFront = true;
        public Func<string, string?>? Interrupt;
        /// <summary>How many looks a notification covers the title of the member list, from the second look on.</summary>
        public int Banner;
        private int _looks;
        private bool _covered;
        public ScreenImage Capture() => _image;
        public bool IsGameInFront() => InFront;
        public void Swipe(int a, int b, int c, int d, int e) => Wrong++;
        public void Tap(int x, int y)
        {
            Taps++;
            if (_covered) Wrong++;
            var tap = (x, y);
            var next = Screen switch
            {
                "TITLE" when tap == _at.TitleStart => "News",
                "News" when tap == _at.NewsClose => "TRAILER",
                "TRAILER" when tap == _at.Skip => "NOTICE",
                "NOTICE" when tap == _at.NoticeNext => "HOME",
                "HOME" when tap == _at.HomeBand => "Band",
                "HOME" when tap == _at.HomeShop => "Shop",
                "HOME" when tap == _at.HomeName => "Profile",
                "Band" when tap == _at.BandMember => "Member List",
                "Band" when tap == _at.BandSnapshot => "Snapshot List",
                "Band" when tap == _at.BandCharacter => "Character",
                "Band" when tap == _at.BandEnhance => "Band Upgrade",
                "Shop" when tap == _at.ShopTgw => "T.G.W CARD",
                "HOME" when tap == _at.MenuButton => "MENU",
                "MENU" when tap == _at.MenuItems => "Items",
                "MENU" when tap == _at.RewardClose => "HOME",
                "Items" when tap == _at.PieceTab => "PIECES",
                "Member List" when tap == _at.FirstCard(CardKind.Member) => "Member Details",
                "Snapshot List" when tap == _at.FirstCard(CardKind.Snapshot) => "Snapshot Details",
                "Member List" or "Snapshot List" or "Character" or "Band Upgrade" when tap == _at.Back => "Band",
                "REWARD" when tap == _at.RewardClose => "RANKUP",
                "RANKUP" when tap == (11, 22) => "Character Details",
                not ("HOME" or "TITLE" or "News" or "REWARD" or "RANKUP" or "NOTICE" or "TRAILER" or "MYSTERY" or "MENU") when tap == _at.HomeButton => "HOME",
                _ => null
            };
            if (next is null) { Wrong++; return; }
            Screen = Interrupt?.Invoke(next) ?? next;
        }
        public string Header(ScreenImage image)
        {
            _covered = Screen == "Member List" && ++_looks > 1 && Banner-- > 0;
            return _covered ? "" : Screen is "HOME" or "TITLE" or "REWARD" or "RANKUP" or "NOTICE" or "TRAILER" or "MYSTERY" or "MENU" ? "" : Screen == "PIECES" ? "Items" : Screen;
        }
        public bool IsHome(ScreenImage image) => Screen == "HOME";
        public bool IsTitleScreen(ScreenImage image) => Screen == "TITLE";
        public bool IsMenu(ScreenImage image) => Screen == "MENU";
        public bool IsPieceList(ScreenImage image) => Screen == "PIECES";
        public bool IsTrailer(ScreenImage image) => Screen == "TRAILER";
        public bool IsNotice(ScreenImage image) => Screen == "NOTICE";
        public bool IsNewsBox(ScreenImage image) => Screen == "News";
        public bool IsRewardBox(ScreenImage image) => Screen == "REWARD";
        public (int X, int Y)? RankUpOk(ScreenImage image) => Screen == "RANKUP" ? (11, 22) : null;
    }

    private static GameNavigator For(FakeGame game) => new(game, game, _ => { }, _ => { });

    public static TheoryData<string, int, string> Ways()
    {
        var ways = new TheoryData<string, int, string>();
        foreach (var start in new[] { "TITLE", "News", "HOME", "Band", "Member List", "Snapshot Details", "Character Details", "Select Bond", "Shop", "T.G.W CARD", "Profile", "REWARD", "RANKUP", "NOTICE", "TRAILER", "Band Upgrade", "MENU", "Items", "PIECES" })
        {
            foreach (var (place, name) in new[] { (Place.Home, "HOME"), (Place.Band, "Band"), (Place.MemberList, "Member List"), (Place.SnapshotList, "Snapshot List"), (Place.CharacterList, "Character"), (Place.TgwCard, "T.G.W CARD"), (Place.Profile, "Profile"), (Place.Pieces, "PIECES"), (Place.BandItems, "Band Upgrade") })
            {
                ways.Add(start, (int)place, name);
            }
        }

        return ways;
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void FindsItsWayFromEveryKnownScreen(string start, int place, string name)
    {
        var game = new FakeGame(start);
        Assert.True(For(game).GoTo((Place)place, () => false));
        Assert.Equal((name, 0), (game.Screen, game.Wrong));
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void FindsItsWayOnATabletToo(string start, int place, string name)
    {
        var game = new FakeGame(start, 1920);
        Assert.True(For(game).GoTo((Place)place, () => false));
        Assert.Equal((name, 0), (game.Screen, game.Wrong));
    }

    [Theory]
    [InlineData(0, "Member Details")]
    [InlineData(1, "Snapshot Details")]
    public void OpensTheFirstCardFromTheTopOfTheList(int kind, string details)
    {
        var game = new FakeGame(kind == 0 ? "Member List" : "Snapshot List");
        Assert.True(For(game).OpenFirstCard((CardKind)kind, () => false));
        Assert.Equal((details, 0), (game.Screen, game.Wrong));
        Assert.Equal(3, game.Taps);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(99, false)]
    public void ANotificationOverTheListIsWaitedOutWithoutTapping(int looks, bool opens)
    {
        var game = new FakeGame("Band") { Banner = looks };
        Assert.Equal(opens, For(game).OpenFirstCard(CardKind.Member, () => false));
        Assert.Equal((opens ? "Member Details" : "Member List", opens ? 2 : 1, 0), (game.Screen, game.Taps, game.Wrong));
    }

    [Fact]
    public void WaitingForANotificationCanBeStopped()
    {
        var asked = 0;
        var game = new FakeGame("Band") { Banner = 99 };
        Assert.False(For(game).OpenFirstCard(CardKind.Member, () => game.Screen == "Member List" && ++asked > 2));
        Assert.Equal((1, 0, 3), (game.Taps, game.Wrong, asked));
    }

    [Fact]
    public void AnUnknownScreenIsNeverTapped()
    {
        var game = new FakeGame("MYSTERY");
        Assert.False(For(game).GoTo(Place.MemberList, () => false));
        Assert.Equal(0, game.Taps);
    }

    [Fact]
    public void AnUnknownBoxOnTheWayStopsIt()
    {
        var game = new FakeGame("HOME") { Interrupt = next => next == "Shop" ? "MYSTERY" : null };
        Assert.False(For(game).GoTo(Place.TgwCard, () => false));
        Assert.Equal((1, 0), (game.Taps, game.Wrong));
    }

    [Fact]
    public void AnotherScreenShapeIsLeftToTheUser()
    {
        var game = new FakeGame("HOME", 1600);
        Assert.False(For(game).GoTo(Place.TgwCard, () => false));
        Assert.Equal(0, game.Taps);
    }

    [Fact]
    public void StopsWhenTheGameIsLeftOrTheUserAsks()
    {
        var game = new FakeGame("HOME") { InFront = false };
        Assert.False(For(game).GoTo(Place.Band, () => false));
        game.InFront = true;
        Assert.False(For(game).GoTo(Place.Band, () => true));
        Assert.Equal(0, game.Taps);
    }

    [Theory]
    [InlineData("Shop", "shop", true)]
    [InlineData("Band", "Bond", true)]
    [InlineData("Band", "Bold", false)]
    [InlineData("Character", "Character Details", false)]
    [InlineData("Member List", "Member Details", false)]
    public void ShortNamesAllowOneWrongLetter(string wanted, string read, bool same) => Assert.Equal(same, ScreenReader.Similar(read, wanted));
}
