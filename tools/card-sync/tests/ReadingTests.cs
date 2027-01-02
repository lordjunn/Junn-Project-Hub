using System.Text.Json;
using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class ReadingTests
{
    // Invented cards and tables. Nothing here comes from a real account.
    internal static readonly Catalog Cards = new(
        [
            new(CardKind.Member, 1, "Morning Encore", "Aoi Tanaka", 3, 2, 1, 20000, 15000, 16000),
            new(CardKind.Member, 2, "Morning Encore", "Hina Mori", 3, 2, 1, 15000, 20000, 16000),
            new(CardKind.Member, 3, "Paper Lanterns", "Aoi Tanaka", 2, 1, 1, 9000, 9500, 12000),
            new(CardKind.Snapshot, 1, "Rooftop Lunch", "Hina Mori", 3, 2, 2, 2000, 1500, 1600)
        ],
        [new(2, 1, 0), new(2, 55, 250000), new(2, 60, 300000), new(1, 70, 400000)],
        [new(2, 1, 0), new(2, 50, 190000)],
        [new(3, 1, 40), new(3, 2, 50), new(3, 3, 60), new(2, 5, 70)],
        [new(2, 1, 40), new(2, 2, 50)])
    {
        CharacterRankExp = new Dictionary<int, long> { [1] = 0, [12] = 21 },
        BondRankExp = new Dictionary<int, long> { [1] = 0, [9] = 130000 },
        BandItems = [new(11, "Aoi's Triangle", 1, 1, 30, 1), new(12, "Hina's Kazoo", 1, 2, 30, 2), new(21, "Mio's Kazoo", 2, 1, 20)]
    };

    private static TextLine At(string text, double y, double x = 0, double height = 30) => new(text, x, y, 100, height);

    private static readonly TextLine[] GoodSkills =
        [At("Leader Skill", 20), At("Lv. 4/5", 22, 400), At("LIVE Skill", 200), At("Lv. 2/5", 203, 400), At("GEKISO Skill", 410), At("Lv. 3/5", 412, 400)];

    [Theory]
    [InlineData("Lv.60 /60 Training", 60, 60)]
    [InlineData("Lv.60160 Training", 60, 60)]
    [InlineData("Lv. 1/40", 1, 40)]
    [InlineData("Lv.1140", 1, 40)]
    public void ReadsLevelAndCap(string text, int level, int cap) => Assert.Equal((level, cap), TextParsing.Level(text));

    [Theory]
    [InlineData("Lv.61/60")]
    [InlineData("Lv.60/65")]
    [InlineData("Training")]
    [InlineData("Lv.0/60")]
    public void RejectsImpossibleLevels(string text) => Assert.Null(TextParsing.Level(text));

    [Theory]
    [InlineData("Bond Rank 19", 50, 19)]
    [InlineData("RANK 7/21", 21, 7)]
    [InlineData("RANK 7121", 21, null)]
    [InlineData("Bond Rank l9", 50, 19)]
    [InlineData("Bond Rank 2 1", 50, 21)]
    [InlineData("Bond Rank Il", 50, 11)]
    [InlineData("Bond Rank Taki", 50, null)]
    [InlineData("Bond Rank 60", 50, null)]
    [InlineData("RANK", 50, null)]
    public void ReadsRanks(string text, int most, int? rank) => Assert.Equal(rank, TextParsing.Rank(text, most));

    [Theory]
    [InlineData("777", 7)]
    [InlineData("1 l I", 1)]
    [InlineData("191919", 19)]
    [InlineData("77", null)]
    [InlineData("717", null)]
    [InlineData("606060", null)]
    [InlineData("150150150", null)]
    public void ANumberShownThreeTimesMustAgree(string text, int? number) => Assert.Equal(number, TextParsing.RepeatedNumber(text, 50));

    [Theory]
    [InlineData(1, 31)]
    [InlineData(11, 31, 31)]
    [InlineData(null, 54)]
    [InlineData(null, 31, 54)]
    [InlineData(null, 31, 31, 31)]
    [InlineData(null)]
    public void OnlyNarrowShapesAreOnes(int? number, params int[] widths)
    {
        var pixels = new byte[170 * 114 * 4];
        Array.Fill(pixels, (byte)255);
        var x = 10;
        foreach (var width in widths)
        {
            for (var y = 4; y < 94; y++)
            {
                Array.Fill(pixels, (byte)0, (y * 170 + x) * 4, width * 4);
            }

            x += width + 8;
        }

        Assert.Equal(number, ScreenReader.Ones(new(170, 114, pixels)));
    }

    [Fact]
    public void ReadsBothSkillLevelsFromTheirOwnHeadings() => Assert.Equal((2, 3), TextParsing.Skills(GoodSkills));

    [Fact]
    public void LeavesGekisoEmptyWhenItsHeadingIsOffScreen() =>
        Assert.Equal((2, (int?)null), TextParsing.Skills([.. GoodSkills.Take(4)]));

    [Fact]
    public void SkillDescriptionMentioningLiveIsNotTheHeading() =>
        Assert.Equal(((int?)null, (int?)null), TextParsing.Skills([At("When the member activates a LIVE Skill", 200), At("Lv. 2/5", 203, 400)]));

    [Fact]
    public void SameTitleIsSeparatedByName() => Assert.Equal(2, CardMatcher.Match(CardKind.Member, "Morning Encore Hina Mori", null, Cards).Card!.Id);

    [Fact]
    public void PowerValuesIdentifyACardWithAnUnreadableTitle()
    {
        var match = CardMatcher.Match(CardKind.Member, "", [18500, 13875, 14800], Cards);
        Assert.Equal(1, match.Card!.Id);
        Assert.False(match.Certain);
    }

    [Fact]
    public void StrayLastDigitInAPowerValueIsTolerated() =>
        Assert.Equal(1, CardMatcher.Match(CardKind.Member, "Morning Encore Aoi Tanaka", [185001, 13875, 14800], Cards).Card!.Id);

    [Fact]
    public void DisagreementBetweenTitleAndPowerIsFlagged()
    {
        var match = CardMatcher.Match(CardKind.Member, "Paper Lanterns Aoi Tanaka", [13875, 18500, 14800], Cards);
        Assert.False(match.Certain);
        Assert.Equal(3, match.Card!.Id);
    }

    [Fact]
    public void UnknownCardIsNotGuessed() => Assert.Null(CardMatcher.Match(CardKind.Member, "zzzz", null, Cards).Card);

    [Fact]
    public void RedBadgesShowWhatCanBeUpgraded()
    {
        ScreenImage Draw(params int[] places)
        {
            var pixels = new byte[2664 * 1200 * 4];
            foreach (var place in places)
            {
                for (var y = 996; y < 1036; y++)
                {
                    for (var x = place - 20; x < place + 20; x++)
                    {
                        (pixels[(y * 2664 + x) * 4], pixels[(y * 2664 + x) * 4 + 1], pixels[(y * 2664 + x) * 4 + 2]) = (70, 45, 215);
                    }
                }
            }

            return new(2664, 1200, pixels);
        }

        var at = new ScreenLayout(2664, 1200);
        Assert.Empty(at.ReadUpgrades(CardKind.Member, Draw()));
        Assert.Equal([Upgrade.Awaken], at.ReadUpgrades(CardKind.Member, Draw(2568, 2100, 2334)));
        Assert.Equal([Upgrade.LimitBreak], at.ReadUpgrades(CardKind.Snapshot, Draw(2543)));
    }

    [Theory]
    [InlineData("RANK 7/21", 7)]
    [InlineData("RANK 7121", 7)]
    [InlineData("RANK 7 21", 7)]
    [InlineData("RANK 17121", 17)]
    [InlineData("RANK 21/21", 21)]
    [InlineData("RANK 1/21", 1)]
    [InlineData("RANK 11/21", 11)]
    [InlineData("RANK 1121", null)]
    [InlineData("RANK 721", null)]
    [InlineData("RANK", null)]
    public void ARankNextToItsHighestValueIsRead(string text, int? rank) => Assert.Equal(rank, TextParsing.RankOutOf(text, 21));

    private sealed class Recited(params string[] readings) : ITextReader
    {
        private int _next;
        public IReadOnlyList<TextLine> Read(ScreenImage image) => _next < readings.Length && readings[_next++] is { Length: > 0 } text ? [new(text, 0, 0, 10, 10)] : [];
    }

    [Theory]
    [InlineData(new[] { "snoo", "", "gnoo", "Snop" }, "Snop")]
    [InlineData(new[] { "Member List" }, "Member List")]
    [InlineData(new[] { "", "Achievements", "Achievernents" }, "Achievements")]
    [InlineData(new string[0], "")]
    public void TheFirstReadingThatIsARealTitleWins(string[] readings, string header) =>
        Assert.Equal(header, new ScreenReader(new Recited(readings)).ReadHeader(new(2664, 1200, new byte[2664 * 1200 * 4])));

    /// <summary>Places measured on a Galaxy Tab S7 FE, which shows the same game on a 16:10 screen.</summary>
    [Fact]
    public void PlacesFollowTheShapeOfATablet()
    {
        var at = new ScreenLayout(2560, 1600);
        Assert.True(at.IsMeasuredShape);
        void Near((int X, int Y) place, int x, int y) => Assert.True(Math.Abs(place.X - x) < 25 && Math.Abs(place.Y - y) < 25, $"{place} is not near {(x, y)}");
        Near(at.Back, 118, 80);
        Near(at.HomeButton, 330, 80);
        Near(at.MenuButton, 2467, 80);
        Near(at.HomeBand, 1832, 1420);
        Near(at.BandSnapshot, 2178, 516);
        Near(at.ShopTgw, 230, 1190);
        Near(at.Next, 2468, 786);
        Near(at.FirstCard(CardKind.Member), 443, 440);
        Near(at.FirstCard(CardKind.Snapshot), 556, 365);
        Near(at.BondsButton, 1488, 1258);
        Near(at.BondHeads[0], 956, 776);
        Near(at.BondOk, 1561, 1482);
        Near(at.PieceTab, 292, 614);
        Near(at.NewsClose, 1280, 1394);
        Near(at.RewardClose, 1280, 1224);
        Near(at.TitleStart, 1900, 1250);
        Assert.True(at.PieceSwipeFrom.Y < 1306, "A swipe must start above the Use button.");
    }

    [Fact]
    public void ABirthdayCardIsNotSuggestedForAwakening()
    {
        var cards = Cards with { Cards = [new(CardKind.Member, 9, "Happy Birthday", "Aoi Tanaka", 20, 2, 1, 20000, 15000, 16000), .. Cards.Cards] };
        IReadOnlyList<Upgrade> For(string title) => ReadingBuilder.Build(CardKind.Member, 0, new(title, "Lv.55/60", [], [], 1, [Upgrade.Awaken, Upgrade.Level]), cards).Upgrades;
        Assert.Equal([Upgrade.GeneralPieces, Upgrade.Level], For("Happy Birthday Aoi Tanaka"));
        Assert.Equal([Upgrade.Awaken, Upgrade.Level], For("Paper Lanterns Aoi Tanaka"));
    }

    [Fact]
    public void TrainingComesFromTheLevelCap()
    {
        var reading = ReadingBuilder.Build(CardKind.Member, 0, new("Morning Encore Aoi Tanaka", "Lv.55/60", [], GoodSkills, 2), Cards);
        Assert.Equal((1, 55, 3, 2, 2, 3), (reading.CardId, reading.Level, reading.Training, reading.Rank, reading.LiveSkill, reading.GekisoSkill));
        Assert.Empty(reading.Notes);
    }

    [Fact]
    public void LimitBreakComesFromTheSnapshotCap()
    {
        var reading = ReadingBuilder.Build(CardKind.Snapshot, 0, new("Rooftop Lunch Hina Mori", "Lv. 1/50", [], [], null), Cards);
        Assert.Equal((1, 1, 2), (reading.CardId, reading.Level, reading.Rank));
        Assert.Empty(reading.Notes);
    }

    [Fact]
    public void WritesTheDocumentedFormat()
    {
        var bonuses = new AccountBonuses { TgwRank = 4 };
        bonuses.CharacterRanks[7] = 12;
        bonuses.BondRanks[102] = 9;
        bonuses.BandItems[11] = 16;
        var json = GameSave.Write("30000000001",
            [
                new() { Kind = CardKind.Member, Index = 0, CardId = 1, Level = 60, Training = 3, Rank = 2, LiveSkill = 1, GekisoSkill = 4 },
                new() { Kind = CardKind.Snapshot, Index = 0, CardId = 1, Level = 50, Rank = 2 }
            ], bonuses, Cards, new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.FromHours(8)));
        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal("haneoka-game-save-v1", root.GetProperty("schema").GetString());
        Assert.Equal("intl", root.GetProperty("server").GetString());
        Assert.Equal("2027-01-01T09:00:00+08:00", root.GetProperty("savedAt").GetString());
        var player = root.GetProperty("player");
        Assert.Equal("30000000001", player.GetProperty("_profileId").GetString());
        Assert.Equal("""{"_masterId":1,"_exp":300000,"_awakeCount":3,"_rank":2,"_liveSkillLevel":1,"_performanceSkillLevel":4}""", Flat(player.GetProperty("_memberCards")[0]));
        Assert.Equal("""{"_masterId":1,"_exp":190000,"_rank":2}""", Flat(player.GetProperty("_supportCards")[0]));
        Assert.Equal("""{"_masterId":7,"_exp":21,"_rank":12}""", Flat(player.GetProperty("_characters")[0]));
        Assert.Equal("""{"_masterCharacterFriendshipId":102,"_exp":130000,"_rank":9}""", Flat(player.GetProperty("_characterFriendships")[0]));
        Assert.Equal("""{"_masterId":11,"_level":16}""", Flat(Assert.Single(player.GetProperty("_bandItems").EnumerateArray())));
        Assert.Equal(4, player.GetProperty("playerModifiers").GetProperty("vipRank").GetInt32());
    }

    [Fact]
    public void RefusesRanksThatDoNotExist()
    {
        var bonuses = new AccountBonuses();
        bonuses.CharacterRanks[7] = 99;
        bonuses.BondRanks[102] = 77;
        Assert.Equal(["There is no character rank 99.", "There is no bond rank 77."], GameSave.Problems("30000000001", [], bonuses, Cards));
    }

    [Fact]
    public void RefusesBandItemLevelsTheGameDoesNotHave()
    {
        var bonuses = new AccountBonuses { BandItems = { [11] = 31, [21] = 20, [99] = 1 } };
        Assert.Equal(["Aoi's Triangle: the level must be 1 to 30.", "There is no band item 99."], GameSave.Problems("30000000001", [], bonuses, Cards));
    }

    [Fact]
    public void TheHighestBandItemLevelComesFromItsLevelsNotItsEffects()
    {
        var value = JsonDocument.Parse("""{"bandItemId":11,"bandId":1,"displayOrder":3,"name":["","Aoi's Triangle"],"levels":[{"level":1},{"level":2}],"effects":[{"level":1},{"level":2},{"level":3}]}""").RootElement;
        Assert.Equal(new BandItem(11, "Aoi's Triangle", 1, 3, 2, 7), CatalogClient.ParseBandItem(value, [new(6, "Aoi Sora", 2), new(7, "Velvet / Aoi Tanaka", 1)]));
    }

    [Theory]
    [InlineData("Lv.16", 16)]
    [InlineData("LV. 14", 14)]
    [InlineData("LW15", 15)]
    [InlineData("Lv,15", 15)]
    [InlineData("Lv.7", 7)]
    [InlineData("Lv.31", null)]
    [InlineData("Lv.0", null)]
    [InlineData("Lv€15", 15)]
    [InlineData("LVe14", 14)]
    [InlineData("Lv;14", 14)]
    [InlineData("Lvn5", null)]
    [InlineData("Lv.t4", null)]
    [InlineData("14", null)]
    [InlineData("", null)]
    public void ALevelOnItsOwnIsRead(string text, int? level) => Assert.Equal(level, TextParsing.LevelOnly(text, 30));

    [Theory]
    [InlineData("Aoi's Triangle", 11)]
    [InlineData("Hina's\nKazo0", 12)]
    [InlineData("Mio's Kazoo", 21)]
    [InlineData("Kazoo", null)]
    [InlineData("", null)]
    public void BandItemsAreFoundByName(string name, int? id) => Assert.Equal(id, ScreenReader.FindItem(name, Cards.BandItems)?.Id);

    [Fact]
    public void OnlyTextInsideItsOutlineIsKept()
    {
        // A white mark with a blue outline on a white background, as on the drum kits.
        var pixels = new byte[20 * 20 * 4];
        Array.Fill(pixels, (byte)255);
        for (var y = 5; y < 15; y++)
        {
            for (var x = 5; x < 15; x++)
            {
                if (x is 5 or 14 || y is 5 or 14) (pixels[(y * 20 + x) * 4], pixels[(y * 20 + x) * 4 + 1], pixels[(y * 20 + x) * 4 + 2]) = (160, 40, 60);
            }
        }

        var kept = new ScreenImage(20, 20, pixels).InsideOutline(new(0, 0, 20, 20));
        Assert.Equal(0, kept.At(10, 10).R);
        Assert.Equal(255, kept.At(2, 2).R);
        Assert.Equal(215, kept.At(5, 10).R);
    }

    [Fact]
    public void LeavesOutWhatWasNotRead()
    {
        var json = GameSave.Write("50000000001", [new() { Kind = CardKind.Member, Index = 0, CardId = 1 }, new() { Kind = CardKind.Member, Index = 1, Skip = true }], new(), Cards, DateTimeOffset.UnixEpoch);
        var root = JsonDocument.Parse(json).RootElement;
        Assert.Equal("jp", root.GetProperty("server").GetString());
        Assert.Equal("""{"_masterId":1}""", Flat(Assert.Single(root.GetProperty("player").GetProperty("_memberCards").EnumerateArray())));
        Assert.False(root.GetProperty("player").TryGetProperty("playerModifiers", out _));
        Assert.False(root.GetProperty("player").TryGetProperty("_bandItems", out _));
    }

    [Theory]
    [InlineData("12345678901")]
    [InlineData("3000000000")]
    [InlineData("3000000000a")]
    [InlineData(null)]
    public void RejectsBadPlayerIds(string? id) => Assert.Null(GameSave.ServerFor(id));

    [Fact]
    public void RefusesUnknownRepeatedAndImpossibleCards()
    {
        CardReading Member(int index, int? id, int? level = null, int? training = null) => new() { Kind = CardKind.Member, Index = index, CardId = id, Level = level, Training = training };
        var problems = GameSave.Problems("30000000001", [Member(0, null), Member(1, 1, 60, 2), Member(2, 1), Member(3, 3, 12)], new(), Cards);
        Assert.Equal(4, problems.Count);
    }

    [Theory]
    [InlineData("""{"player":{"_memberCards":[{"_masterId":5}],"_supportCards":[{"_masterId":6}]}}""")]
    [InlineData("""{"_player":{"_memberCards":[{"_masterId":5}],"_supportCards":[{"_masterId":6}]}}""")]
    public void ReadsCardIdsFromEitherExportLayout(string json)
    {
        var (members, snapshots) = GameSave.ReadCardIds(json);
        Assert.Equal([5], members);
        Assert.Equal([6], snapshots);
    }

    private static string Flat(JsonElement element) => JsonSerializer.Serialize(element);
}
