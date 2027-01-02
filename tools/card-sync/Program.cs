using System.Diagnostics;

namespace JunnCardSync;

/// <summary>
/// Starts the page and keeps a small window open beside it. The window asks nothing: closing it stops Card Sync, and
/// Enter opens the page again.
/// </summary>
internal static class Program
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(3), PageAnswers = TimeSpan.FromSeconds(4);

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.Title = "Card Sync";
        Console.WriteLine("Junn's Our Notes Card Sync");
        Console.WriteLine("Unofficial fan project, use it at your own risk. It only takes screenshots, records, taps and swipes.");
        Console.WriteLine("It never reads game files, never presses upgrade, claim or shop buttons, and sends nothing about your account anywhere.\n");
        try
        {
            var adb = Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe");
            if (!File.Exists(adb))
            {
                throw new InvalidOperationException("Bundled ADB was not found beside this application.");
            }

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            string? folder = null;
            var board = new RunBoard();
            var finder = new DeviceFinder(board, () => AdbPhone.Devices(adb));
            var session = new Session(board, () => finder.Serial is { } serial ? new AdbPhone(adb, serial) : null,
                server => CatalogClient.LoadAsync(http, server).GetAwaiter().GetResult(), () => CatalogClient.LoadPieceIconsAsync(http).GetAwaiter().GetResult(),
                () => new WindowsText(), new PictureStore(http, Path.Combine(DataFolder(), "Pictures")), () => folder = CreateOutputDirectory(), Thread.Sleep);
            using var server = new RunServer(board, new(board, session), session, finder.Choose, finder.Look, () => TryOpen(folder ?? DataFolder()));
            var address = server.Start();

            board.Said += line => Console.WriteLine($"{line.At:HH:mm:ss}  {(line.Warn ? "! " : "")}{line.Text}");
            board.WantsUser += () => _ = OpenIfNobodyLooks(board, address);
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    finder.Look();
                    await Task.Delay(LookEvery);
                }
            });

            Console.WriteLine("The page is open in your browser. It is only reachable from this PC.");
            Console.WriteLine($"If it did not open, use this address: {address}\n");
            Console.WriteLine("Press Enter here to open the page again.");
            Console.WriteLine("Close this window to stop Card Sync. Save your results on the page first.\n");
            TryOpen(address);
            while (Console.ReadLine() is not null)
            {
                TryOpen(address);
            }

            // There is no keyboard, for example when another program started it. The page still works.
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"\nCard Sync stopped: {exception.Message}");
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
            return 1;
        }
    }

    /// <summary>Opens the page again when the user closed it and is needed now.</summary>
    private static async Task OpenIfNobodyLooks(RunBoard board, string address)
    {
        if (!await board.IsWatched(PageAnswers))
        {
            TryOpen(address);
        }
    }

    /// <summary>
    /// Captures are kept beside the app. Documents is avoided because OneDrive often uploads it, and these are account screenshots.
    /// </summary>
    private static string DataFolder()
    {
        try
        {
            return Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Captures")).Parent!.FullName;
        }
        catch (UnauthorizedAccessException)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Junn Card Sync");
        }
    }

    private static string CreateOutputDirectory() => Directory.CreateDirectory(Path.Combine(DataFolder(), "Captures", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"))).FullName;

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
