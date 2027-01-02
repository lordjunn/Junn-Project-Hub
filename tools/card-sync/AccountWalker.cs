using System.Globalization;
using System.Text;

namespace JunnCardSync;

internal sealed record BondPage(string Title, int? Rank);

internal interface IAccountScreens
{
    bool Shows(ScreenImage image, string header);
    /// <summary>True for the "Claim Rewards" box that the game opens by itself when a character has a waiting reward.</summary>
    bool IsRewardBox(ScreenImage image);
    /// <summary>
    /// The OK button of the two messages that can follow a claimed reward: "Rank Up", and the list of items that the new
    /// rank gave. Null when neither is showing. The list must say that the items "have been claimed" already.
    /// </summary>
    (int X, int Y)? RankUpOk(ScreenImage image);
    string CharacterName(ScreenImage image);
    int? CharacterRank(ScreenImage image);
    /// <summary>Null when this is not a bond page.</summary>
    BondPage? Bond(ScreenImage image);
}

internal sealed class AccountScreens(ScreenReader reader) : IAccountScreens, IGameScreens, IPieceScreens, IBandItemScreens
{
    public const int MostRank = 50, MostTgw = 21;
    private static ScreenLayout At(ScreenImage image) => new(image.Width, image.Height);

    public bool Shows(ScreenImage image, string header) => reader.HasHeader(image, header);
    public bool IsRewardBox(ScreenImage image) => ScreenReader.Similar(reader.ReadPlain(image, At(image).RewardTitle), "Claim Rewards");
    public (int X, int Y)? RankUpOk(ScreenImage image) =>
        new byte[] { 205, 180, 150 }.Any(limit => ScreenReader.Similar(reader.ReadWhite(image, At(image).RankUpTitle, 2, limit), "RANK UP"))
            ? At(image).BlueButton(image, At(image).RankUpButton)
            : ScreenReader.Similar(reader.ReadPlain(image, At(image).ClaimedText, 2), "The following items have been claimed") ? At(image).NewsClose : null;
    public string CharacterName(ScreenImage image) => reader.ReadPlain(image, At(image).CharacterName);
    public int? CharacterRank(ScreenImage image) => reader.ReadRank(image, At(image).CharacterRank, At(image).CharacterNumber, MostRank);
    public string Header(ScreenImage image) => reader.ReadHeader(image);

    /// <summary>The scene on Home changes, so it is recognised by its fixed parts: the labels along the bottom and the rank badge.</summary>
    public bool IsHome(ScreenImage image)
    {
        var labels = reader.ReadWhite(image, At(image).HomeLabels, 2).ToUpperInvariant();
        var found = new[] { "GACHA", "SHOP", "STORY", "BAND" }.Count(labels.Contains);
        return found >= 2 || (found == 1 && reader.ReadWhite(image, At(image).HomeRank, 2).Contains("RANK", StringComparison.OrdinalIgnoreCase));
    }

    public bool IsTitleScreen(ScreenImage image) => new byte[] { 205, 230, 180 }.Any(limit => ScreenReader.Similar(reader.ReadWhite(image, At(image).TitleText, 2, limit), "TAP TO START"));

    public bool IsNewsBox(ScreenImage image) => ScreenReader.Similar(reader.ReadWhite(image, At(image).NewsTitle, 2), "News") && reader.ReadPlain(image, At(image).NewsCloseText).Contains("Close", StringComparison.OrdinalIgnoreCase);

    public bool IsTrailer(ScreenImage image) => ScreenReader.Similar(reader.ReadPlain(image, At(image).SkipText), "Skip");

    /// <summary>The words fade in and out, so several cut-offs are tried.</summary>
    public bool IsNotice(ScreenImage image) => new byte[] { 205, 230, 180, 150 }.Any(limit => ScreenReader.Similar(reader.ReadWhite(image, At(image).NoticeText, 2, limit), "TAP TO NEXT"));

    public bool IsMenu(ScreenImage image) => ScreenReader.Similar(reader.ReadPlain(image, At(image).MenuTitle), "Menu");

    /// <summary>Items is open on its Piece tab: the selected item is a member, band or universal piece.</summary>
    public bool IsPieceList(ScreenImage image) => Shows(image, "Items") && reader.ReadPlain(image, At(image).PieceType).Contains("Piece", StringComparison.OrdinalIgnoreCase);

    public (string Name, int Count)? SelectedPiece(ScreenImage image) => reader.ReadPiece(image);

    public string? PlayerId(ScreenImage image) => reader.ReadPlayerId(image);

    public int? TgwRank(ScreenImage image) => reader.ReadRankOutOf(image, At(image).TgwRank, MostTgw);

    public IReadOnlyList<BandItemReading> BandItems(ScreenImage image, IReadOnlyList<BandItem> known) => reader.ReadBandItems(image, known);

    public BondPage? Bond(ScreenImage image)
    {
        var title = reader.ReadWhite(image, At(image).BondTitle);
        return title.Contains('&')
            ? new(title, reader.ReadRank(image, At(image).BondRank, At(image).BondNumber, MostRank))
            : null;
    }
}

internal sealed record AccountResult(bool Finished, string Message);

