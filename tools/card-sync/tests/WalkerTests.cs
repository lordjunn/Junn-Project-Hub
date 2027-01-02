using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class WalkerTests
{
    private sealed class FakePhone(int cards) : IPhone
    {
        public int Current, Taps, Covered, IgnoreTaps;
        public bool InFront = true, ArtMoves;
        public List<(int, int)> Places { get; } = [];
        public bool IsGameInFront() => InFront;
        public ScreenImage Capture() => Covered > 0 ? Frame(255) : Frame((byte)(20 + Current * 20), ArtMoves ? (byte)(Taps * 9 % 200) : null);
        public void Tap(int x, int y)
        {
            Assert.Equal(0, Covered);
            Places.Add((x, y));
            Taps++;
            if (IgnoreTaps > 0) { IgnoreTaps--; return; }
            Current = (Current + 1) % cards;
        }
        public void Swipe(int a, int b, int c, int d, int e) => throw new InvalidOperationException();
        private static ScreenImage Frame(byte shade, byte? art = null)
        {
            var pixels = new byte[333 * 150 * 4];
            Array.Fill(pixels, shade);
            for (var row = 120; art is not null && row < 150; row++) Array.Fill(pixels, art.Value, row * 333 * 4, 160 * 4);
            return new(333, 150, pixels);
        }
    }

    private static WalkResult Walk(FakePhone phone, int? limit = null, Func<int, bool>? stop = null, Action<int>? seen = null)
    {
        var count = 0;
        var walker = new CardWalker(phone, image => image.Pixels[0] != 255, _ => { if (phone.Covered > 0) phone.Covered--; }, (_, image) => new string((char)('a' + image.Pixels[0] / 20), 12));
        return walker.Walk(CardKind.Member, limit, () => stop?.Invoke(count) ?? false, (index, _) => { Assert.Equal(count++, index); seen?.Invoke(index); });
    }

    [Fact]
    public void ArtworkThatMovesDoesNotHideTheFirstCard() => Assert.Equal(new(WalkEnd.BackAtFirstCard, 7), Walk(new FakePhone(7) { ArtMoves = true }));

    [Fact]
    public void AllCardsStopsBackAtTheFirst() => Assert.Equal(new(WalkEnd.BackAtFirstCard, 7), Walk(new FakePhone(7)));

    [Fact]
    public void AChosenNumberStopsThere()
    {
        var phone = new FakePhone(7);
        Assert.Equal(new(WalkEnd.LimitReached, 3), Walk(phone, 3));
        Assert.Equal(2, phone.Taps);
    }

    [Fact]
    public void UserCanStop() => Assert.Equal(new(WalkEnd.StoppedByUser, 2), Walk(new FakePhone(7), stop: count => count == 2));

    [Fact]
    public void ABannerIsWaitedOutWithoutTapping()
    {
        var phone = new FakePhone(5);
        Assert.Equal(new(WalkEnd.BackAtFirstCard, 5), Walk(phone, seen: index => { if (index == 2) phone.Covered = 0; }));
        phone = new FakePhone(5) { Covered = 4 };
        Assert.Equal(new(WalkEnd.BackAtFirstCard, 5), Walk(phone));
    }

    [Fact]
    public void AScreenThatNeverComesBackStopsTheRun() => Assert.Equal(new(WalkEnd.ScreenLost, 0), Walk(new FakePhone(5) { Covered = 99 }));

    [Fact]
    public void LeavingTheGameStopsTheRun()
    {
        var phone = new FakePhone(5);
        Assert.Equal(new(WalkEnd.GameLeft, 3), Walk(phone, seen: index => { if (index == 2) phone.InFront = false; }));
        Assert.Equal(3, phone.Taps);
    }

    [Fact]
    public void AMissedTapIsRetriedAndNotCounted() => Assert.Equal(new(WalkEnd.BackAtFirstCard, 4), Walk(new FakePhone(4) { IgnoreTaps = 2 }));

    [Fact]
    public void AnArrowThatNeverMovesIsReported()
    {
        var phone = new FakePhone(6);
        Assert.Equal(new(WalkEnd.NotMoving, 3), Walk(phone, seen: index => { if (index == 2) phone.IgnoreTaps = 99; }));
    }

    [Fact]
    public void OnlyTheNextArrowIsTapped()
    {
        var phone = new FakePhone(4);
        Walk(phone);
        Assert.Equal([(323, 73)], phone.Places.Distinct());
    }
}
