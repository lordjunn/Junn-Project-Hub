namespace JunnCardSync;

internal sealed record AdbDevice(string Serial, string State, string? Model);

/// <summary>A phone or tablet that Card Sync can also start the game on and record.</summary>
internal interface IDevice : IPhone
{
    void OpenGame();
    IRecording StartRecording();
}

/// <summary>Passes everything on, and hands each screenshot to the page so the user sees what Card Sync sees.</summary>
internal sealed class WatchedDevice(IDevice device, Action<ScreenImage> seen) : IDevice
{
    public ScreenImage Capture()
    {
        var image = device.Capture();
        seen(image);
        return image;
    }

    public bool IsGameInFront() => device.IsGameInFront();
    public void Tap(int x, int y) => device.Tap(x, y);
    public void Swipe(int fromX, int fromY, int toX, int toY, int milliseconds) => device.Swipe(fromX, fromY, toX, toY, milliseconds);
    public void OpenGame() => device.OpenGame();
    public IRecording StartRecording() => device.StartRecording();
}

/// <summary>
/// Keeps looking for a phone or tablet while nothing is being read. It only asks ADB which devices are connected,
/// and never changes the device in the middle of a run.
/// </summary>
internal sealed class DeviceFinder(RunBoard board, Func<IReadOnlyList<AdbDevice>> list)
{
    private readonly Lock _lock = new();
    private string? _chosen;

    /// <summary>The device to use, or null when none is ready.</summary>
    public string? Serial { get; private set; }

    public void Look()
    {
        lock (_lock)
        {
            if (board.Running)
            {
                return;
            }

            DeviceView view;
            try
            {
                view = See(list());
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
            {
                view = new(DeviceState.Problem, Problem: exception.Message);
            }

            Serial = view.State == DeviceState.Ready ? _chosen : null;
            var now = board.State.Device;
            if ((view.State, view.Name, view.Problem) != (now.State, now.Name, now.Problem) || !(view.Choices ?? []).SequenceEqual(now.Choices ?? []))
            {
                board.SetDevice(view);
            }
        }
    }

    public void Choose(string serial)
    {
        lock (_lock)
        {
            if (!board.Running)
            {
                _chosen = serial;
            }
        }

        Look();
    }

    private DeviceView See(IReadOnlyList<AdbDevice> devices)
    {
        var ready = devices.Where(device => device.State == "device").ToArray();
        var chosen = ready.Length == 1 ? ready[0] : ready.FirstOrDefault(device => device.Serial == _chosen);
        if (chosen is not null)
        {
            _chosen = chosen.Serial;
            return new(DeviceState.Ready, Name(chosen));
        }

        return ready.Length > 1 ? new(DeviceState.Several, Choices: [.. ready.Select(device => new DeviceChoice(device.Serial, Name(device)))])
            : new(devices.Any(device => device.State == "unauthorized") ? DeviceState.NotAllowed : DeviceState.None);
    }

    private static string Name(AdbDevice device) => device.Model?.Replace('_', ' ') ?? device.Serial;
}
