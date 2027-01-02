using JunnCardSync;
using Xunit;

namespace CardSync.Tests;

public class PieceTests
{
    private static readonly Catalog Cards = ReadingTests.Cards with
    {
        AwakenPieces = new Dictionary<int, int> { [1] = 0, [2] = 60, [3] = 120 },
        Characters = [new(1, "Aoi Tanaka", 1), new(2, "Hina Mori", 2)],
        Cards =
        [
            new(CardKind.Member, 1, "Plain", "Aoi Tanaka", 3, 2, 1, 1, 1, 1) { CharacterId = 1 },
            new(CardKind.Member, 2, "Birthday", "Hina Mori", 20, 2, 1, 1, 1, 1) { CharacterId = 2 }
        ]
    };

    private static readonly GeneralPiece Sr = new(0, 3), Bd = new(0, 20), BandSr = new(1, 3), BandBd = new(2, 20);

    /// <summary>A pretend Piece screen. Every piece has its own colour; a null item is a character's own piece.</summary>
    private sealed class FakeInventory(params (GeneralPiece? Piece, int Count)[] items) : IPhone, IPieceScreens
    {
        private int _top, _selected;
        public int Taps, NearUse, Swipes;
        public bool Open = true;
        public int Top { set => _top = value; }
        private int Last => Math.Max(0, (items.Length + 7) / 8 - 2);
        public bool IsGameInFront() => true;
        public void Swipe(int a, int b, int c, int d, int e)
        {
            Swipes++;
            _top = Math.Clamp(_top + (d < b ? 1 : -1), 0, Last);
        }

        public void Tap(int x, int y)
        {
            Taps++;
            NearUse += y > 800 ? 1 : 0;
            _selected = (_top + (y > 450 ? 1 : 0)) * 8 + (int)Math.Round((x - 670) / 222.0);
        }

        private static (byte B, byte G, byte R) Colour(GeneralPiece? piece, int place = 0) => piece is { } known
            ? ((byte)(70 + (known.Picture - 1) % 4 * 55), (byte)(70 + (known.Picture - 1) / 4 % 3 * 80), (byte)(known.Picture > 12 ? 230 : 110))
            : ((byte)(place * 37 % 200), (byte)0, (byte)(place * 53 % 200));

        public static Dictionary<GeneralPiece, PieceIcon> Icons() => GeneralPiece.All.ToDictionary(piece => piece, piece =>
        {
            var pixels = new byte[128 * 128 * 4];
            for (var at = 0; at < pixels.Length; at += 4)
            {
                (pixels[at], pixels[at + 1], pixels[at + 2]) = Colour(piece);
                pixels[at + 3] = 255;
            }

            return new PieceIcon(new ScreenImage(128, 128, pixels));
        });

        public ScreenImage Capture()
        {
            var pixels = new byte[2664 * 1200 * 4];
            for (var cell = 0; cell < 16 && _top * 8 + cell < items.Length; cell++)
            {
                int left = 670 + cell % 8 * 222 - 88, top = 256 + cell / 8 * 222;
                for (var y = top; y < top + 176; y++)
                {
                    for (var x = left; x < left + 176; x++)
                    {
                        (pixels[(y * 2664 + x) * 4], pixels[(y * 2664 + x) * 4 + 1], pixels[(y * 2664 + x) * 4 + 2]) = Colour(items[_top * 8 + cell].Piece, _top * 8 + cell);
                    }
                }
            }

            return new(2664, 1200, pixels);
        }

