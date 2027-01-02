namespace JunnCardSync;

/// <summary>
/// Where things sit on the game's screens, measured on an HONOR 200 at 2664 x 1200 and worked out for the screen in use.
/// Every part keeps its distance from one side, or from the middle. On a squarer screen, such as a 16:10 tablet, the game
/// is as wide as the screen and the height that is left over goes between the top, middle and bottom parts.
/// </summary>
internal sealed class ScreenLayout(int width, int height)
{
    /// <summary>A phone keeps its left 100 pixels free for the camera and a tablet does not, so the game's own left side and middle are further right on a phone.</summary>
    private const double BaseWidth = 2664, BaseHeight = 1200, BaseInset = 100, BaseMiddle = (BaseInset + BaseWidth) / 2;
    /// <summary>The narrowest screen the game fills in full height, which is 16:9.</summary>
    private const double NarrowestWidth = BaseHeight * 16 / 9;
    private const double Top = 0, Middle = 0.5, Bottom = 1;
    private readonly double _scale = Math.Min(height / BaseHeight, width / NarrowestWidth);
    private readonly double _inset = width > height * 1.8 ? BaseInset : 0;

    public bool IsLandscape => width > height;
    /// <summary>True for the two screen shapes this was tried on: the phone's, and a 16:10 tablet's.</summary>
    public bool IsMeasuredShape => IsPhone(width, height) || Math.Abs((double)width / height - 1.6) < 0.02;
    private static bool IsPhone(int width, int height) => Math.Abs((double)width / height - BaseWidth / BaseHeight) < 0.02;

    public Area Header => Left(470, 35, 830, 102, Top);
    public Area Title(CardKind kind) => kind == CardKind.Member ? Left(340, 1020, 1000, 1165, Bottom) : Left(370, 1015, 1100, 1150, Bottom);
    public Area Level(CardKind kind) => kind == CardKind.Member ? Right(1660, 155, 2130, 235, Middle) : Right(1650, 195, 2200, 285, Middle);
    public Area Powers => Right(1820, 378, 1965, 525, Middle);
    public Area Skills => Right(2000, 255, 2550, 870, Middle);
    /// <summary>Solid area whose contents change with the card.</summary>
    public Area Panel(CardKind kind) => kind == CardKind.Member ? Right(1660, 150, 2540, 860, Middle) : Right(1660, 200, 2540, 870, Middle);
    public (int X, int Y) Next => Point(2588, 588, Middle);
    public (int X, int Y) SkillSwipeFrom => Point(2250, 760, Middle);
    public (int X, int Y) SkillSwipeTo => Point(2250, 400, Middle);
    public (double X, double Y, double Radius) AwakeningStar => (RightX(2480), Y(190, Middle), 18 * _scale);

    // Ways between screens.
    public Area HomeLabels => Right(1420, 1065, 2130, 1130, Bottom);
    public Area HomeRank => Left(140, 30, 300, 130, Top);
    public (int X, int Y) HomeBand => Point(2060, 1050, Bottom);
    public (int X, int Y) HomeShop => Point(1684, 1040, Bottom);
    public (int X, int Y) HomeName => LeftPoint(470, 85, Top);
    public (int X, int Y) HomeButton => LeftPoint(378, 67, Top);
    public (int X, int Y) BandMember => CentrePoint(1567, 363, Middle);
    public (int X, int Y) BandSnapshot => CentrePoint(2131, 363, Middle);
    public (int X, int Y) BandEnhance => CentrePoint(1860, 1022, Middle);
    public (int X, int Y) BandCharacter => CentrePoint(1482, 1022, Middle);
    public (int X, int Y) ShopTgw => LeftPoint(293, 925, Middle);
    public (int X, int Y) FirstCard(CardKind kind)
    {
        // The list fits as many columns as it can and keeps them in the middle.
        double column = kind == CardKind.Member ? 279 : 402, columns = Math.Floor(((width - _inset * _scale) / _scale - 250) / column);
        return CentrePoint(BaseMiddle - (columns - 1) / 2 * column, kind == CardKind.Member ? 360 : 310, Top);
    }

