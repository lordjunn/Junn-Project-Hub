namespace JunnCardSync;

/// <summary>One card as read from the screen. Values are null when they could not be read.</summary>
internal sealed class CardReading
{
    public required CardKind Kind { get; init; }
    public required int Index { get; init; }
    public int? CardId { get; set; }
    public int? Level { get; set; }
    /// <summary>Training stage for members.</summary>
    public int? Training { get; set; }
    /// <summary>Awakening for members, limit break for snapshots.</summary>
    public int? Rank { get; set; }
    public int? LiveSkill { get; set; }
    public int? GekisoSkill { get; set; }
    public bool Skip { get; set; }
    public List<string> Notes { get; init; } = [];
}

internal sealed record ScreenText(
    string Title, string LevelRow, IReadOnlyList<TextLine> Powers, IReadOnlyList<TextLine> Skills, int? AwakeningPetals);

internal static class ReadingBuilder
{
    public static CardReading Build(CardKind kind, int index, ScreenText text, Catalog catalog)
    {
        var match = CardMatcher.Match(kind, text.Title, TextParsing.Powers(text.Powers), catalog);
        var reading = new CardReading { Kind = kind, Index = index, CardId = match.Card?.Id };
        if (!match.Certain)
        {
            reading.Notes.Add(match.Reason);
        }

        var level = TextParsing.Level(text.LevelRow);
        reading.Level = level?.Level;
        var stage = match.Card is not null && level is not null ? catalog.StageForCap(match.Card, level.Value.Cap) : null;
        if (level is null)
        {
            reading.Notes.Add("The level was not read.");
        }
        else if (match.Card is not null && stage is null)
        {
            reading.Notes.Add($"Level cap {level.Value.Cap} does not fit this card.");
        }

        if (kind == CardKind.Snapshot)
        {
            reading.Rank = stage;
            return reading;
        }

        reading.Training = stage;
        reading.Rank = text.AwakeningPetals is >= 1 and <= 5 ? text.AwakeningPetals : null;
        (reading.LiveSkill, reading.GekisoSkill) = TextParsing.Skills(text.Skills);
        if (reading.Rank is null) reading.Notes.Add("Awakening was not read.");
        if (reading.LiveSkill is null) reading.Notes.Add("The LIVE skill level was not read.");
        if (reading.GekisoSkill is null) reading.Notes.Add("The GEKISO skill level was not read.");
        return reading;
    }

    /// <summary>Adds a note to every card that was recognised as the same card twice.</summary>
    public static void FlagRepeats(IEnumerable<CardReading> readings)
    {
        foreach (var group in readings.Where(reading => reading.CardId is not null).GroupBy(reading => (reading.Kind, reading.CardId)).Where(group => group.Count() > 1))
        {
            foreach (var reading in group)
            {
                reading.Notes.Add("Another card was recognised as this one too.");
            }
        }
    }
}