        public bool IsPieceList(ScreenImage image) => Open;
        public (string Name, int Count)? SelectedPiece(ScreenImage image) =>
            ($"Member Piece ({(items[_selected].Piece is { } piece ? piece.RarityName : "Aoi Tanaka \"Plain\"")}", items[_selected].Count);
    }

    private static IReadOnlyDictionary<GeneralPiece, int>? Count(FakeInventory game, params GeneralPiece[] wanted) =>
        new PieceWalker(game, game, FakeInventory.Icons(), _ => { }).Count(wanted.ToHashSet(), () => false);

    private static (GeneralPiece?, int)[] Own(int count) => [.. Enumerable.Repeat(((GeneralPiece?)null, 90), count)];

    [Fact]
    public void ReadsOnlyTheWantedPiecesAtTheTop()
    {
        var game = new FakeInventory([(Sr, 4), (Bd, 75), (BandSr, 13), .. Own(30)]);
        var counts = Count(game, Bd, BandBd)!;
        Assert.Equal((75, 0), (counts[Bd], counts[BandBd]));
        Assert.Equal((1, 0, 0), (game.Taps, game.Swipes, game.NearUse));
    }

    [Fact]
    public void AListLeftScrolledDownIsReadFromTheTop()
    {
        var game = new FakeInventory([(Sr, 4), (Bd, 75), .. Own(40)]) { Top = 3 };
        Assert.Equal(75, Count(game, Bd)![Bd]);
    }

    [Fact]
    public void ManyGeneralPiecesAreReadOnTheNextRowsToo()
    {
        var all = GeneralPiece.All.Select((piece, place) => ((GeneralPiece?)piece, place + 1)).ToArray();
        var last = GeneralPiece.All.Last();
        Assert.Equal(24, Count(new FakeInventory([.. all, .. Own(12)]), last)![last]);
    }

    [Fact]
    public void ALostScreenGivesNoAnswer()
    {
        var game = new FakeInventory([(Bd, 75), .. Own(10)]) { Open = false };
        Assert.Null(Count(game, Bd));
        Assert.Equal(0, game.Taps);
    }

    [Theory]
    [InlineData("Member Piece (Doloris This Song, For You\") X 450", "Member Piece (Doloris This Song, For You\"", 450)]
    [InlineData("Member Piece (SR) x 4", "Member Piece (SR", 4)]
    [InlineData("Member Piece (BD) ×1,250", "Member Piece (BD", 1250)]
    [InlineData("Ikka Dumb Rock! Member Piece (SR) xl", "Ikka Dumb Rock! Member Piece (SR", 1)]
    public void ReadsNameAndCount(string text, string name, int count) => Assert.Equal((name, count), TextParsing.Piece(text));

    [Fact]
    public void ALineWithoutACountIsNotRead() => Assert.Null(TextParsing.Piece("Member Piece (SR)"));

    private static CardReading Marked(int id, int rank, Upgrade upgrade) => new() { Kind = CardKind.Member, Index = id, CardId = id, Rank = rank, Upgrades = [upgrade, Upgrade.Level] };

    [Theory]
    [InlineData(1, 1, 10, 13, Upgrade.Awaken)]
    [InlineData(1, 1, 50, 10, Upgrade.GeneralPieces)]
    [InlineData(1, 2, 50, 10, Upgrade.Awaken)]
    [InlineData(2, 1, 75, 0, Upgrade.GeneralPieces)]
    [InlineData(2, 1, 20, 5, Upgrade.Awaken)]
    public void OnlyABadgeThatGeneralPiecesCannotExplainIsSuggested(int card, int rank, int general, int band, object expected)
    {
        var reading = Marked(card, rank, Upgrade.Awaken);
        var pieces = UpgradeCheck.Wanted([reading], Cards).OrderBy(piece => piece.Band).ToArray();
        UpgradeCheck.Apply([reading], new Dictionary<GeneralPiece, int> { [pieces[0]] = general, [pieces[1]] = band }, Cards);
        Assert.Equal([(Upgrade)expected, Upgrade.Level], reading.Upgrades);
        Assert.Equal(general + band, reading.OtherPieces);
    }

    [Fact]
    public void SnapshotsAndUnmarkedMembersNeedNoPieces()
    {
        CardReading snapshot = new() { Kind = CardKind.Snapshot, Index = 0, CardId = 1, Upgrades = [Upgrade.LimitBreak] }, plain = Marked(1, 1, Upgrade.Level);
        Assert.Empty(UpgradeCheck.Wanted([snapshot, plain], Cards));
    }

    [Fact]
    public void PicturesFollowHaneokasNumbers() => Assert.Equal((2, 4, 5, 24), (Sr.Picture, Bd.Picture, new GeneralPiece(1, 2).Picture, new GeneralPiece(5, 20).Picture));
}
