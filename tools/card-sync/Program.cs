using System.Diagnostics;

namespace JunnCardSync;

internal static class Program
{
    private const string HaneokaUrl = "https://haneoka.org/en/team-builder/?tab=box&fromTask=build";

    private static async Task<int> Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.Title = "Junn's Our Notes Card Sync";
        Console.WriteLine("Junn's Our Notes Card Sync");
        Console.WriteLine("Screen only: it takes screenshots, records, taps and swipes. It never reads game files,");
        Console.WriteLine("never presses upgrade, claim or shop buttons, and sends nothing about your account anywhere.\n");

        try
        {
            var adb = Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe");
            if (!File.Exists(adb))
            {
                throw new InvalidOperationException("Bundled ADB was not found beside this application.");
            }

            var phone = AdbPhone.Connect(adb, ChooseDevice);
            Console.WriteLine("Phone connected.");
            if (!phone.IsGameInFront())
            {
                Pause("Open BanG Dream! Our Notes on the phone, then press Enter.");
                if (!phone.IsGameInFront())
                {
                    Console.WriteLine("The game is not in front yet. Each step checks again before it taps anything.");
                }
            }

            Console.Write("Game server: Global, or Japan? [G/j]: ");
            var server = IsAnswer("j") ? "jp" : "intl";
            Console.WriteLine("Loading the public card list from Haneoka...");
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var catalog = await CatalogClient.LoadAsync(http, server);
            Console.WriteLine($"{catalog.Cards.Count(card => card.Kind == CardKind.Member)} member cards and {catalog.Cards.Count(card => card.Kind == CardKind.Snapshot)} snapshots exist on this server.");
            Console.WriteLine("The game's text must be in English. Turn on Do Not Disturb so notifications do not cover the screen.");

            var folder = CreateOutputDirectory();
            Console.WriteLine($"Files will be saved in {folder}");
            var session = new Session(phone, catalog, folder);
            session.Menu();
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"\nCard Sync stopped: {exception.Message}");
            Pause("Press Enter to close.");
            return 1;
        }
    }

    private sealed class Session(AdbPhone phone, Catalog catalog, string folder)
    {
        private readonly ScreenReader _reader = new(new WindowsText());
        private readonly Dictionary<CardKind, CardCollector> _cards = [];
        private readonly AccountBonuses _bonuses = new();
        private readonly List<string> _recordings = [];

        public void Menu()
        {
            while (true)
            {
                Console.WriteLine($"""

                    1  Member cards                 {Count(CardKind.Member)}
                    2  Snapshots                    {Count(CardKind.Snapshot)}
                    3  T.G.W card level             {(_bonuses.TgwRank is { } tgw ? $"[{tgw}]" : "")}
                    4  Character ranks              {(_bonuses.CharacterRanks.Count > 0 ? $"[{_bonuses.CharacterRanks.Count} read]" : "")}
                    5  Character ranks and bonds    {(_bonuses.BondRanks.Count > 0 ? $"[{_bonuses.BondRanks.Count} bonds read]" : "")}
                    6  Check the results and save the JSON
                    Q  Quit
                    """);
                Console.Write("Choose: ");
                var choice = Console.ReadLine()?.Trim().ToLowerInvariant();
                try
                {
                    switch (choice)
                    {
                        case "1": Cards(CardKind.Member, "Member List", "members"); break;
                        case "2": Cards(CardKind.Snapshot, "Snapshot List", "snapshots"); break;
                        case "3": Tgw(); break;
                        case "4": Account(false); break;
                        case "5": Account(true); break;
                        case "6": Review(); break;
                        case "q" or null: return;
                    }
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException or TimeoutException)
                {
                    Console.WriteLine($"That step stopped: {exception.Message}");
                }
            }
        }

        private string Count(CardKind kind) => _cards.TryGetValue(kind, out var cards) ? $"[{cards.Readings.Count} read, {cards.Readings.Count(card => card.Notes.Count > 0)} to check]" : "";

        private void Cards(CardKind kind, string listName, string fileName)
        {
            Console.Write("Also record video for Haneoka's own importer? [Y/n]: ");
            var record = !IsAnswer("n");
            if (record)
            {
                Pause($"Open the {listName} on the phone, scrolled to the top, then press Enter.");
                RequireGame();
                RecordList(fileName + "-list");
            }

            var header = ScreenReader.HeaderFor(kind);
            Pause($"Open the first card so its {header} screen shows, then press Enter.");
            RequireGame();
            WarnAboutShape();
            Console.Write("How many cards? Press Enter for all cards: ");
            var answer = Console.ReadLine()?.Trim();
            int? limit = null;
            if (!string.IsNullOrEmpty(answer))
            {
                limit = int.TryParse(answer, out var number) && number is > 0 and <= CardWalker.MostCards ? number : throw new InvalidOperationException($"Type a number from 1 to {CardWalker.MostCards}.");
            }

            Console.WriteLine("Going through the cards. Leave the phone alone; press Q here to stop.");
            var collector = new CardCollector(phone, _reader, catalog, folder, Thread.Sleep);
            var recorder = record ? Recorder(fileName + "-details") : null;
            recorder?.Start();
            WalkResult result;
            try
            {
                result = new CardWalker(phone, image => _reader.HasHeader(image, header), Thread.Sleep).Walk(kind, limit, StopPressed, (index, image) =>
                {
                    var reading = collector.Add(kind, index, image);
                    var title = reading.CardId is { } id ? catalog.Find(kind, id)?.Title : "not recognised";
                    Console.WriteLine($"{index + 1,4}  {title}{(reading.Notes.Count > 0 ? "  << check" : "")}");
                    recorder?.KeepGoing();
                });
            }
            finally
            {
                recorder?.Finish();
                Keep(recorder);
            }

            ReadingBuilder.FlagRepeats(collector.Readings);
            _cards[kind] = collector;
            Console.WriteLine(result.End switch
            {
                WalkEnd.BackAtFirstCard => $"Done: back at the first card after {result.Cards} cards.",
                WalkEnd.LimitReached => $"Done: {result.Cards} cards.",
                WalkEnd.StoppedByUser => $"Stopped after {result.Cards} cards.",
                WalkEnd.NotMoving => $"Stopped after {result.Cards} cards because the next arrow did nothing.",
                WalkEnd.GameLeft => $"Stopped after {result.Cards} cards because the game was no longer in front.",
                _ => $"Stopped after {result.Cards} cards because the {header} screen was not showing."
            });
        }

        private void Tgw()
        {
            Pause("Open Home > Shop > T.G.W card (bottom left), then press Enter.");
            RequireGame();
            var image = phone.Capture();
            var screens = new AccountScreens(_reader);
            var rank = screens.Shows(image, "T.G.W CARD") ? screens.TgwRank(image) : null;
            _bonuses.TgwRank = rank ?? _bonuses.TgwRank;
            Console.WriteLine(rank is null ? "The level was not read. You can type it on the correction page." : $"T.G.W card level {rank}.");
        }

        private void Account(bool withBonds)
        {
            Pause("Open Band > Character, so the five band tabs show, then press Enter.");
            RequireGame();
            WarnAboutShape();
            Console.WriteLine("Going through the characters. Leave the phone alone; press Q here to stop.");
            var stopped = false;
            var result = new AccountWalker(phone, new AccountScreens(_reader), catalog, Thread.Sleep)
                .Run(withBonds, _bonuses, () => stopped |= StopPressed(), message => Console.WriteLine("  " + message));
            Console.WriteLine(result.Message);
        }

        private void Review()
        {
            var readings = _cards.Values.SelectMany(cards => cards.Readings).ToArray();
            using var server = new ReviewServer(catalog, readings, _bonuses, reading => File.ReadAllBytes(Path.Combine(folder, CardCollector.ImageName(reading))), folder);
            Console.WriteLine("Opening the correction page in your browser. It is only reachable from this PC.");
            var address = server.Start();
            Console.WriteLine($"If it does not open, use this address: {address}");
            TryOpen(address);
            Pause("Save the file on that page, then press Enter here to close it.");
            if (server.Saved.IsCompletedSuccessfully)
            {
                Console.WriteLine($"Saved: {server.Saved.Result}");
            }

            Console.WriteLine("In Haneoka's Team Builder, choose Import, then \"Paste JSON, a code or a card list\" and paste the copied JSON.");
            Console.WriteLine("Haneoka's own \"Import JSON\" file button did nothing when this was written.");
            if (_recordings.Count > 0)
            {
                Console.WriteLine("Or choose Screenshots or screen recording for the videos, one at a time:");
            }

            foreach (var recording in _recordings)
            {
                Console.WriteLine($"  {recording}");
            }

            TryOpen(HaneokaUrl);
            TryOpen(folder);
        }

        private void RecordList(string name)
        {
            Console.WriteLine("Recording the list. It stops at the end of the list; press Q here to stop early.");
            var recorder = Recorder(name);
            recorder.Start();
            try
            {
                Console.WriteLine(new ListScroller(phone, Thread.Sleep).Scroll(StopPressed, recorder.KeepGoing) switch
                {
                    ScrollEnd.EndOfList => "Reached the end of the list.",
                    ScrollEnd.SwipeLimit => $"WARNING: stopped at the {ListScroller.MaxSwipes}-swipe limit, so the end of the list may be missing.",
                    ScrollEnd.GameLeft => "WARNING: stopped because the game was no longer in front, so the end of the list may be missing.",
                    _ => "Stopped."
                });
            }
            finally
            {
                recorder.Finish();
                Keep(recorder);
            }
        }

        private PartRecorder Recorder(string name)
        {
            var clock = Stopwatch.StartNew();
            return new(() => AdbRecording.Start(phone), () => clock.Elapsed, folder, name, Console.WriteLine);
        }

        private void Keep(PartRecorder? recorder)
        {
            if (recorder is not null)
            {
                _recordings.AddRange(recorder.Saved);
            }
        }

        private void RequireGame()
        {
            if (!phone.IsGameInFront())
            {
                throw new InvalidOperationException("BanG Dream! Our Notes is not in front on the phone.");
            }
        }

        private void WarnAboutShape()
        {
            var image = phone.Capture();
            if (!new ScreenLayout(image.Width, image.Height).IsMeasuredShape)
            {
                Console.WriteLine($"NOTE: this screen ({image.Width} x {image.Height}) has a different shape from the phone Card Sync was set up on. Watch the first few cards.");
            }
        }
    }

    private static int ChooseDevice(IReadOnlyList<string> serials)
    {
        Console.WriteLine("Connected phones:");
        for (var index = 0; index < serials.Count; index++)
        {
            Console.WriteLine($"  {index + 1}. {serials[index]}");
        }

        Console.Write("Choose a number: ");
        return int.TryParse(Console.ReadLine(), out var selected) && selected >= 1 && selected <= serials.Count
            ? selected - 1
            : throw new InvalidOperationException("Choose one of the listed numbers.");
    }

    private static bool IsAnswer(string letter) => string.Equals(Console.ReadLine()?.Trim(), letter, StringComparison.OrdinalIgnoreCase);

    private static void Pause(string message)
    {
        Console.WriteLine(message);
        Console.ReadLine();
    }

    private static bool StopPressed()
    {
        try
        {
            return Console.KeyAvailable && Console.ReadKey(intercept: true).Key == ConsoleKey.Q;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Keeps captures beside the app. Documents is avoided because OneDrive often uploads it, and these are account screenshots.
    /// </summary>
    private static string CreateOutputDirectory()
    {
        var name = Path.Combine("Captures", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        try
        {
            return Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, name)).FullName;
        }
        catch (UnauthorizedAccessException)
        {
            return Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Junn Card Sync", name)).FullName;
        }
    }

    private static void TryOpen(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.WriteLine($"Open this yourself: {target}");
        }
    }
}
