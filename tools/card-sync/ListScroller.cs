namespace JunnCardSync;

internal enum ScrollEnd { EndOfList, SwipeLimit, StoppedByUser, GameLeft }

/// <summary>Scrolls a card list to its end.</summary>
internal sealed class ListScroller(IPhone phone, Action<TimeSpan> wait)
{
    public const int MaxSwipes = 70;
    /// <summary>
    /// Borders and backgrounds keep moving while the list is still: about 2 to 3 on the phone this was measured on.
    /// A real scroll gives about 60.
    /// </summary>
    private const double Still = 12;

    public ScrollEnd Scroll(Func<bool> stop, Action beforeSwipe)
    {
        var previous = phone.Capture();
        int x = previous.Width / 2, startY = (int)(previous.Height * 0.82), endY = (int)(previous.Height * 0.28);
        var list = new Area(previous.Width * 0.1, previous.Height * 0.11, previous.Width * 0.94, previous.Height * 0.98);
        var unchanged = 0;
        for (var swipe = 0; swipe < MaxSwipes; swipe++)
        {
            if (stop())
            {
                return ScrollEnd.StoppedByUser;
            }

            if (!phone.IsGameInFront())
            {
                return ScrollEnd.GameLeft;
            }

            beforeSwipe();
            phone.Swipe(x, startY, x, endY, 650);
            wait(TimeSpan.FromSeconds(1.2));
            var current = phone.Capture();
            unchanged = ScreenImage.Difference(previous, current, list) < Still ? unchanged + 1 : 0;
            previous = current;
            if (unchanged == 2)
            {
                return ScrollEnd.EndOfList;
            }
        }

        return ScrollEnd.SwipeLimit;
    }
}
