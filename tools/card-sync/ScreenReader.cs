namespace JunnCardSync;

/// <summary>Cuts out the parts of a screen that matter and reads them.</summary>
internal sealed class ScreenReader(ITextReader text)
{
    // White text over artwork: keep only near-white pixels. Text on solid panels: plain inverted grey.
    private static Func<byte, byte, byte, byte> WhiteText(byte limit) => (r, g, b) => Math.Min(r, Math.Min(g, b)) > limit ? (byte)0 : (byte)255;
    private static readonly Func<byte, byte, byte, byte> Inverted = (r, g, b) => (byte)(255 - (r * 299 + g * 587 + b * 114) / 1000);

    private static readonly string[] KnownHeaders =
    [
        "Band", "Member List", "Snapshot List", "Character", "Shop", "T.G.W CARD", "Profile", "Items", BandItemWalker.Header,
        "Member Details", "Snapshot Details", AccountWalker.DetailsHeader, AccountWalker.BondsHeader
    ];

    public static string HeaderFor(CardKind kind) => kind == CardKind.Member ? "Member Details" : "Snapshot Details";

    public bool HasHeader(ScreenImage image, string header) => Similar(ReadHeader(image), header);

    public string ReadHeader(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        if (!layout.IsLandscape)
        {
            return "";
        }

        // A short title such as "Shop" is often skipped or read as "snoo", so the first reading that is a real title wins.
        Func<IReadOnlyList<TextLine>>[] ways =
        [
            () => White(image, layout, layout.Header, 2, 205), () => White(image, layout, layout.Header, 3, 205),
            () => Plain(image, layout, layout.Header, 2), () => Plain(image, layout, layout.Header, 3),
            () => White(image, layout, layout.Header, 1.5, 160), () => Plain(image, layout, layout.Header, 1.5), () => White(image, layout, layout.Header, 2, 160),
            () => White(image, layout, layout.Header, 1, 205), () => Plain(image, layout, layout.Header, 2.5), () => White(image, layout, layout.Header, 3, 160)
        ];
        string? first = null;
        foreach (var way in ways)
        {
            var read = Join(way());
            if (KnownHeaders.Any(header => Similar(read, header)))
            {
                return read;
            }

            first ??= read.Any(char.IsLetter) ? read : null;
        }

        return first ?? "";
    }