    public Area TitleText => Between(0.69, 1740, 925, 2230, 1015);
    public (int X, int Y) TitleStart => ((int)((TitleText.Left + TitleText.Right) / 2), (int)Y(970, Middle));
    /// <summary>"TAP TO NEXT" below a full-screen notice, such as new songs after the daily reset.</summary>
    public Area NoticeText => Centre(1060, 965, 1600, 1080, Bottom);
    public (int X, int Y) NoticeNext => CentrePoint(1330, 1022, Bottom);
    /// <summary>The Skip button of a trailer, which the game plays after the daily reset.</summary>
    public Area SkipText => Right(2500, 42, 2622, 92, Top);
    public (int X, int Y) Skip => Point(2516, 66, Top);
    public Area NewsTitle => Centre(560, 35, 920, 100, Middle);
    public Area NewsCloseText => Centre(1230, 1055, 1540, 1130, Middle);
    public (int X, int Y) NewsClose => CentrePoint(1385, 1092, Middle);

    public (int X, int Y) MenuButton => Point(2588, 67, Top);
    public Area MenuTitle => Centre(1100, 165, 1680, 240, Middle);
    public (int X, int Y) MenuItems => CentrePoint(1764, 494, Middle);
    public (int X, int Y) PieceTab => LeftPoint(348, 510, Top);

    // The Piece list. Everything here stays above the Use button, which starts at 950.
    public Area PieceGrid => new(LeftX(560), Y(225, Top), RightX(2520), Y(780, Bottom));
    public Area PieceType => Left(770, 845, 1110, 892, Bottom);
    public Area PieceLine => Left(760, 890, 2110, 952, Bottom);
    public (int X, int Y) PieceSwipeFrom => LeftPoint(1447, 690, Bottom);
    public (int X, int Y) PieceSwipeTo => LeftPoint(1447, 490, Bottom);

    /// <summary>The middle of every item that is fully visible in the Piece grid, row by row.</summary>
    public IReadOnlyList<IReadOnlyList<(int X, int Y)>> PieceRows(ScreenImage image)
    {
        var cells = new List<(int X, int Y)>();
        int first = (int)Y(222, Top), end = (int)Y(800, Bottom);
        for (var column = 0; LeftX(670 + 222 * column) < RightX(2440); column++)
        {
            double middle = LeftX(670 + 222 * column);
            int start = -1, last = -1;
            for (var y = first; y <= end; y++)
            {
                // The picture frame is much brighter than the gap to its left.
                int Light(double x)
                {
                    var (b, g, r) = image.At((int)x, y);
                    return b + g + r;
                }

                if (y < end && new[] { 80, 82, 84, 86, 88 }.Max(offset => Light(middle - offset * _scale)) - Light(middle - 102 * _scale) > 110)
                {
                    start = start < 0 ? y : start;
                    last = y;
                }
                else if (start >= 0 && y - last > 3)
                {
                    if (last - start > 162 * _scale)
                    {
                        cells.Add(((int)middle, (start + last) / 2));
                    }

                    start = -1;
                }
            }
        }

        var rows = new List<List<(int X, int Y)>>();
        foreach (var cell in cells.OrderBy(cell => cell.Y))
        {
            if (rows.Count == 0 || cell.Y - rows[^1][0].Y > 60 * _scale)
            {
                rows.Add([]);
            }

            rows[^1].Add(cell);
        }

        return [.. rows.Select(row => row.OrderBy(cell => cell.X).ToArray())];
    }

    // Band Upgrade. Its five columns are found by the word "Enhance" on their buttons, which are only looked at.
    public Area EnhanceLabels => new(LeftX(480), Y(640, Middle), RightX(2660), Y(1150, Middle));
    public Area ItemName((double X, double Y) label) => new(label.X - 150 * _scale, label.Y - 180 * _scale, label.X + 150 * _scale, label.Y - 96 * _scale);
    public Area ItemLevel((double X, double Y) label) => new(label.X - 142 * _scale, label.Y - 240 * _scale, label.X - 40 * _scale, label.Y - 186 * _scale);

