namespace JunnCardSync;

internal interface IPieceScreens
{
    bool IsPieceList(ScreenImage image);
    /// <summary>The selected item's name and how many the player has, or null.</summary>
    (string Name, int Count)? SelectedPiece(ScreenImage image);
}

/// <summary>A piece that is not one character's own. Band 0 means it works for every band.</summary>
internal readonly record struct GeneralPiece(int Band, int Rarity)
{
    private static readonly (int Rarity, string Name)[] Rarities = [(2, "R"), (3, "SR"), (4, "SSR"), (20, "BD")];

    public static IEnumerable<GeneralPiece> All => from band in Enumerable.Range(0, 6) from rarity in Rarities select new GeneralPiece(band, rarity.Rarity);

    private int Place
    {
        get
        {
            var rarity = Rarity;
            return Array.FindIndex(Rarities, entry => entry.Rarity == rarity);
        }
    }

    /// <summary>The number in the picture's file name on Haneoka.</summary>
    public int Picture => Band * 4 + Place + 1;
    public string RarityName => Rarities[Place].Name;
}

/// <summary>A piece's picture from Haneoka, compared with the cells of the game's Piece list.</summary>
internal sealed class PieceIcon
{
    private const int Side = 40, Rows = Side * 2 / 3;
    /// <summary>Measured on 89 cells: the right picture differs by 7 to 11, and a character's own piece by 20 or more.</summary>
    public const double Same = 13.5;
    /// <summary>Between the two limits it is not clear enough to decide.</summary>
    public const double Other = 17;

    private readonly (int Column, int Row, double B, double G, double R)[] _points;

    public PieceIcon(ScreenImage icon)
    {
        // The lower part is left out because the count is written over it, and the see-through corners because the cell shows there.
        _points = [.. from row in Enumerable.Range(0, Rows) from column in Enumerable.Range(0, Side)
            let x = (column + 0.5) * icon.Width / Side let y = (row + 0.5) * icon.Height / Side
            where icon.Pixels[((int)y * icon.Width + (int)x) * 4 + 3] >= 250
            let colour = Average(icon, x, y, icon.Width / (double)Side)
            select (column, row, colour.B, colour.G, colour.R)];
    }

    public double Difference(ScreenImage screen, (int X, int Y) cell, double scale)
    {
        if (_points.Length < 100)
        {
            return 255;
        }

        var best = 255.0;
        double size = 138 * scale, step = size / Side;
        for (var shiftY = -6; shiftY <= 5; shiftY++)
        {
            for (var shiftX = -2; shiftX <= 2; shiftX += 2)
            {
                double left = cell.X + shiftX * scale - size / 2, top = cell.Y + shiftY * scale - size / 2, total = 0;
                foreach (var point in _points)
                {
                    var (b, g, r) = Average(screen, left + (point.Column + 0.5) * step, top + (point.Row + 0.5) * step, step);
                    total += Math.Abs(b - point.B) + Math.Abs(g - point.G) + Math.Abs(r - point.R);
                }

                best = Math.Min(best, total / (_points.Length * 3));
            }
        }

        return best;
    }

    private static (double B, double G, double R) Average(ScreenImage image, double middleX, double middleY, double size)
    {
        double b = 0, g = 0, r = 0;
        for (var y = -1; y <= 1; y++)
        {
            for (var x = -1; x <= 1; x++)
            {
                var pixel = image.At((int)(middleX + x * size / 3), (int)(middleY + y * size / 3));
                (b, g, r) = (b + pixel.B, g + pixel.G, r + pixel.R);
            }
        }

        return (b / 9, g / 9, r / 9);
    }
}

/// <summary>
/// Reads how many general and band pieces the player has, at the top of the game's Items > Piece screen. An Awaken badge
/// that these do not explain must come from the card's own pieces. Pieces are recognised by picture, and only the ones
/// that matter are selected to read their count. It never goes near the Use button.
/// </summary>
internal sealed class PieceWalker(IPhone phone, IPieceScreens screens, IReadOnlyDictionary<GeneralPiece, PieceIcon> icons, Action<TimeSpan> wait)
{
    private const int MostScrolls = 20, TopRow = 344;
    private static readonly TimeSpan Select = TimeSpan.FromSeconds(0.6), Scroll = TimeSpan.FromSeconds(1.2), Retry = TimeSpan.FromSeconds(2);