    public ScreenText ReadCard(CardKind kind, ScreenImage image, Catalog catalog)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        var title = BestTitle(kind, image, layout, catalog);
        var level = FirstReadable(Variants(image, layout, layout.Level(kind)), read => TextParsing.Level(read) is not null);
        return kind == CardKind.Snapshot
            ? new(title, level, [], [], null, layout.ReadUpgrades(kind, image))
            : new(title, level, Plain(image, layout, layout.Powers, 4), ReadSkills(image), layout.CountPetals(image), layout.ReadUpgrades(kind, image));
    }

    public string ReadTitle(CardKind kind, ScreenImage image, Catalog catalog) => BestTitle(kind, image, new(image.Width, image.Height), catalog);

    public IReadOnlyList<TextLine> ReadSkills(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        // One size can misread a level that the others get right, so more are only tried when a level is missing.
        IReadOnlyList<TextLine> best = [];
        var most = -1;
        foreach (var size in new[] { 2.5, 3, 2 })
        {
            var lines = Plain(image, layout, layout.Skills, size);
            var (live, gekiso) = TextParsing.Skills(lines);
            // After a scroll only GEKISO may be left in view, so it counts more.
            var score = (gekiso is null ? 0 : 2) + (live is null ? 0 : 1);
            if (score > most)
            {
                (best, most) = (lines, score);
            }

            if (most == 3)
            {
                break;
            }
        }

        return best;
    }

    public string ReadWhite(ScreenImage image, Area area, double scale = 3, byte limit = 205) =>
        Join(White(image, new(image.Width, image.Height), area, scale, limit));

    public string ReadPlain(ScreenImage image, Area area, double scale = 3) =>
        Join(Plain(image, new(image.Width, image.Height), area, scale));

    /// <summary>Artwork brightness varies, so the title is read at a few cut-offs and the reading that fits a real card best is kept.</summary>
    private string BestTitle(CardKind kind, ScreenImage image, ScreenLayout layout, Catalog catalog)
    {
        var best = (Text: "", Score: -1.0);
        foreach (byte limit in new byte[] { 225, 205, 240, 185 })
        {
            var read = Join(White(image, layout, layout.Title(kind), 3, limit));
            var score = catalog.Cards.Where(card => card.Kind == kind).Select(card => CardMatcher.TitleScore(read, card)).DefaultIfEmpty().Max();
            if (score > best.Score)
            {
                best = (read, score);
            }

            if (score > 0.92)
            {
                break;
            }
        }

        return best.Text;
    }

    /// <summary>The same area cleaned up in different ways, because no single way suits every background.</summary>
    private IEnumerable<string> Variants(ScreenImage image, ScreenLayout layout, Area area)
    {
        yield return Join(Plain(image, layout, area, 3));
        foreach (byte limit in new byte[] { 205, 180, 225, 160 })
        {
            yield return Join(White(image, layout, area, 3, limit));
        }

        yield return Join(Plain(image, layout, area, 2));
        yield return Join(White(image, layout, area, 2, 205));
        yield return Join(White(image, layout, area, 4, 190));
    }

    /// <summary>A rank shown with its highest value. Two readings must agree, because the slash between them is easily misread.</summary>
    public int? ReadRankOutOf(ScreenImage image, Area area, int most)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        double[] sizes = [3, 3.5, 4, 4.5];
        byte[] limits = [205, 190, 180];
        var found = new HashSet<int>();
        foreach (var size in sizes)
        {
            foreach (var limit in limits)
            {
                if (TextParsing.RankOutOf(Join(White(image, layout, area, size, limit)), most) is { } rank && !found.Add(rank))
                {
                    return rank;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The items on the Band Upgrade screen. Each column is found by the word "Enhance" on its button, the name above it
    /// says which item it is, and a level needs two readings that agree and no other reading as often.
    /// </summary>
    public IReadOnlyList<BandItemReading> ReadBandItems(ScreenImage image, IReadOnlyList<BandItem> known)
    {
        const double size = 1.5;
        const int border = 40;
        var layout = new ScreenLayout(image.Width, image.Height);
        var area = layout.EnhanceLabels;
        var scale = size * layout.TextScale;
        var labels = Plain(image, layout, area, size).SelectMany(line => line.Words).Where(word => Similar(word.Text, "Enhance"))
            .Select(word => (X: area.Left + (word.MiddleX - border) / scale, Y: area.Top + (word.MiddleY - border) / scale)).OrderBy(label => label.X).ToArray();
        var items = new List<BandItemReading>();
        foreach (var label in labels)
        {
            var item = new[] { 2.0, 3.0 }.Select(at => FindItem(Join(White(image, layout, layout.ItemName(label), at, 190)), known)).FirstOrDefault(found => found is not null);
            if (item is null || items.Any(row => row.Item == item))
            {
                continue;
            }

            var spot = layout.ItemLevel(label);
            var digits = image.InsideOutline(spot);
            var whole = new Area(0, 0, digits.Width, digits.Height);
            var votes = new[] { 1, 1.5, 2, 2.5, 3, 4 }.SelectMany(at => new[] { Join(text.Read(digits.Prepare(whole, at * layout.TextScale, (r, _, _) => r))), Join(Plain(image, layout, spot, at)) })
                .Select(read => TextParsing.LevelOnly(read, item.MostLevel)).Where(level => level is not null)
                .GroupBy(level => level).Select(group => (Level: group.Key, Count: group.Count())).OrderByDescending(group => group.Count).ToArray();
            items.Add(new(item, votes.Length > 0 && votes[0].Count > 1 && (votes.Length == 1 || votes[0].Count > votes[1].Count) ? votes[0].Level : null, layout.HasEnhanceBadge(image, label)));
        }

        return items;
    }

    internal static BandItem? FindItem(string name, IReadOnlyList<BandItem> known)
    {
        static string Letters(string value) => string.Concat(value.Normalize(System.Text.NormalizationForm.FormD).Where(letter => char.IsAsciiLetter(letter))).ToLowerInvariant();
        var read = Letters(name);
        var best = known.Select(item => (item, distance: AccountWalker.Distance(read, Letters(item.Name)))).OrderBy(pair => pair.distance).ToArray();
        return read.Length > 0 && best.Length > 0 && best[0].distance <= Letters(best[0].item.Name).Length / 5 && (best.Length == 1 || best[1].distance > best[0].distance) ? best[0].item : null;
    }

    private static string FirstReadable(IEnumerable<string> reads, Func<string, bool> readable)
    {
        string? first = null;
        foreach (var read in reads)
        {
            if (readable(read))
            {
                return read;
            }

            first ??= read;
        }

        return first ?? "";
    }

    /// <summary>
    /// The number after a label such as "Bond Rank 19". Windows skips a single digit that stands alone, so if
    /// that fails the number is shown to it three times in a row.
    /// </summary>
    public int? ReadRank(ScreenImage image, Area area, Area? numberOnly, int most)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        var labelled = Variants(image, layout, area).Select(read => TextParsing.Rank(read, most)).FirstOrDefault(rank => rank is not null);
        if (labelled is not null || numberOnly is null)
        {
            return labelled;
        }

        foreach (var (scale, limit) in new[] { (1.5, (byte)205), (1.0, (byte)205), (2.0, (byte)180), (1.5, (byte)230), (1.0, (byte)160), (2.5, (byte)205), (2.5, (byte)230), (3.0, (byte)160) })
        {
            var number = image.Prepare(numberOnly.Value, scale * layout.TextScale, WhiteText(limit), border: 6);
            if (TextParsing.RepeatedNumber(Join(text.Read(Framed(number.Repeat(3)))), most) is { } found)
            {
                return found;
            }
        }

        return Ones(image.Prepare(numberOnly.Value, layout.TextScale, WhiteText(205), border: 0)) is { } ones && ones <= most ? ones : null;
    }

    /// <summary>
    /// Windows does not read a lone "1" at all. It is the only digit in the game's font much narrower than half its
    /// height, so 1 and 11 are recognised by shape. Anything else gives null.
    /// </summary>
    internal static int? Ones(ScreenImage number, double leastHeight = 0.6)
    {
        var shapes = new List<(int Width, int Height)>();
        int start = -1, top = 0, bottom = 0;
        for (var x = 0; x <= number.Width; x++)
        {
            int first = -1, last = -1;
            for (var y = 0; x < number.Width && y < number.Height; y++)
            {
                if (number.At(x, y).R < 128)
                {
                    first = first < 0 ? y : first;
                    last = y;
                }
            }

            if (first >= 0)
            {
                (start, top, bottom) = start < 0 ? (x, first, last) : (start, Math.Min(top, first), Math.Max(bottom, last));
            }
            else if (start >= 0)
            {
                shapes.Add((x - start, bottom - top + 1));
                start = -1;
            }
        }

        return shapes.Count is 1 or 2 && shapes.All(shape => shape.Height > number.Height * leastHeight && shape.Width > shape.Height * 0.15 && shape.Width < shape.Height * 0.45)
            ? shapes.Count == 1 ? 1 : 11
            : null;
    }

    /// <summary>
    /// The selected item's name and count, such as "Member Piece (SR) x 4". The digits are first counted by their shapes,
    /// and a reading is only accepted when it has that many, because Windows may drop or cut off a digit.
    /// </summary>
    public (string Name, int Count)? ReadPiece(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        foreach (var scale in new[] { 2.0, 3.0, 2.5 })
        {
            var lines = Plain(image, layout, layout.PieceLine, scale);
            if (lines.Where(line => line.Text.Contains(')')).MaxBy(line => line.X + line.Width) is not { } last)
            {
                continue;
            }

            // The name ends at the last bracket. Recognition may have put the count in the same line.
            var full = Join(lines);
            var name = full[..(full.LastIndexOf(')') + 1)];
            var shapes = Shapes(image, layout.PieceLine, layout);
            var sign = shapes.FindLastIndex(shape => shape.IsGapBefore);
            if (sign < 0 || sign + 1 >= shapes.Count)
            {
                continue;
            }

            var digits = shapes[(sign + 1)..];
            if (TextParsing.Piece(full) is { } piece && piece.Count.ToString().Length == digits.Count)
            {
                return (name, piece.Count);
            }

            var area = layout.PieceLine with { Left = digits[0].Left - 4 * layout.Scale, Right = digits[^1].Right + 5 * layout.Scale };
            foreach (var size in new[] { 1.5, 2.0, 1.0 })
            {
                var number = image.Prepare(area, size * layout.TextScale, WhiteText(165), border: 6);
                if (TextParsing.RepeatedNumber(Join(text.Read(Framed(number.Repeat(3)))), 999999) is { } count && count.ToString().Length == digits.Count)
                {
                    return (name, count);
                }
            }

            if (Ones(image.Prepare(area, layout.TextScale, WhiteText(165), border: 0), 0.3) is { } ones)
            {
                return (name, ones);
            }
        }

        return null;
    }

    private readonly record struct Shape(double Left, double Right, bool IsGapBefore);

    /// <summary>The separate letters and digits of a line of white text. The count's "x" is the last one after a wide gap.</summary>
    private static List<Shape> Shapes(ScreenImage image, Area line, ScreenLayout layout)
    {
        var shapes = new List<Shape>();
        int start = -1;
        for (var x = (int)line.Left; x <= (int)line.Right; x++)
        {
            var ink = false;
            for (var y = (int)line.Top; x < (int)line.Right && y < (int)line.Bottom - 6 * layout.Scale && !ink; y++)
            {
                var (b, g, r) = image.At(x, y);
                ink = Math.Min(r, Math.Min(g, b)) > 165;
            }

            if (ink)
            {
                start = start < 0 ? x : start;
            }
            else if (start >= 0)
            {
                shapes.Add(new(start, x, shapes.Count > 0 && start - shapes[^1].Right > 30 * layout.Scale));
                start = -1;
            }
        }

        return shapes;
    }

    /// <summary>The 11-digit player ID. Two different readings must agree, because one wrong digit is another player.</summary>
    public string? ReadPlayerId(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        string[] reads = [.. new[] { 3.0, 4.0, 2.5 }.Select(scale => string.Concat(Join(Plain(image, layout, layout.PlayerId, scale)).Where(char.IsAsciiDigit)))];
        return reads.Where(read => GameSave.ServerFor(read) is not null).GroupBy(read => read).FirstOrDefault(group => group.Count() >= 2)?.Key;
    }

    private static ScreenImage Framed(ScreenImage image) => image.Prepare(new(0, 0, image.Width, image.Height), 1, (r, _, _) => r);

    private IReadOnlyList<TextLine> White(ScreenImage image, ScreenLayout layout, Area area, double scale, byte limit) =>
        text.Read(image.Prepare(area, scale * layout.TextScale, WhiteText(limit)));

    private IReadOnlyList<TextLine> Plain(ScreenImage image, ScreenLayout layout, Area area, double scale) =>
        text.Read(image.Prepare(area, scale * layout.TextScale, Inverted));

    private static string Join(IReadOnlyList<TextLine> lines) =>
        string.Join(" ", lines.OrderBy(line => Math.Round(line.MiddleY / 90)).ThenBy(line => line.X).Select(line => line.Text));

    /// <summary>Allows for one misread letter, or two in a longer name.</summary>
    internal static bool Similar(string read, string wanted)
    {
        static string Letters(string value) => string.Concat(value.Where(char.IsLetter)).ToLowerInvariant();
        string a = Letters(read), b = Letters(wanted);
        return a.Length > 0 && AccountWalker.Distance(a, b) <= (b.Length >= 8 ? 2 : 1);
    }
}
