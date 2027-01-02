namespace JunnCardSync;

/// <summary>
/// Character faces and rarity icons for the correction page. They are public pictures from Haneoka, fetched once and kept on this PC.
/// The page shows text instead when one is missing.
/// </summary>
internal sealed class PictureStore(HttpClient http, string folder)
{
    private const string Site = "https://haneoka.org", Atlas = "/runtime/intl/unity/Assets/AddressableResources/UI/Atlas/FixUiSpriteAtlas.spriteatlasv2/RarityIconCenter_";
    private static readonly Dictionary<string, string> Rarities = new()
    {
        ["2"] = "R--Sprite--4984197320711555452", ["3"] = "SR--Sprite-8699131816429684678", ["4"] = "SSR--Sprite--4859392036282087881",
        ["10"] = "EX--Sprite-794418242220251623", ["20"] = "BD--Sprite--4866403557233305093"
    };
    private readonly SemaphoreSlim _one = new(1);
    private readonly HashSet<string> _failed = [];

    /// <summary>A picture by name, "face-7" or "rarity-4", or null. Any other name is refused.</summary>
    public async Task<(byte[] Data, string Type)?> GetAsync(string? name)
    {
        if (Address(name) is not { } address)
        {
            return null;
        }

        var path = Path.Combine(folder, name + ".img");
        await _one.WaitAsync();
        try
        {
            byte[]? data = File.Exists(path) ? await File.ReadAllBytesAsync(path) : null;
            if (data is null && !_failed.Contains(name!))
            {
                data = await http.GetByteArrayAsync(Site + address);
                if (TypeOf(data) is not null)
                {
                    Directory.CreateDirectory(folder);
                    await File.WriteAllBytesAsync(path, data);
                }
            }

            return data is not null && TypeOf(data) is { } type ? (data, type) : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            _failed.Add(name!);
            return null;
        }
        finally
        {
            _one.Release();
        }
    }

    internal static string? Address(string? name)
    {
        var parts = name?.Split('-');
        return parts is ["face", var id] && int.TryParse(id, out var number) && number is >= 1 and <= 9999 && id == number.ToString()
            ? $"/img/160/assets/intl/Assets/AddressableResources/Character/Image/{number}/character_face_icon.png"
            : parts is ["rarity", var rarity] && Rarities.TryGetValue(rarity, out var file) ? $"{Atlas}{file}.png?asset=1" : null;
    }

    /// <summary>Only real pictures are kept or shown, whatever the server calls them.</summary>
    private static string? TypeOf(byte[] data) =>
        data.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? "image/png"
        : data.Length > 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) && data.AsSpan(8, 4).SequenceEqual("WEBP"u8) ? "image/webp" : null;
}
