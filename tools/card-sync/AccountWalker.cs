using System.Globalization;
using System.Text;

namespace JunnCardSync;

internal sealed record BondPage(string Title, int? Rank, int? LeftRank, int? RightRank);

internal interface IAccountScreens
{
    bool Shows(ScreenImage image, string header);
    string CharacterName(ScreenImage image);
    int? CharacterRank(ScreenImage image);
    /// <summary>Null when this is not a bond page.</summary>
    BondPage? Bond(ScreenImage image);
}

internal sealed class AccountScreens(ScreenReader reader) : IAccountScreens
{
    public const int MostRank = 50, MostTgw = 21;
    private static ScreenLayout At(ScreenImage image) => new(image.Width, image.Height);

    public bool Shows(ScreenImage image, string header) => reader.HasHeader(image, header);
    public string CharacterName(ScreenImage image) => reader.ReadPlain(image, At(image).CharacterName);
    public int? CharacterRank(ScreenImage image) => reader.ReadRank(image, At(image).CharacterRank, MostRank);
    public int? TgwRank(ScreenImage image) => reader.ReadRank(image, At(image).TgwRank, MostTgw);

    public BondPage? Bond(ScreenImage image)
    {
        var title = reader.ReadWhite(image, At(image).BondTitle);
        return title.Contains('&')
            ? new(title, reader.ReadRank(image, At(image).BondRank, MostRank), reader.ReadRank(image, At(image).BondLeftRank, MostRank), reader.ReadRank(image, At(image).BondRightRank, MostRank))
            : null;
    }
}

internal sealed record AccountResult(bool Finished, string Message);

/// <summary>
/// Visits every character from the Character Details screen and, when asked, each bond once. It checks which
/// screen is showing before every tap and never presses reward, story or shop buttons.
/// </summary>
internal sealed class AccountWalker(IPhone phone, IAccountScreens screens, Catalog catalog, Action<TimeSpan> wait)
{
    public const string DetailsHeader = "Character Details", BondsHeader = "Select Bond";
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1.8), Retry = TimeSpan.FromSeconds(2);

    public AccountResult Run(bool withBonds, AccountBonuses bonuses, Func<bool> stop, Action<string> log)
    {
        var visited = new HashSet<int>();
        int? first = null;
        for (var step = 0; step < 60; step++)
        {
            if (stop())
            {
                return new(false, "Stopped.");
            }

            if (WaitFor(DetailsHeader) is not { } page)
            {
                return new(false, $"The {DetailsHeader} screen did not show.");
            }

            var layout = new ScreenLayout(page.Width, page.Height);
            var name = screens.CharacterName(page);
            if (FindCharacter(name, catalog.Characters) is { } character)
            {
                if (character.Id == first)
                {
                    return new(true, $"Back at {character.Name}: {visited.Count} characters, {bonuses.BondRanks.Count} bonds.");
                }

                first ??= character.Id;
                if (visited.Add(character.Id))
                {
                    if (screens.CharacterRank(page) is { } rank)
                    {
                        bonuses.CharacterRanks[character.Id] = rank;
                    }
                    else
                    {
                        log($"{character.Name}: rank not read.");
                    }

                    if (withBonds && !ReadBonds(character, layout, bonuses, stop, log))
                    {
                        return new(false, stop() ? "Stopped." : "The bond screens did not behave as expected, so the run stopped.");
                    }
                }
            }
            else
            {
                log($"Character name not recognised: \"{name}\".");
            }

            phone.Tap(layout.NextCharacter.X, layout.NextCharacter.Y);
            wait(Settle);
        }

        return new(false, "The characters did not loop back to the first one.");
    }

    private bool ReadBonds(Character character, ScreenLayout layout, AccountBonuses bonuses, Func<bool> stop, Action<string> log)
    {
        var own = catalog.Bonds.Where(bond => bond.First == character.Id || bond.Second == character.Id).OrderBy(bond => bond.PartnerOf(character.Id)).ToArray();
        if (own.Length != layout.BondHeads.Length || own.All(bond => bonuses.BondRanks.ContainsKey(bond.Id)))
        {
            return true;
        }

        phone.Tap(layout.BondsButton.X, layout.BondsButton.Y);
        wait(Settle);
        if (WaitFor(BondsHeader) is null)
        {
            return false;
        }

        for (var head = 0; head < own.Length; head++)
        {
            if (bonuses.BondRanks.ContainsKey(own[head].Id))
            {
                continue;
            }

            if (stop())
            {
                return false;
            }

            phone.Tap(layout.BondHeads[head].X, layout.BondHeads[head].Y);
            wait(Settle);
            if (WaitForBond() is not { } page)
            {
                return false;
            }

            // The title says who this is, so a changed head order cannot put a rank on the wrong pair.
            var partner = FindPartner(page.Title, character, own, catalog.Characters);
            var bond = own.FirstOrDefault(candidate => partner is not null && candidate.PartnerOf(character.Id) == partner.Id);
            if (bond is null || page.Rank is null)
            {
                log($"Bond not read: \"{page.Title}\".");
            }
            else
            {
                bonuses.BondRanks[bond.Id] = page.Rank.Value;
            }

            phone.Tap(layout.BondOk.X, layout.BondOk.Y);
            wait(Settle);
            if (WaitFor(BondsHeader) is null)
            {
                return false;
            }
        }

        phone.Tap(layout.Back.X, layout.Back.Y);
        wait(Settle);
        return true;
    }

    private ScreenImage? WaitFor(string header) => Poll(image => screens.Shows(image, header) ? image : null);
    private BondPage? WaitForBond() => Poll(screens.Bond);

    private T? Poll<T>(Func<ScreenImage, T?> read) where T : class
    {
        for (var check = 0; check < 12 && phone.IsGameInFront(); check++)
        {
            if (read(phone.Capture()) is { } found)
            {
                return found;
            }

            wait(Retry);
        }

        return null;
    }

    internal static Character? FindCharacter(string text, IReadOnlyList<Character> characters)
    {
        var best = characters.Select(character => (character, distance: Distance(Plain(text), Plain(character.Name)))).OrderBy(pair => pair.distance).FirstOrDefault();
        return best.character is not null && best.distance <= Plain(best.character.Name).Length / 5 ? best.character : null;
    }

    /// <summary>Bond titles use one short name per character, such as "Anon &amp; Taki".</summary>
    internal static Character? FindPartner(string title, Character self, IReadOnlyList<Bond> bonds, IReadOnlyList<Character> characters)
    {
        var sides = title.Split('&').Select(Plain).Where(side => side.Length > 0).ToArray();
        if (sides.Length != 2)
        {
            return null;
        }

        static bool Names(string side, Character character) =>
            character.Name.Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries).Select(Plain).Any(part => Distance(side, part) <= part.Length / 5);
        var other = Names(sides[0], self) ? sides[1] : Names(sides[1], self) ? sides[0] : null;
        var found = other is null ? [] : characters.Where(character => bonds.Any(bond => bond.PartnerOf(self.Id) == character.Id) && Names(other, character)).ToArray();
        return found.Length == 1 ? found[0] : null;
    }

    private static string Plain(string text) =>
        string.Concat(text.Normalize(NormalizationForm.FormD).Where(letter => char.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark && char.IsLetter(letter))).ToLowerInvariant();

    internal static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                (corner, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1)));
            }
        }

        return row[^1];
    }
}
