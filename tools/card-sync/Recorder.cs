using System.Diagnostics;

namespace JunnCardSync;

internal interface IRecording
{
    /// <summary>True when the recording stopped by itself.</summary>
    bool HasEnded { get; }
    /// <summary>Stops the recording and saves it. False when it did not save properly.</summary>
    bool Finish(string path);
}

/// <summary>
/// Android's screenrecord stops at three minutes, so a long capture is saved as numbered parts. Call
/// <see cref="KeepGoing"/> between steps while the screen is still, so each part starts where the last one ended.
/// </summary>
internal sealed class PartRecorder(Func<IRecording> start, Func<TimeSpan> clock, string folder, string name, Action<string> log)
{
    public static readonly TimeSpan PartLength = TimeSpan.FromSeconds(140);
    private IRecording? _current;
    private TimeSpan _startedAt;
    public List<string> Saved { get; } = [];
    public List<string> Incomplete { get; } = [];

    public void Start()
    {
        _current = start();
        _startedAt = clock();
    }

    public void KeepGoing()
    {
        if (_current is null || (!_current.HasEnded && clock() - _startedAt < PartLength))
        {
            return;
        }

        Finish();
        Start();
    }

    public void Finish()
    {
        if (_current is null)
        {
            return;
        }

        var endedEarly = _current.HasEnded;
        var part = Saved.Count + Incomplete.Count + 1;
        var path = Path.Combine(folder, $"{name}-{part:00}{(endedEarly ? "-incomplete" : "")}.mp4");
        var saved = _current.Finish(path);
        _current = null;
        if (saved && !endedEarly)
        {
            Saved.Add(path);
            log($"Saved recording: {path}");
            return;
        }

        Incomplete.Add(path);
        log($"WARNING: {Path.GetFileName(path)} is incomplete. The recording stopped before Card Sync ended it, so some cards may be missing from it.");
    }
}

internal sealed class AdbRecording : IRecording
{
    private readonly AdbPhone _phone;
    private readonly Process _process;
    private readonly string _remote = $"/sdcard/Movies/junn-card-sync-{Guid.NewGuid():N}.mp4";
    private readonly string? _pid;

    private AdbRecording(AdbPhone phone)
    {
        _phone = phone;
        phone.Shell("mkdir", "-p", "/sdcard/Movies");
        // The shell prints its own number and then becomes screenrecord, so only this recording is ever stopped.
        _process = phone.StartShell($"echo $$; exec screenrecord --bit-rate 6000000 --time-limit 180 {_remote}");
        _pid = _process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult()?.Trim();
        Thread.Sleep(1500);
        if (_process.HasExited || string.IsNullOrEmpty(_pid) || !_pid.All(char.IsDigit))
        {
            throw new InvalidOperationException($"Could not start Android screen recording. {(_process.HasExited ? _process.StandardError.ReadToEnd().Trim() : "")}");
        }
    }

    public static IRecording Start(AdbPhone phone) => new AdbRecording(phone);

    public bool HasEnded => _process.HasExited;

    public bool Finish(string path)
    {
        if (!_process.HasExited)
        {
            _phone.Shell("kill", "-2", _pid!);
        }

        var clean = _process.WaitForExit(10000);
        if (!clean)
        {
            _process.Kill(entireProcessTree: true);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var pulled = _phone.Pull(_remote, path).ExitCode == 0 && File.Exists(path) && new FileInfo(path).Length > 0;
        if (pulled)
        {
            _phone.Shell("rm", "-f", _remote);
        }

        _process.Dispose();
        return clean && pulled;
    }
}