    // Account screens.
    public Area PlayerId => Between(0.385, 1050, 430, 1250, 490);
    public Area TgwRank => Centre(840, 115, 1120, 245, Middle);
    public Area CharacterName => Right(1570, 175, 2230, 250, Middle);
    public Area CharacterRank => Right(1580, 335, 1730, 480, Middle);
    /// <summary>Tall enough for a title that wraps onto a second line.</summary>
    public Area BondTitle => Centre(1060, 205, 1706, 308, Middle);
    public Area BondRank => Centre(1300, 340, 1470, 515, Middle);
    /// <summary>Only the number below the "Bond Rank" label.</summary>
    public Area BondNumber => Centre(1300, 398, 1470, 512, Middle);
    /// <summary>Only the number below the "RANK" label.</summary>
    public Area CharacterNumber => Right(1612, 402, 1730, 472, Middle);
    public (int X, int Y) NextCharacter => Point(2588, 560, Middle);
    public (int X, int Y) BondsButton => Point(1771, 981, Middle);
    public (int X, int Y) BondOk => CentrePoint(1616, 1101, Bottom);
    public (int X, int Y) Back => LeftPoint(197, 67, Top);
    /// <summary>The five band tabs on the Character screen.</summary>
    public (int X, int Y)[] BandTabs => [.. new double[] { 254, 389, 521, 655, 789 }.Select(y => LeftPoint(340, y, Top))];
    public Area RewardTitle => Centre(1100, 165, 1680, 240, Middle);
    public (int X, int Y) RewardClose => CentrePoint(1384, 952, Middle);
    /// <summary>Wide enough for the "RANK UP" title on any screen shape. It was only met on a tablet.</summary>
    public Area RankUpTitle => new(CentreX(1400), Y(185, Middle), RightX(2450), Y(285, Middle));
    /// <summary>The right half of the bottom row, where the Rank Up message has its only button.</summary>
    public Area RankUpButton => new(CentreX(1382), Y(1020, Bottom), RightX(2640), Y(1180, Bottom));
    /// <summary>The line "The following items have been claimed." in the box that follows a raised rank. Its OK button is where the news box has Close.</summary>
    public Area ClaimedText => Centre(1000, 125, 1780, 190, Middle);
    public (int X, int Y) FirstPortrait => CentrePoint(955, 560, Middle);
    /// <summary>The four heads on the bond page, in the order the game fills them: partners by character number.</summary>
    public (int X, int Y)[] BondHeads => [CentrePoint(1106, 566, Middle), CentrePoint(1239, 939, Middle), CentrePoint(1921, 822, Middle), CentrePoint(1915, 383, Middle)];

    private double Y(double y, double part) => y * _scale + (height - BaseHeight * _scale) * part;
    private double LeftX(double x) => (x - BaseInset + _inset) * _scale;
    private double RightX(double x) => width - (BaseWidth - x) * _scale;
    private double CentreX(double x) => (LeftX(x) + RightX(x)) / 2;
    private (int, int) LeftPoint(double x, double y, double part) => ((int)LeftX(x), (int)Y(y, part));
    private (int, int) CentrePoint(double x, double y, double part) => ((int)CentreX(x), (int)Y(y, part));
    private (int, int) Point(double x, double y, double part) => ((int)RightX(x), (int)Y(y, part));
    private Area Left(double left, double top, double right, double bottom, double part) => new(LeftX(left), Y(top, part), LeftX(right), Y(bottom, part));
    private Area Centre(double left, double top, double right, double bottom, double part) => new(CentreX(left), Y(top, part), CentreX(right), Y(bottom, part));
    private Area Right(double left, double top, double right, double bottom, double part) => new(RightX(left), Y(top, part), RightX(right), Y(bottom, part));

    /// <summary>For the few parts that are neither at a side nor in the middle: 0 is the left side and 1 the right.</summary>
    private Area Between(double across, double left, double top, double right, double bottom)
    {
        double At(double x) => LeftX(x) + (RightX(x) - LeftX(x)) * across;
        return new(At(left), Y(top, Middle), At(right), Y(bottom, Middle));
    }

