namespace JunnCardSync;

/// <summary>
/// What the game marks as possible right now, with a red "!" on a card's buttons. Training and skills are left out:
/// they only need common materials, so nearly every card has them. An Awaken badge can also come from general or band
/// pieces instead of the card's own. That is kept apart, and a birthday card starts there until its pieces are counted.
/// </summary>
internal enum Upgrade { Awaken, LimitBreak, Level, GeneralPieces }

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
    /// <summary>Only for showing to the user. Card Sync never upgrades anything.</summary>
    public IReadOnlyList<Upgrade> Upgrades { get; set; } = [];
    /// <summary>General and band pieces the player has for this card, when they were counted.</summary>
    public int? OtherPieces { get; set; }
    public int? NeededPieces { get; set; }
    public bool Skip { get; set; }
    /// <summary>The user looked at this card's notes and saved it.</summary>
    public bool Checked { get; set; }
    public List<string> Notes { get; init; } = [];
}

internal sealed record ScreenText(
    string Title, string LevelRow, IReadOnlyList<TextLine> Powers, IReadOnlyList<TextLine> Skills, int? AwakeningPetals, IReadOnlyList<Upgrade>? Upgrades = null);

internal static class ReadingBuilder
{
    private const int BirthdayRarity = 20;

    public static CardReading Build(CardKind kind, int index, ScreenText text, Catalog catalog)
    {
        var match = CardMatcher.Match(kind, text.Title, TextParsing.Powers(text.Powers), catalog);
        var reading = new CardReading
        {
            Kind = kind, Index = index, CardId = match.Card?.Id,
            Upgrades = [.. (text.Upgrades ?? []).Select(upgrade => upgrade == Upgrade.Awaken && match.Card?.Rarity == BirthdayRarity ? Upgrade.GeneralPieces : upgrade)]
        };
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
