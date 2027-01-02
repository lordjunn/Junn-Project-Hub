using System.Diagnostics;

namespace JunnCardSync;

/// <summary>
/// Reads the parts from the game and keeps the results for the correction page. It reports to the board and asks there,
/// so it does not know about the page or the console.
/// </summary>
internal sealed class Session(
    RunBoard board, Func<IDevice?> connect, Func<string, Catalog> loadCatalog, Func<IReadOnlyDictionary<GeneralPiece, PieceIcon>> loadIcons,
    Func<ITextReader> text, PictureStore pictures, Func<string> createFolder, Action<TimeSpan> wait) : IRunSteps
{
    private readonly Dictionary<CardKind, CardCollector> _cards = [];
    private readonly AccountBonuses _bonuses = new();
    private IDevice? _device;
    private ScreenReader? _reader;
    private Catalog? _catalog;
    private string? _server, _folder;
    private bool _opensScreens;
    private int _run;

    private IDevice Phone => _device ?? throw new InvalidOperationException("No phone or tablet is connected.");
    private ScreenReader Reader => _reader ??= new(text());
    private Catalog Cards => _catalog ?? throw new InvalidOperationException("The card list is not loaded.");
    private string Folder => _folder ??= createFolder();
    private AccountScreens Screens => new(Reader);
    private GameNavigator Navigator => new(Phone, Screens, wait, message => board.Say(message));
    private bool EndAsked() => board.EndAsked;

    /// <summary>Loads the card list, starts the game if needed and goes to its Home screen when the app may open screens.</summary>
    public void Prepare(RunOptions options)
    {
        _run++;
        _device = connect() is { } device ? new WatchedDevice(device, image => board.Show(image.Png)) : null;
        _ = Phone;
        _ = Reader;
        if (_catalog is null || _server != options.Server)
        {
            board.Say("Loading the public card list from Haneoka.");
            _catalog = loadCatalog(options.Server);
            _server = options.Server;
            board.SetServer(options.Server);
        }

        _opensScreens = options.OpenScreens;
        if (!_opensScreens || board.EndAsked)
        {
            return;
        }

        if (!Phone.IsGameInFront())
        {
            board.Say("Opening BanG Dream! Our Notes.");
            Phone.OpenGame();
            for (var check = 0; check < 15 && !Phone.IsGameInFront() && !board.EndAsked; check++)
            {
                wait(TimeSpan.FromSeconds(1));
            }
        }

        if (Navigator.GoTo(Place.Home, EndAsked, GameNavigator.StartPatience))
        {
            board.Say("The game is ready.");
            return;
        }

        board.Ask("The game's Home screen was not reached. Close any message on the phone, then go to Home.");
    }

    public bool Read(Part part, RunOptions options) => part switch
    {
        Part.PlayerId => PlayerId(),
        Part.TgwLevel => Tgw(),
        Part.BandItems => BandItems(),
        Part.Ranks => Account(options.Bonds),
        Part.Members => ReadCards(CardKind.Member, options.Video, options.MemberLimit, options.Pieces && _opensScreens),
        _ => ReadCards(CardKind.Snapshot, options.Video, options.SnapshotLimit, false)
    };

    public ReviewServer? Review() => _catalog is null || !board.State.HasResults ? null
        : new(Cards, [.. _cards.Values.SelectMany(cards => cards.Readings)], _bonuses, reading => File.ReadAllBytes(Path.Combine(Folder, CardCollector.ImageName(reading))), pictures, Folder, Keep, _run);

    /// <summary>Opens a screen, or asks the user to when that is off or did not work.</summary>
    private void Open(Func<bool> open, string byHand)
    {
        var request = byHand;
        if (_opensScreens && Phone.IsGameInFront())
        {
            if (open())
            {
                return;
            }

            request = "Card Sync could not get there by itself, so it has stopped tapping. Close any message on the phone. " + byHand;
        }

        do
        {
            board.Ask(request);
            request = "BanG Dream! Our Notes is not in front on the phone. " + byHand;
        }
        while (!Phone.IsGameInFront());
    }

    private bool PlayerId()
    {
        Open(() => Navigator.GoTo(Place.Profile, EndAsked), "On Home, tap your name at the top left so Player Information shows.");
        var image = Phone.Capture();
        var id = Screens.Shows(image, "Profile") ? Screens.PlayerId(image) : null;
        _bonuses.PlayerId = id ?? _bonuses.PlayerId;
        if (id is null)
        {
            board.Say("The player ID was not read. You can type it on the correction page.", warn: true);
            return false;
        }

        board.Say("Player ID read.");
        board.Result(Part.PlayerId, "Read");
        return true;
    }

    private bool Tgw()
    {
        Open(() => Navigator.GoTo(Place.TgwCard, EndAsked), "Open Home > Shop > T.G.W card (bottom left).");
        var image = Phone.Capture();
        var rank = Screens.Shows(image, "T.G.W CARD") ? Screens.TgwRank(image) : null;
        _bonuses.TgwRank = rank ?? _bonuses.TgwRank;
        if (rank is null)
        {
            board.Say("The T.G.W card level was not read. You can type it on the correction page.", warn: true);
            return false;
        }

        board.Say($"T.G.W card level {rank}.");
        board.Result(Part.TgwLevel, $"Level {rank}");
        return true;
    }

    private bool BandItems()
    {
        Open(() => Navigator.GoTo(Place.BandItems, EndAsked), "Open Band > Band Enhance, so the five band tabs show.");
        var found = new AccountBonuses();
        void Report() => board.Progress(Part.BandItems, found.BandItems.Count, Cards.BandItems.Count);
        try
        {
            Report();
            var result = new BandItemWalker(Phone, Screens, Cards, wait).Run(found, () => { Report(); return board.EndAsked; }, message => board.Say(message, !message.StartsWith("Can be", StringComparison.Ordinal)));
            board.Say(result.Message, !result.Finished && !board.EndAsked);
            if (result.Finished)
            {
                _bonuses.ReadyBandItems.Clear();
            }

            return result.Finished;
        }
        finally
        {
            Merge(found.BandItems, _bonuses.BandItems);
            _bonuses.ReadyBandItems.UnionWith(found.ReadyBandItems);
            Report();
            if (_bonuses.BandItems.Count > 0)
            {
                board.Result(Part.BandItems, $"{_bonuses.BandItems.Count} read");
            }
        }
    }

    private bool Account(bool withBonds)
    {
        Open(() => Navigator.GoTo(Place.CharacterList, EndAsked), "Open Band > Character, so the five band tabs show.");
        WarnAboutShape();
        // The walker passes over bonds it already has. That finishes a run that was stopped, but a complete set is read again.
        var found = new AccountBonuses();
        if (_bonuses.BondRanks.Count < Cards.Bonds.Count)
        {
            Merge(_bonuses.BondRanks, found.BondRanks);
        }

        var characters = Cards.Bonds.SelectMany(bond => new[] { bond.First, bond.Second }).Distinct().Count();
        void Report() => board.Progress(Part.Ranks, found.CharacterRanks.Count + (withBonds ? found.BondRanks.Count : 0), characters + (withBonds ? Cards.Bonds.Count : 0),
            $"{found.CharacterRanks.Count} of {characters} characters{(withBonds ? $", {found.BondRanks.Count} of {Cards.Bonds.Count} bonds" : "")}");
        try
        {
            Report();
            var result = new AccountWalker(Phone, Screens, Cards, wait).Run(withBonds, found, () => { Report(); return board.EndAsked; }, message => board.Say(message, !message.EndsWith("done.", StringComparison.Ordinal)));
            board.Say(result.Message, !result.Finished && !board.EndAsked);
            return result.Finished;
        }
        finally
        {
            Merge(found.CharacterRanks, _bonuses.CharacterRanks);
            Merge(found.BondRanks, _bonuses.BondRanks);
            Report();
            if (_bonuses.CharacterRanks.Count + _bonuses.BondRanks.Count > 0)
            {
                board.Result(Part.Ranks, $"{_bonuses.CharacterRanks.Count} ranks{(_bonuses.BondRanks.Count > 0 ? $", {_bonuses.BondRanks.Count} bonds" : "")}");
            }
        }
    }

    private static void Merge(Dictionary<int, int> from, Dictionary<int, int> to)
    {
        foreach (var (id, value) in from)
        {
            to[id] = value;
        }
    }

    private static Part PartOf(CardKind kind) => kind == CardKind.Member ? Part.Members : Part.Snapshots;

    private bool ReadCards(CardKind kind, bool record, int? limit, bool countPieces)
    {
        var (place, listName, fileName) = kind == CardKind.Member ? (Place.MemberList, "Member List", "members") : (Place.SnapshotList, "Snapshot List", "snapshots");
        if (record)
        {
            // Going through the Band menu puts the list back at its top.
            Open(() => Navigator.GoTo(Place.Band, EndAsked) && Navigator.GoTo(place, EndAsked), $"Open the {listName} on the phone, scrolled to the top.");
            RecordList(fileName + "-list");
        }

        var header = ScreenReader.HeaderFor(kind);
        Open(() => Navigator.OpenFirstCard(kind, EndAsked), $"Open the {listName} and tap the first card, so its {header} screen shows.");
        WarnAboutShape();
        var collector = new CardCollector(Phone, Reader, Cards, Folder, wait);
        var recorder = record ? Recorder(fileName + "-details") : null;
        WalkResult result;
        try
        {
            recorder?.Start();
            result = new CardWalker(Phone, image => Reader.HasHeader(image, header), wait, (which, image) => Reader.ReadTitle(which, image, Cards)).Walk(kind, limit, EndAsked, (index, image) =>
            {
                var reading = collector.Add(kind, index, image);
                board.Progress(PartOf(kind), index + 1, limit, reading.CardId is { } id ? Cards.Find(kind, id)?.Title : "Not recognised");
                recorder?.KeepGoing();
            });
        }
        finally
        {
            // Also when the cable comes out, so the cards read until then are not lost.
            if (collector.Readings.Count > 0)
            {
                ReadingBuilder.FlagRepeats(collector.Readings);
                _cards[kind] = collector;
                ShowCards(kind);
            }

            recorder?.Finish();
            board.AddRecordings(recorder?.Saved ?? []);
        }

        if (countPieces && !board.EndAsked)
        {
            CheckPieces(collector.Readings);
        }

        if (collector.Readings.Count > 0)
        {
            ShowUpgrades(kind, collector.Readings);
        }

        var complete = result.End is WalkEnd.BackAtFirstCard or WalkEnd.LimitReached;
        board.Say((kind == CardKind.Member ? "Member cards. " : "Snapshots. ") + result.End switch
        {
            WalkEnd.BackAtFirstCard => $"Done: back at the first card after {result.Cards} cards.",
            WalkEnd.LimitReached => $"Done: {result.Cards} cards.",
            WalkEnd.StoppedByUser => $"Stopped after {result.Cards} cards.",
            WalkEnd.NotMoving => $"Stopped after {result.Cards} cards because the next arrow did nothing.",
            WalkEnd.GameLeft => $"Stopped after {result.Cards} cards because the game was no longer in front.",
            _ => $"Stopped after {result.Cards} cards because the {header} screen was not showing."
        }, !complete && result.End != WalkEnd.StoppedByUser);
        return complete;
    }

    private void ShowCards(CardKind kind)
    {
        var readings = _cards[kind].Readings;
        board.Result(PartOf(kind), $"{readings.Count} read", readings.Count(card => card.Notes.Count > 0 && !card.Checked));
    }

    /// <summary>An Awaken badge can come from general or band pieces, so those are counted when there is one.</summary>
    private void CheckPieces(IReadOnlyList<CardReading> readings)
    {
        var wanted = UpgradeCheck.Wanted(readings, Cards);
        if (wanted.Count == 0)
        {
            return;
        }

        board.Say("Checking whether the Awaken badges only come from general pieces.");
        try
        {
            var counts = Navigator.GoTo(Place.Pieces, EndAsked) ? new PieceWalker(Phone, Screens, loadIcons(), wait).Count(wanted, EndAsked) : null;
            if (counts is not null)
            {
                UpgradeCheck.Apply(readings, counts, Cards);
                return;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
        }

        board.Say("The pieces could not be read, so the badges are shown as they are.", warn: true);
    }

    /// <summary>Tells the user what the game marks as ready. Card Sync never presses these buttons itself.</summary>
    private void ShowUpgrades(CardKind kind, IReadOnlyList<CardReading> readings)
    {
        var lines = new List<ReadyLine>();
        foreach (var (upgrade, words) in new[] { (Upgrade.Awaken, "can be awakened"), (Upgrade.LimitBreak, "can be limit broken"), (Upgrade.Level, "can be levelled up"), (Upgrade.GeneralPieces, "marked, but your general pieces alone could explain it, so check in the game") })
        {
            var ready = readings.Where(reading => reading.Upgrades.Contains(upgrade)).ToArray();
            if (ready.Length > 0)
            {
                lines.Add(new(PartOf(kind), $"{ready.Length} {words}", string.Join(", ", ready.Select(reading => reading.CardId is { } id && Cards.Find(reading.Kind, id) is { } card ? $"{card.Title} ({card.Name})" : $"card {reading.Index + 1}")), upgrade != Upgrade.GeneralPieces));
            }
        }

        board.Ready(PartOf(kind), lines);
    }

    private void RecordList(string name)
    {
        board.Say("Recording the list. It stops at the end of the list.");
        var recorder = Recorder(name);
        recorder.Start();
        try
        {
            var end = new ListScroller(Phone, wait).Scroll(EndAsked, recorder.KeepGoing);
            board.Say(end switch
            {
                ScrollEnd.EndOfList => "Reached the end of the list.",
                ScrollEnd.SwipeLimit => $"Stopped at the {ListScroller.MaxSwipes}-swipe limit, so the end of the list may be missing.",
                ScrollEnd.GameLeft => "Stopped because the game was no longer in front, so the end of the list may be missing.",
                _ => "Stopped."
            }, end is ScrollEnd.SwipeLimit or ScrollEnd.GameLeft);
        }
        finally
        {
            recorder.Finish();
            board.AddRecordings(recorder.Saved);
        }
    }

    private PartRecorder Recorder(string name)
    {
        var clock = Stopwatch.StartNew();
        return new(Phone.StartRecording, () => clock.Elapsed, Folder, name, message => board.Say(message.Replace("WARNING: ", ""), message.StartsWith("WARNING", StringComparison.Ordinal)));
    }

    private void WarnAboutShape()
    {
        var image = Phone.Capture();
        if (!new ScreenLayout(image.Width, image.Height).IsMeasuredShape)
        {
            board.Say($"This screen ({image.Width} x {image.Height}) has a different shape from the phone and tablet Card Sync was tried on. Watch the first few cards.", warn: true);
        }
    }

    /// <summary>
    /// Keeps saved corrections, so they are still there after reading another part. A page from before a later run is
    /// left out, because its values could belong to other cards.
    /// </summary>
    private void Keep(SaveRequest request)
    {
        if (request.Run != _run || board.Running)
        {
            return;
        }

        _bonuses.PlayerId = request.PlayerId;
        _bonuses.TgwRank = request.TgwRank;
        foreach (var (from, to) in new[] { (request.CharacterRanks, _bonuses.CharacterRanks), (request.BondRanks, _bonuses.BondRanks), (request.BandItems, _bonuses.BandItems) })
        {
            to.Clear();
            Merge(from ?? [], to);
        }

        foreach (var card in request.Cards ?? [])
        {
            if (_cards.TryGetValue(card.Kind, out var cards) && cards.Readings.FirstOrDefault(reading => reading.Index == card.Index) is { } reading)
            {
                (reading.CardId, reading.Level, reading.Training, reading.Rank) = (card.CardId, card.Level, card.Training, card.Rank);
                (reading.LiveSkill, reading.GekisoSkill, reading.Skip, reading.Checked) = (card.LiveSkill, card.GekisoSkill, card.Skip, card.Checked);
            }
        }

        foreach (var kind in _cards.Keys)
        {
            ShowCards(kind);
        }
    }
}
