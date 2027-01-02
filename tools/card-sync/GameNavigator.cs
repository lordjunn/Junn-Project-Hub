namespace JunnCardSync;

internal enum Place { Home, Band, MemberList, SnapshotList, CharacterList, Shop, TgwCard, Profile, Pieces, BandItems }

internal interface IGameScreens
{
    /// <summary>The name in the title bar, such as "Member List". Empty when there is none.</summary>
    string Header(ScreenImage image);
    bool IsHome(ScreenImage image);
    bool IsTitleScreen(ScreenImage image);
    bool IsNewsBox(ScreenImage image);
    /// <summary>A full-screen notice with "TAP TO NEXT" below it.</summary>
    bool IsNotice(ScreenImage image);
    /// <summary>A full-screen trailer with a Skip button.</summary>
    bool IsTrailer(ScreenImage image);
    bool IsMenu(ScreenImage image);
    bool IsPieceList(ScreenImage image);
    bool IsRewardBox(ScreenImage image);
    (int X, int Y)? RankUpOk(ScreenImage image);
}

/// <summary>
/// Opens the game's own screens from wherever it is. It looks at the screen before every tap, only taps places it
/// knows, and gives up instead of guessing, so the user can open the screen by hand.
/// </summary>
internal sealed class GameNavigator(IPhone phone, IGameScreens screens, Action<TimeSpan> wait, Action<string> log)
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(2.5), Retry = TimeSpan.FromSeconds(2);
    private const int MostSteps = 90, UsualPatience = 12, TitleLooks = 6;
    /// <summary>How many looks to allow while the game is starting, which shows long loading screens.</summary>
    public const int StartPatience = 45;

    private static readonly Dictionary<Place, string> Headers = new()
    {
        [Place.Band] = "Band", [Place.MemberList] = "Member List", [Place.SnapshotList] = "Snapshot List",
        [Place.CharacterList] = "Character", [Place.Shop] = "Shop", [Place.TgwCard] = "T.G.W CARD", [Place.Profile] = "Profile", [Place.Pieces] = "Items", [Place.BandItems] = BandItemWalker.Header
    };

    /// <summary>Screens that have the same Home button in the same corner.</summary>
    private static readonly string[] WithHomeButton =
        [.. Headers.Values, "Member Details", "Snapshot Details", "Character Details", "Select Bond"];

    public bool GoTo(Place target, Func<bool> stop, int patience = UsualPatience)
    {
        var unknown = 0;
        for (var step = 0; step < MostSteps && unknown < patience && !stop(); step++)
        {
            if (!phone.IsGameInFront())
            {
                return false;
            }

            var image = phone.Capture();
            var at = new ScreenLayout(image.Width, image.Height);
            if (!at.IsMeasuredShape && at.IsLandscape)
            {
                // Known places may be somewhere else on another screen shape, and the shop is one of them.
                return false;
            }

            var header = at.IsLandscape ? screens.Header(image) : "";
            if (target switch
                {
                    Place.Home => at.IsLandscape && screens.IsHome(image),
                    Place.Pieces => screens.IsPieceList(image),
                    _ => ScreenReader.Similar(header, Headers[target])
                })
            {
                return true;
            }

            if (NextTap(image, at, header, target) is { } tap)
            {
                unknown = 0;
                phone.Tap(tap.X, tap.Y);
                wait(Settle);
            }
            else
            {
                unknown++;
                wait(Retry);
            }
        }

        return false;
    }

    /// <summary>Opens the first card of a list. The list is opened again first, because that puts it back at the top.</summary>
    public bool OpenFirstCard(CardKind kind, Func<bool> stop)
    {
        var list = kind == CardKind.Member ? Place.MemberList : Place.SnapshotList;
        if (!GoTo(Place.Band, stop) || !GoTo(list, stop))
        {
            return false;
        }

        if (WaitForTitle(Headers[list], stop) is not { } image)
        {
            return false;
        }

        var at = new ScreenLayout(image.Width, image.Height);
        phone.Tap(at.FirstCard(kind).X, at.FirstCard(kind).Y);
        for (var check = 0; check < 5; check++)
        {
            wait(Retry);
            if (!phone.IsGameInFront())
            {
                return false;
            }

            if (ScreenReader.Similar(screens.Header(phone.Capture()), ScreenReader.HeaderFor(kind)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A notification can cover the title for a few seconds. It is waited out, and nothing is tapped meanwhile.</summary>
    private ScreenImage? WaitForTitle(string title, Func<bool> stop)
    {
        for (var look = 0; look < TitleLooks && !stop() && phone.IsGameInFront(); look++)
        {
            var image = phone.Capture();
            if (ScreenReader.Similar(screens.Header(image), title))
            {
                return image;
            }

            wait(Retry);
        }

        return null;
    }

    private (int X, int Y)? NextTap(ScreenImage image, ScreenLayout at, string header, Place target)
    {
        if (!at.IsLandscape)
        {
            return null;
        }

        if (screens.IsHome(image))
        {
            return target switch { Place.Profile => at.HomeName, Place.Shop or Place.TgwCard => at.HomeShop, Place.Pieces => at.MenuButton, _ => at.HomeBand };
        }

        if (ScreenReader.Similar(header, "Band") && target is (Place.MemberList or Place.SnapshotList or Place.CharacterList or Place.BandItems))
        {
            return target switch { Place.MemberList => at.BandMember, Place.SnapshotList => at.BandSnapshot, Place.BandItems => at.BandEnhance, _ => at.BandCharacter };
        }

        if (target == Place.Pieces && ScreenReader.Similar(header, "Items"))
        {
            return at.PieceTab;
        }

        if (screens.IsMenu(image))
        {
            return target == Place.Pieces ? at.MenuItems : at.RewardClose;
        }

        if (ScreenReader.Similar(header, "Shop") && target == Place.TgwCard)
        {
            return at.ShopTgw;
        }

        if (target == Place.Band && (ScreenReader.Similar(header, "Member List") || ScreenReader.Similar(header, "Snapshot List") || ScreenReader.Similar(header, "Character") || ScreenReader.Similar(header, BandItemWalker.Header)))
        {
            return at.Back;
        }

        if (WithHomeButton.Any(known => ScreenReader.Similar(header, known)))
        {
            return at.HomeButton;
        }

        if (screens.IsNewsBox(image))
        {
            log("Closing the game's news.");
            return at.NewsClose;
        }

        if (screens.IsNotice(image))
        {
            log("Going past the game's notice.");
            return at.NoticeNext;
        }

        if (screens.IsTrailer(image))
        {
            log("Skipping the game's trailer.");
            return at.Skip;
        }

        if (screens.IsRewardBox(image))
        {
            log("The game claimed a waiting reward by itself. Closing its message.");
            return at.RewardClose;
        }

        if (screens.RankUpOk(image) is { } ok)
        {
            log("A claimed reward raised a character's rank. Closing the message about it.");
            return ok;
        }

        if (screens.IsTitleScreen(image))
        {
            log("Starting the game.");
            return at.TitleStart;
        }

        return null;
    }
}