    public double Scale => _scale;
    public double TextScale => 1 / _scale;

    private (Upgrade Kind, int X, int Y)[] Badges(CardKind kind)
    {
        var places = kind == CardKind.Member
            ? new[] { (Upgrade.Awaken, 2568), (Upgrade.Level, 1866) }
            : [(Upgrade.LimitBreak, 2543), (Upgrade.Level, 2086)];
        return [.. places.Select(place => (place.Item1, Point(place.Item2, 1016, Bottom).Item1, Point(place.Item2, 1016, Bottom).Item2))];
    }

    /// <summary>Reads the red "!" badges on the upgrade buttons. The buttons themselves are never pressed.</summary>
    public IReadOnlyList<Upgrade> ReadUpgrades(CardKind kind, ScreenImage image) => [.. Badges(kind).Where(badge => IsBadge(image, badge.X, badge.Y)).Select(badge => badge.Kind)];

    /// <summary>
    /// Looks for the red "!" around the top right corner of an item's button. No item had one when this was written, so its
    /// place is taken from the game's other buttons, with room around it.
    /// </summary>
    public bool HasEnhanceBadge(ScreenImage image, (double X, double Y) label)
    {
        for (var across = 90; across <= 150; across += 6)
        {
            for (var up = 40; up <= 90; up += 6)
            {
                if (IsBadge(image, (int)(label.X + across * _scale), (int)(label.Y - up * _scale)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The middle of the one blue button in an area. Null unless it has the size of the game's own OK button.</summary>
    public (int X, int Y)? BlueButton(ScreenImage image, Area area)
    {
        int left = int.MaxValue, right = 0, top = int.MaxValue, bottom = 0, blue = 0;
        for (var y = (int)area.Top; y < (int)area.Bottom; y += 2)
        {
            for (var x = (int)area.Left; x < (int)area.Right; x += 2)
            {
                var (b, g, r) = image.At(x, y);
                if (b > 200 && b - r > 55 && g > 110)
                {
                    (left, right, top, bottom, blue) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y), blue + 1);
                }
            }
        }

        double wide = (right - left) / _scale, high = (bottom - top) / _scale;
        return blue > 0 && wide is > 370 and < 470 && high is > 70 and < 125 && blue * 4 > (right - left) * (bottom - top) * 0.6
            ? ((left + right) / 2, (top + bottom) / 2)
            : null;
    }

    private bool IsBadge(ScreenImage image, int centreX, int centreY)
    {
        int radius = (int)(22 * _scale), red = 0, total = 0;
        for (var dy = -radius; dy <= radius; dy += 2)
        {
            for (var dx = -radius; dx <= radius; dx += 2)
            {
                if (dx * dx + dy * dy > radius * radius)
                {
                    continue;
                }

                var (b, g, r) = image.At(centreX + dx, centreY + dy);
                total++;
                red += r > 170 && g < 90 && b < 110 ? 1 : 0;
            }
        }

        return total > 0 && red > total * 0.4;
    }

    /// <summary>Counts the lit petals of the awakening star.</summary>
    public int CountPetals(ScreenImage image)
    {
        var (centreX, centreY, radius) = AwakeningStar;
        var step = Math.Max(1, (int)(3 * _scale));
        var lit = 0;
        for (var petal = 0; petal < 5; petal++)
        {
            var angle = (-90 + petal * 72) * Math.PI / 180;
            int x = (int)(centreX + Math.Cos(angle) * radius), y = (int)(centreY + Math.Sin(angle) * radius), bright = 0;
            for (var dx = -step; dx <= step; dx += step)
            {
                for (var dy = -step; dy <= step; dy += step)
                {
                    var (b, g, r) = image.At(x + dx, y + dy);
                    bright += (b + g + r) / 3 > 120 ? 1 : 0;
                }
            }

            lit += bright >= 5 ? 1 : 0;
        }

        return lit;
    }
}
