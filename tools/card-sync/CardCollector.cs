namespace JunnCardSync;

/// <summary>Reads each card the walker stops at and keeps its screenshot for the correction page.</summary>
internal sealed class CardCollector(IPhone phone, ScreenReader reader, Catalog catalog, string folder, Action<TimeSpan> wait)
{
    public List<CardReading> Readings { get; } = [];

    public static string ImageName(CardReading reading) => $"{reading.Kind.ToString().ToLowerInvariant()}-{reading.Index + 1:000}.png";

    public CardReading Add(CardKind kind, int index, ScreenImage image)
    {
        var text = reader.ReadCard(kind, image, catalog);
        if (kind == CardKind.Member && TextParsing.Skills(text.Skills) is { Live: not null, Gekiso: null } && ReadHiddenGekiso(image) is { } hidden)
        {
            // Keep the LIVE lines from the first picture and the GEKISO lines from the scrolled one, far apart so they cannot mix.
            text = text with { Skills = [.. text.Skills, .. hidden.Select(line => line with { Y = line.Y + 100000 })] };
        }

        var reading = ReadingBuilder.Build(kind, index, text, catalog);
        if (image.Png is { } png)
        {
            File.WriteAllBytes(Path.Combine(folder, ImageName(reading)), png);
        }

        Readings.Add(reading);
        return reading;
    }

    /// <summary>A long leader skill pushes the GEKISO level below the edge, so the skill box is scrolled a little.</summary>
    private IReadOnlyList<TextLine>? ReadHiddenGekiso(ScreenImage image)
    {
        var layout = new ScreenLayout(image.Width, image.Height);
        phone.Swipe(layout.SkillSwipeFrom.X, layout.SkillSwipeFrom.Y, layout.SkillSwipeTo.X, layout.SkillSwipeTo.Y, 500);
        wait(TimeSpan.FromSeconds(1));
        var scrolled = phone.Capture();
        if (!reader.HasHeader(scrolled, ScreenReader.HeaderFor(CardKind.Member)))
        {
            return null;
        }

        var lines = reader.ReadSkills(scrolled);
        return TextParsing.Skills(lines).Gekiso is null ? null : lines.Where(line => !line.Text.Contains("LIVE", StringComparison.Ordinal)).ToArray();
    }
}
