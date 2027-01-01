namespace JunnCardSync;

/// <summary>Cuts out the parts of a screen that matter and reads them.</summary>
internal sealed class ScreenReader(ITextReader text)
{
    // White text over artwork: keep only near-white pixels. Text on solid panels: plain inverted grey.
    private static Func<byte, byte, byte, byte> WhiteText(byte limit) => (r, g, b) => Math.Min(r, Math.Min(g, b)) > limit ? (byte)0 : (byte)255;
    private static readonly Func<byte, byte, byte, byte> Inverted = (r, g, b) => (byte)(255 - (r * 299 + g * 587 + b * 114) / 1000);

    public static string HeaderFor(CardKind kind) => kind == CardKind.Member ? "Member Details" : "Snapshot Details";

    public bool HasHeader(ScreenImage image, string header)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        return layout.IsLandscape && Similar(Join(White(image, layout, layout.Header, 2, 205)), header);
    }

    public ScreenText ReadCard(CardKind kind, ScreenImage image, Catalog catalog)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        var title = BestTitle(kind, image, layout, catalog);
        var level = FirstReadable(Variants(image, layout, layout.Level(kind)), read => TextParsing.Level(read) is not null);
        return kind == CardKind.Snapshot
            ? new(title, level, [], [], null)
            : new(title, level, Plain(image, layout, layout.Powers, 4), ReadSkills(image), layout.CountPetals(image));
    }

    public IReadOnlyList<TextLine> ReadSkills(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        return Plain(image, layout, layout.Skills, 2.5);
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

        foreach (var (scale, limit) in new[] { (1.5, (byte)205), (1.0, (byte)205), (2.0, (byte)180), (1.5, (byte)230), (1.0, (byte)160) })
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
    internal static int? Ones(ScreenImage number)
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

        return shapes.Count is 1 or 2 && shapes.All(shape => shape.Height > number.Height * 0.6 && shape.Width > shape.Height * 0.15 && shape.Width < shape.Height * 0.45)
            ? shapes.Count == 1 ? 1 : 11
            : null;
    }

    private static ScreenImage Framed(ScreenImage image) => image.Prepare(new(0, 0, image.Width, image.Height), 1, (r, _, _) => r);

    private IReadOnlyList<TextLine> White(ScreenImage image, ScreenLayout layout, Area area, double scale, byte limit) =>
        text.Read(image.Prepare(area, scale * layout.TextScale, WhiteText(limit)));

    private IReadOnlyList<TextLine> Plain(ScreenImage image, ScreenLayout layout, Area area, double scale) =>
        text.Read(image.Prepare(area, scale * layout.TextScale, Inverted));

    private static string Join(IReadOnlyList<TextLine> lines) =>
        string.Join(" ", lines.OrderBy(line => Math.Round(line.MiddleY / 90)).ThenBy(line => line.X).Select(line => line.Text));

    /// <summary>Allows for a couple of misread letters.</summary>
    internal static bool Similar(string read, string wanted)
    {
        static string Letters(string value) => string.Concat(value.Where(char.IsLetter)).ToLowerInvariant();
        string a = Letters(read), b = Letters(wanted);
        return a.Length > 0 && AccountWalker.Distance(a, b) <= 2;
    }
}