/// <summary>
/// Starts on the Character screen, goes through the band tabs, and visits every character. The next arrow only
/// loops within one band. When asked, it also opens each bond once. It checks which screen is showing before
/// every tap and never presses reward, story or shop buttons.
/// </summary>
internal sealed class AccountWalker(IPhone phone, IAccountScreens screens, Catalog catalog, Action<TimeSpan> wait)
{
    public const string ListHeader = "Character", DetailsHeader = "Character Details", BondsHeader = "Select Bond";
    private const int MostInBand = 12;
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1.8), Retry = TimeSpan.FromSeconds(2);

    public AccountResult Run(bool withBonds, AccountBonuses bonuses, Func<bool> stop, Action<string> log)
    {
        if (WaitFor(ListHeader) is not { } page)
        {
            return new(false, $"The {ListHeader} screen did not show.");
        }

        var layout = new ScreenLayout(page.Width, page.Height);
        var visited = new HashSet<int>();
        for (var tab = 0; tab < layout.BandTabs.Length; tab++)
        {
            Tap(layout.BandTabs[tab]);
            if (WaitFor(ListHeader) is null)
            {
                return new(false, $"The {ListHeader} screen did not show.");
            }

            Tap(layout.FirstPortrait);
            if (Band(layout, withBonds, bonuses, visited, stop, log) is { } problem)
            {
                return new(false, problem);
            }

            log($"Band {tab + 1} of {layout.BandTabs.Length} done.");
            Tap(layout.Back);
            if (WaitFor(ListHeader) is null)
            {
                return new(false, $"The {ListHeader} screen did not show.");
            }
        }

        return new(true, $"Done: {visited.Count} characters, {bonuses.BondRanks.Count} bonds.");
    }

    /// <summary>Goes through one band and ends on its Character Details screen. Returns a message if it had to stop.</summary>
    private string? Band(ScreenLayout layout, bool withBonds, AccountBonuses bonuses, HashSet<int> visited, Func<bool> stop, Action<string> log)
    {
        for (var step = 0; step < MostInBand; step++)
        {
            if (stop())
            {
                return "Stopped.";
            }

            if (WaitForDetails(layout, log) is not { } page)
            {
                return $"The {DetailsHeader} screen did not show.";
            }

            var name = screens.CharacterName(page);
            if (FindCharacter(name, catalog.Characters) is { } character)
            {
                if (!visited.Add(character.Id))
                {
                    return null;
                }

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
                    return stop() ? "Stopped." : "The bond screens did not behave as expected, so the run stopped.";
                }
            }
            else
            {
                log($"Character name not recognised: \"{name}\".");
            }

            Tap(layout.NextCharacter);
        }

        return "The characters did not loop back to the first one.";
    }

    private void Tap((int X, int Y) place)
    {
        phone.Tap(place.X, place.Y);
        wait(Settle);
    }

    private bool ReadBonds(Character character, ScreenLayout layout, AccountBonuses bonuses, Func<bool> stop, Action<string> log)
    {
        var own = catalog.Bonds.Where(bond => bond.First == character.Id || bond.Second == character.Id).OrderBy(bond => bond.PartnerOf(character.Id)).ToArray();
        if (own.Length != layout.BondHeads.Length || own.All(bond => bonuses.BondRanks.ContainsKey(bond.Id)))
        {
            return true;
        }

        Tap(layout.BondsButton);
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

            Tap(layout.BondHeads[head]);
            if (WaitForBond() is not { } page)
            {
                return false;
            }

            // The title says who this is, so a changed head order cannot put a rank on the wrong pair.
            var partner = FindPartner(page.Title, character, own, catalog.Characters);
            var bond = own.FirstOrDefault(candidate => partner is not null && candidate.PartnerOf(character.Id) == partner.Id);
            if (bond is null)
            {
                log($"Bond names not recognised: \"{page.Title}\".");
            }
            else if (page.Rank is null)
            {
                log($"Bond rank not read: {page.Title}.");
            }
            else
            {
                bonuses.BondRanks[bond.Id] = page.Rank.Value;
            }

            Tap(layout.BondOk);
            if (WaitFor(BondsHeader) is null)
            {
                return false;
            }
        }

        Tap(layout.Back);
        return true;
    }

    private ScreenImage? WaitFor(string header) => Poll(image => screens.Shows(image, header) ? image : null);

    /// <summary>
    /// Opening a character can make the game claim a waiting reward by itself, which can also raise the character's rank.
    /// Only the messages about that are closed, and only here.
    /// </summary>
    private ScreenImage? WaitForDetails(ScreenLayout layout, Action<string> log) => Poll(image =>
    {
        if (screens.Shows(image, DetailsHeader))
        {
            return image;
        }

        if (screens.IsRewardBox(image))
        {
            log("The game claimed a waiting character reward when the page opened. Closing its message.");
            Tap(layout.RewardClose);
        }
        else if (screens.RankUpOk(image) is { } ok)
        {
            log("That reward raised the character's rank. Closing the message about it.");
            Tap(ok);
        }

        return null;
    });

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
        var sides = title.Split('&').Select(LookAlike).Where(side => side.Length > 0).ToArray();
        if (sides.Length != 2)
        {
            return null;
        }

        static bool Names(string side, Character character) =>
            character.Name.Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries).Select(LookAlike).Any(part => Distance(side, part) <= part.Length / 5);
        var other = Names(sides[0], self) ? sides[1] : Names(sides[1], self) ? sides[0] : null;
        var found = other is null ? [] : characters.Where(character => bonds.Any(bond => bond.PartnerOf(self.Id) == character.Id) && Names(other, character)).ToArray();
        return found.Length == 1 ? found[0] : null;
    }

    /// <summary>Gives letters that are often confused the same spelling, for example "Umiri" and "IJrnirj".</summary>
    private static string LookAlike(string text) => Plain(text).Replace("ij", "u").Replace("rn", "m").Replace('j', 'i').Replace('l', 'i');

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
