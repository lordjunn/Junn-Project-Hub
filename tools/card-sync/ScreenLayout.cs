namespace JunnCardSync;

/// <summary>
/// Where things sit on the detail screens, measured on an HONOR 200 at 2664 x 1200 and scaled to the phone in use.
/// Left and right parts of the game keep their distance from their own side of the screen.
/// </summary>
internal sealed class ScreenLayout(int width, int height)
{
    private const double BaseWidth = 2664, BaseHeight = 1200;
    private readonly double _scale = height / BaseHeight;

    public bool IsLandscape => width > height;
    /// <summary>True when the screen has the same shape as the phone the positions were measured on.</summary>
    public bool IsMeasuredShape => Math.Abs((double)width / height - BaseWidth / BaseHeight) < 0.02;

    public Area Header => Left(470, 35, 830, 102);
    public Area Title(CardKind kind) => kind == CardKind.Member ? Left(340, 1020, 1000, 1165) : Left(370, 1015, 1100, 1150);
    public Area Level(CardKind kind) => kind == CardKind.Member ? Right(1660, 155, 2130, 235) : Right(1650, 195, 2200, 285);
    public Area Powers => Right(1820, 378, 1965, 525);
    public Area Skills => Right(2000, 255, 2550, 870);
    /// <summary>Solid area whose contents change with the card.</summary>
    public Area Panel(CardKind kind) => kind == CardKind.Member ? Right(1660, 150, 2540, 860) : Right(1660, 200, 2540, 870);
    public (int X, int Y) Next => Point(2588, 588);
    public (int X, int Y) SkillSwipeFrom => Point(2250, 760);
    public (int X, int Y) SkillSwipeTo => Point(2250, 400);
    public (double X, double Y, double Radius) AwakeningStar => (width - (BaseWidth - 2480) * _scale, 190 * _scale, 18 * _scale);

    // Account screens.
    public Area TgwRank => Centre(840, 115, 1120, 245);
    public Area CharacterName => Right(1570, 175, 2230, 250);
    public Area CharacterRank => Right(1580, 335, 1730, 480);
    /// <summary>Tall enough for a title that wraps onto a second line.</summary>
    public Area BondTitle => Centre(1060, 205, 1706, 308);
    public Area BondRank => Centre(1300, 340, 1470, 515);
    /// <summary>Only the number below the "Bond Rank" label.</summary>
    public Area BondNumber => Centre(1300, 398, 1470, 512);
    /// <summary>Only the number below the "RANK" label.</summary>
    public Area CharacterNumber => Right(1612, 402, 1730, 472);
    public (int X, int Y) NextCharacter => Point(2588, 560);
    public (int X, int Y) BondsButton => Point(1771, 981);
    public (int X, int Y) BondOk => CentrePoint(1616, 1101);
    public (int X, int Y) Back => ((int)(197 * _scale), (int)(67 * _scale));
    /// <summary>The five band tabs on the Character screen.</summary>
    public (int X, int Y)[] BandTabs => [.. new double[] { 254, 389, 521, 655, 789 }.Select(y => ((int)(340 * _scale), (int)(y * _scale)))];
    public Area RewardTitle => Centre(1100, 165, 1680, 240);
    public (int X, int Y) RewardClose => CentrePoint(1384, 952);
    public (int X, int Y) FirstPortrait => CentrePoint(955, 560);
    /// <summary>The four heads on the bond page, in the order the game fills them: partners by character number.</summary>
    public (int X, int Y)[] BondHeads => [CentrePoint(1106, 566), CentrePoint(1239, 939), CentrePoint(1921, 822), CentrePoint(1915, 383)];

    private double CentreX(double x) => width / 2.0 + (x - BaseWidth / 2) * _scale;
    private (int, int) CentrePoint(double x, double y) => ((int)CentreX(x), (int)(y * _scale));
    private Area Centre(double left, double top, double right, double bottom) => new(CentreX(left), top * _scale, CentreX(right), bottom * _scale);
    private (int, int) Point(double x, double y) => ((int)(width - (BaseWidth - x) * _scale), (int)(y * _scale));
    private Area Left(double left, double top, double right, double bottom) => new(left * _scale, top * _scale, right * _scale, bottom * _scale);
    private Area Right(double left, double top, double right, double bottom) =>
        new(width - (BaseWidth - left) * _scale, top * _scale, width - (BaseWidth - right) * _scale, bottom * _scale);

    public double TextScale => 1 / _scale;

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
