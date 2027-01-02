using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace JunnCardSync;

internal interface ITextReader
{
    IReadOnlyList<TextLine> Read(ScreenImage image);
}

/// <summary>Windows' built-in text recognition. It runs on this PC and sends nothing anywhere.</summary>
internal sealed class WindowsText : ITextReader
{
    private readonly OcrEngine _engine;

    public WindowsText() => _engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"))
        ?? OcrEngine.TryCreateFromUserProfileLanguages()
        ?? throw new InvalidOperationException("Windows has no text recognition language installed. Add English in Settings > Time & language > Language.");

    public IReadOnlyList<TextLine> Read(ScreenImage image)
    {
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(image.Pixels.AsBuffer(), BitmapPixelFormat.Bgra8, image.Width, image.Height, BitmapAlphaMode.Ignore);
        var result = _engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
        return result.Lines.Select(line =>
        {
            var boxes = line.Words.Select(word => word.BoundingRect).ToArray();
            double left = boxes.Min(box => box.Left), top = boxes.Min(box => box.Top);
            return new TextLine(line.Text, left, top, boxes.Max(box => box.Right) - left, boxes.Max(box => box.Bottom) - top)
            {
                Words = [.. line.Words.Select(word => new TextLine(word.Text, word.BoundingRect.X, word.BoundingRect.Y, word.BoundingRect.Width, word.BoundingRect.Height))]
            };
        }).ToArray();
    }

    /// <summary>Decodes a picture. Transparency is only needed for piece icons; a screenshot has none.</summary>
    public static ScreenImage Decode(byte[] png, bool transparency = false)
    {
        using var stream = new InMemoryRandomAccessStream();
        stream.WriteAsync(png.AsBuffer()).AsTask().GetAwaiter().GetResult();
        stream.Seek(0);
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
        var data = decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, transparency ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)
            .AsTask().GetAwaiter().GetResult();
        return new ScreenImage((int)decoder.PixelWidth, (int)decoder.PixelHeight, data.DetachPixelData()) { Png = png };
    }
}
