using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class ListScrollerTests
{
    /// <summary>A list that scrolls a few times, with slight movement in every picture.</summary>
    private sealed class FakeList(int pages) : IPhone
    {
        private int _page, _pictures;
        public int Swipes;
        public bool IsGameInFront() => true;
        public void Tap(int x, int y) => throw new InvalidOperationException();
        public void Swipe(int a, int b, int c, int d, int e)
        {
            Swipes++;
            _page = Math.Min(pages, _page + 1);
        }

        public ScreenImage Capture()
        {
            var pixels = new byte[200 * 100 * 4];
            Array.Fill(pixels, (byte)(20 + _page % 4 * 50 + _pictures++ % 2 * 4));
            return new(200, 100, pixels);
        }
    }

    [Fact]
    public void StopsAtTheEndEvenThoughThePictureKeepsMoving()
    {
        var list = new FakeList(5);
        Assert.Equal(ScrollEnd.EndOfList, new ListScroller(list, _ => { }).Scroll(() => false, () => { }));
        Assert.Equal(7, list.Swipes);
    }

    [Fact]
    public void SaysSoWhenTheListIsLongerThanTheLimit() =>
        Assert.Equal(ScrollEnd.SwipeLimit, new ListScroller(new FakeList(500), _ => { }).Scroll(() => false, () => { }));
}
