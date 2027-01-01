namespace JunnCardSync;

internal sealed record CardMatch(CatalogCard? Card, bool Certain, string Reason);

/// <summary>
/// Identifies a card from its title and name, and for members also from the proportions of its three power
/// values. Those proportions stay the same as a card grows and differ between almost all cards.
/// </summary>
internal static class CardMatcher
{
    private const double TitleStrong = 0.75;
    private const double TitleUsable = 0.4;
    private const double TitleMargin = 0.12;
    private const double PowerExact = 0.0006;
    private const double PowerMargin = 0.0004;

    public static CardMatch Match(CardKind kind, string title, int[]? powers, Catalog catalog)
    {
        var cards = catalog.Cards.Where(card => card.Kind == kind).ToArray();
        var byTitle = cards.Select(card => (card, score: TitleScore(title, card))).OrderByDescending(pair => pair.score).Take(2).ToArray();
        if (byTitle.Length == 0)
        {
            return new CardMatch(null, false, "No cards are loaded.");
        }

        var best = byTitle[0];
        var margin = byTitle.Length > 1 ? best.score - byTitle[1].score : 1;
        var byPower = kind == CardKind.Member && powers is not null ? ByPower(powers, cards) : null;
        if (byPower is not null)
        {
            var score = TitleScore(title, byPower);
            if (byPower == best.card || score >= TitleUsable || best.score < TitleStrong)
            {
                return new CardMatch(byPower, score >= TitleUsable, "Matched by its power values only; the title was not readable.");
            }

            return new CardMatch(best.card, false, $"Title says \"{best.card.Title}\" but the power values fit \"{byPower.Title}\".");
        }

        if (best.score >= TitleStrong && margin >= TitleMargin)
        {
            return new CardMatch(best.card, true, "");
        }

        return best.score >= TitleUsable
            ? new CardMatch(best.card, false, "The title was hard to read.")
            : new CardMatch(null, false, "The card could not be recognised.");
    }

    private static CatalogCard? ByPower(int[] powers, IReadOnlyList<CatalogCard> cards)
    {
        var fits = new List<(double Error, CatalogCard Card)>();
        foreach (var option in WithoutStrayDigits(powers))
        {
            double total = option.Sum();
            fits.AddRange(cards.Select(card =>
            {
                double max = card.Pfm + card.Tec + card.Vis;
                return (Math.Abs(option[0] / total - card.Pfm / max) + Math.Abs(option[1] / total - card.Tec / max) + Math.Abs(option[2] / total - card.Vis / max), card);
            }));
        }

        var ranked = fits.GroupBy(fit => fit.Card).Select(group => (Error: group.Min(fit => fit.Error), Card: group.Key)).OrderBy(fit => fit.Error).Take(2).ToArray();
        return ranked.Length > 0 && ranked[0].Error <= PowerExact && (ranked.Length == 1 || ranked[1].Error - ranked[0].Error >= PowerMargin)
            ? ranked[0].Card
            : null;
    }

    /// <summary>Recognition sometimes adds one extra digit at the end of a value.</summary>
    private static IEnumerable<int[]> WithoutStrayDigits(int[] powers)
    {
        for (var mask = 0; mask < 8; mask++)
        {
            var option = powers.Select((value, index) => (mask & (1 << index)) == 0 ? value : value / 10).ToArray();
            if (option.All(value => value > 0))
            {
                yield return option;
            }
        }
    }

    internal static double TitleScore(string text, CatalogCard card)
    {
        var read = Pairs(text);
        var wanted = Pairs(card.Title + card.Name);
        var total = read.Values.Sum() + wanted.Values.Sum();
        return total == 0 ? 0 : 2.0 * read.Sum(pair => Math.Min(pair.Value, wanted.GetValueOrDefault(pair.Key))) / total;
    }

    private static Dictionary<string, int> Pairs(string text)
    {
        var letters = string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        return Enumerable.Range(0, Math.Max(0, letters.Length - 1)).GroupBy(index => letters.Substring(index, 2))
            .ToDictionary(group => group.Key, group => group.Count());
    }
}
