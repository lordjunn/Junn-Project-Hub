namespace JunnCardSync;

internal interface IPhone
{
    ScreenImage Capture();
    bool IsGameInFront();
    void Tap(int x, int y);
    void Swipe(int fromX, int fromY, int toX, int toY, int milliseconds);
}

internal enum WalkEnd { BackAtFirstCard, LimitReached, StoppedByUser, NotMoving, ScreenLost, GameLeft }

internal sealed record WalkResult(WalkEnd End, int Cards);

/// <summary>
/// Goes from card to card with the game's next arrow. It taps nothing else, and only after checking that the
/// game and the right detail screen are showing.
/// </summary>
internal sealed class CardWalker(IPhone phone, Func<ScreenImage, bool> isDetailScreen, Action<TimeSpan> wait, Func<CardKind, ScreenImage, string>? titleOf = null)
{
    public const int MostCards = 400;
    private const int CoveredChecks = 12;
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1), CoveredWait = TimeSpan.FromSeconds(3);

    public WalkResult Walk(CardKind kind, int? limit, Func<bool> stop, Action<int, ScreenImage> onCard)
    {
        if (Wait() is not { } first)
        {
            return new(LostReason(), 0);
        }

        var layout = new ScreenLayout(first.Width, first.Height);
        // The artwork behind the title can move after a card opens, so equal values with another picture are settled by the title's text.
        bool Same(ScreenImage a, ScreenImage b) =>
            ScreenImage.Difference(a, b, layout.Panel(kind)) < 1 &&
            (ScreenImage.Difference(a, b, layout.Title(kind)) < 5 || (titleOf is not null && ScreenReader.Similar(titleOf(kind, a), titleOf(kind, b))));
        onCard(0, first);
        var previous = first;
        var cards = 1;
        var still = 0;
        while (cards < (limit ?? MostCards))
        {
            if (stop())
            {
                return new(WalkEnd.StoppedByUser, cards);
            }

            phone.Tap(layout.Next.X, layout.Next.Y);
            wait(Settle);
            if (Wait() is not { } current)
            {
                return new(LostReason(), cards);
            }

            // Checked before the "back at the first card" test, so a missed first tap is not taken for a full loop.
            if (Same(current, previous))
            {
                if (++still == 4)
                {
                    return new(cards == 1 ? WalkEnd.BackAtFirstCard : WalkEnd.NotMoving, cards);
                }

                continue;
            }

            still = 0;
            if (Same(current, first))
            {
                return new(WalkEnd.BackAtFirstCard, cards);
            }

            onCard(cards++, current);
            previous = current;
        }

        return new(WalkEnd.LimitReached, cards);
    }

    /// <summary>Waits for a notification banner or similar to clear. Never taps while the screen is covered.</summary>
    private ScreenImage? Wait()
    {
        for (var check = 0; check < CoveredChecks; check++)
        {
            if (!phone.IsGameInFront())
            {
                return null;
            }

            var image = phone.Capture();
            if (isDetailScreen(image))
            {
                return image;
            }

            wait(CoveredWait);
        }

        return null;
    }

    private WalkEnd LostReason() => phone.IsGameInFront() ? WalkEnd.ScreenLost : WalkEnd.GameLeft;
}