    /// <summary>Counts of the wanted pieces, 0 for ones the player does not have. Null when the list could not be read.</summary>
    public IReadOnlyDictionary<GeneralPiece, int>? Count(IReadOnlySet<GeneralPiece> wanted, Func<bool> stop)
    {
        var counts = new Dictionary<GeneralPiece, int>();
        var screen = GoToTop(stop);
        for (var scroll = 0; screen is not null && scroll < MostScrolls && !stop(); scroll++)
        {
            var at = new ScreenLayout(screen.Width, screen.Height);
            var cells = at.PieceRows(screen).SelectMany(row => row).AsParallel().AsOrdered().Select(cell =>
            {
                var (piece, unclear) = Recognise(screen, cell, at.Scale);
                return (cell, piece, unclear);
            }).ToArray();
            if (cells.Any(cell => cell.unclear))
            {
                return null;
            }

            foreach (var (cell, piece, _) in cells)
            {
                if (piece is not { } general || !wanted.Contains(general) || counts.ContainsKey(general))
                {
                    continue;
                }

                phone.Tap(cell.X, cell.Y);
                wait(Select);
                if (WaitForList() is not { } selected || screens.SelectedPiece(selected) is not { } read || !read.Name.Contains($"({general.RarityName}", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                counts[general] = read.Count;
            }

            // General and band pieces come first, so the first character's piece ends the search.
            if (wanted.All(counts.ContainsKey) || cells.Any(cell => cell.piece is null))
            {
                return wanted.ToDictionary(piece => piece, piece => counts.GetValueOrDefault(piece));
            }

            phone.Swipe(at.PieceSwipeFrom.X, at.PieceSwipeFrom.Y, at.PieceSwipeTo.X, at.PieceSwipeTo.Y, 1200);
            wait(Scroll);
            var next = WaitForList();
            if (next is not null && ScreenImage.Difference(screen, next, at.PieceGrid) < 4)
            {
                return wanted.ToDictionary(piece => piece, piece => counts.GetValueOrDefault(piece));
            }

            screen = next;
        }

        return null;
    }

    /// <summary>The general or band piece in a cell, null for a character's own piece, or unclear when neither is certain.</summary>
    internal (GeneralPiece? Piece, bool Unclear) Recognise(ScreenImage screen, (int X, int Y) cell, double scale)
    {
        var best = icons.Select(pair => (pair.Key, difference: pair.Value.Difference(screen, cell, scale))).MinBy(pair => pair.difference);
        return best.difference < PieceIcon.Same ? (best.Key, false) : (null, best.difference < PieceIcon.Other);
    }

    /// <summary>The game keeps the list where it was left, so reading has to start by scrolling up.</summary>
    private ScreenImage? GoToTop(Func<bool> stop)
    {
        var before = WaitForList();
        for (var scroll = 0; before is not null && scroll < MostScrolls && !stop(); scroll++)
        {
            var at = new ScreenLayout(before.Width, before.Height);
            var rows = at.PieceRows(before);
            if (rows.Count > 0 && Math.Abs(rows[0][^1].Y - TopRow * at.Scale) < 8 * at.Scale && Recognise(before, rows[0][0], at.Scale).Piece is not null)
            {
                return before;
            }

            phone.Swipe(at.PieceSwipeTo.X, at.PieceSwipeTo.Y, at.PieceSwipeFrom.X, at.PieceSwipeFrom.Y, 250);
            wait(Scroll);
            var after = WaitForList();
            if (after is not null && ScreenImage.Difference(before, after, at.PieceGrid) < 4)
            {
                return after;
            }

            before = after;
        }

        return null;
    }

    /// <summary>Waits out a notification banner. Nothing is tapped unless the Piece list is showing.</summary>
    private ScreenImage? WaitForList()
    {
        for (var check = 0; check < 6 && phone.IsGameInFront(); check++)
        {
            var image = phone.Capture();
            if (screens.IsPieceList(image))
            {
                return image;
            }

            wait(Retry);
        }

        return null;
    }
}

internal static class UpgradeCheck
{
    /// <summary>The general and band pieces that could explain the Awaken badges.</summary>
    public static HashSet<GeneralPiece> Wanted(IEnumerable<CardReading> readings, Catalog catalog) =>
        [.. readings.Where(Marked).SelectMany(reading => PiecesFor(reading, catalog))];

    /// <summary>
    /// Suggests a card only when general and band pieces do not cover its next awakening, because then its own pieces
    /// are behind the badge. Otherwise it is only flagged: its own pieces may be enough too, but that is not checked.
    /// </summary>
    public static void Apply(IEnumerable<CardReading> readings, IReadOnlyDictionary<GeneralPiece, int> counts, Catalog catalog)
    {
        foreach (var reading in readings.Where(Marked))
        {
            var pieces = PiecesFor(reading, catalog).ToArray();
            if (pieces.Length == 0 || reading.Rank is not { } rank || !catalog.AwakenPieces.TryGetValue(rank + 1, out var needed) || pieces.Any(piece => !counts.ContainsKey(piece)))
            {
                continue;
            }

            reading.OtherPieces = pieces.Sum(piece => counts[piece]);
            reading.NeededPieces = needed;
            var result = reading.OtherPieces < needed ? Upgrade.Awaken : Upgrade.GeneralPieces;
            reading.Upgrades = [result, .. reading.Upgrades.Where(upgrade => upgrade is not (Upgrade.Awaken or Upgrade.GeneralPieces))];
        }
    }

    private static IEnumerable<GeneralPiece> PiecesFor(CardReading reading, Catalog catalog)
    {
        if (reading.CardId is not { } id || catalog.Find(CardKind.Member, id) is not { } card || !GeneralPiece.All.Any(piece => piece.Rarity == card.Rarity))
        {
            return [];
        }

        var band = catalog.Characters.FirstOrDefault(character => character.Id == card.CharacterId)?.Band ?? 0;
        return band is >= 1 and <= 5 ? [new(0, card.Rarity), new(band, card.Rarity)] : [];
    }

    private static bool Marked(CardReading reading) =>
        reading.Kind == CardKind.Member && reading.Upgrades.Any(upgrade => upgrade is Upgrade.Awaken or Upgrade.GeneralPieces);
}
