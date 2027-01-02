using System.Diagnostics;
using System.Text.RegularExpressions;

namespace JunnCardSync;

internal sealed record CommandResult(int ExitCode, string Output, string Error);

/// <summary>Controls one phone over USB. It only takes screenshots, records the screen, taps and swipes.</summary>
internal sealed partial class AdbPhone : IPhone
{
    public const string GamePackage = "com.bilibili.sirius";
    private readonly string _adb;
    private readonly string _serial;

    private AdbPhone(string adb, string serial) => (_adb, _serial) = (adb, serial);

    public static AdbPhone Connect(string adb, Func<IReadOnlyList<string>, int> choose)
    {
        var start = Run(adb, "start-server");
        if (start.ExitCode != 0)
        {
            throw new InvalidOperationException(start.Error.Trim());
        }

        var list = Run(adb, "devices", "-l");
        if (list.ExitCode != 0)
        {
            throw new InvalidOperationException(list.Error.Trim());
        }

        var devices = list.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length >= 2).ToArray();
        var ready = devices.Where(parts => parts[1] == "device").Select(parts => parts[0]).ToArray();
        if (ready.Length == 0)
        {
            throw new InvalidOperationException(devices.Any(parts => parts[1] == "unauthorized")
                ? "The phone has not authorized this PC. Accept its USB debugging prompt and run the helper again."
                : "No phone found. Connect it by USB and check that USB debugging is still on; some phones switch it off when replugged.");
        }

        return new AdbPhone(adb, ready.Length == 1 ? ready[0] : ready[choose(ready)]);
    }

    public ScreenImage Capture() => WindowsText.Decode(CapturePng());

    public byte[] CapturePng()
    {
        using var process = Process.Start(StartInfo(_adb, ["-s", _serial, "exec-out", "screencap", "-p"]))
            ?? throw new InvalidOperationException("Could not capture the phone screen.");
        using var image = new MemoryStream();
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.BaseStream.CopyTo(image);
        process.WaitForExit();
        return process.ExitCode == 0 && image.Length > 0 ? image.ToArray() : throw new InvalidOperationException($"Could not capture the phone screen. {error.Result.Trim()}");
    }

    public bool IsGameInFront()
    {
        var activities = Shell("dumpsys", "activity", "activities").Output;
        return FrontApp().Match(activities) is { Success: true } match && match.Groups[1].Value == GamePackage;
    }

    public void OpenGame() => Shell("monkey", "-p", GamePackage, "-c", "android.intent.category.LAUNCHER", "1");

    public void Tap(int x, int y) => Require(Shell("input", "tap", $"{x}", $"{y}"));

    public void Swipe(int fromX, int fromY, int toX, int toY, int milliseconds) =>
        Require(Shell("input", "swipe", $"{fromX}", $"{fromY}", $"{toX}", $"{toY}", $"{milliseconds}"));

    public CommandResult Shell(params string[] arguments) => Run(_adb, ["-s", _serial, "shell", .. arguments]);

    public CommandResult Pull(string remote, string local) => Run(_adb, "-s", _serial, "pull", remote, local);

    public Process StartShell(string command) =>
        Process.Start(StartInfo(_adb, ["-s", _serial, "shell", command])) ?? throw new InvalidOperationException("Could not start the ADB process.");

    private static void Require(CommandResult result)
    {
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(result.Error.Trim());
        }
    }

    private static CommandResult Run(string adb, params string[] arguments)
    {
        using var process = Process.Start(StartInfo(adb, arguments)) ?? throw new InvalidOperationException("Could not start the ADB process.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    private static ProcessStartInfo StartInfo(string adb, IEnumerable<string> arguments)
    {
        var info = new ProcessStartInfo(adb) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return info;
    }

    [GeneratedRegex(@"(?:mResumedActivity|topResumedActivity).*?\s([A-Za-z0-9_.]+)/")] private static partial Regex FrontApp();
}
