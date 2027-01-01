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

    /// <summary>A whole number at the end of a label such as "Bond Rank 19", or null.</summary>
    public int? ReadRank(ScreenImage image, Area area, int most)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        var read = FirstReadable(Variants(image, layout, area), text => TextParsing.Rank(text, most) is not null);
        return TextParsing.Rank(read, most);
    }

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
