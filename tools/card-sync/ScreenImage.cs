namespace JunnCardSync;

/// <summary>A screen area in the 2664 x 1200 layout the positions were measured on.</summary>
internal readonly record struct Area(double Left, double Top, double Right, double Bottom);

/// <summary>A screenshot as BGRA pixels.</summary>
internal sealed class ScreenImage(int width, int height, byte[] pixels)
{
    /// <summary>The original PNG, when this came from the phone.</summary>
    public byte[]? Png { get; init; }
    public int Width { get; } = width;
    public int Height { get; } = height;
    public byte[] Pixels { get; } = pixels.Length == width * height * 4 ? pixels : throw new ArgumentException("Pixel data does not match the size.");

    public (byte B, byte G, byte R) At(int x, int y)
    {
        var offset = (Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)) * 4;
        return (Pixels[offset], Pixels[offset + 1], Pixels[offset + 2]);
    }

    /// <summary>Cuts out an area, enlarges it, and turns each pixel into one grey value with a border for the text reader.</summary>
    public ScreenImage Prepare(Area area, double scale, Func<byte, byte, byte, byte> shade, int border = 40)
    {
        int width = Math.Max(1, (int)((area.Right - area.Left) * scale)), height = Math.Max(1, (int)((area.Bottom - area.Top) * scale));
        int fullWidth = width + border * 2, fullHeight = height + border * 2;
        var output = new byte[fullWidth * fullHeight * 4];
        Array.Fill(output, (byte)255);
        for (var y = 0; y < height; y++)
        {
            double sourceY = Math.Clamp(area.Top + (y + 0.5) / scale - 0.5, 0, Height - 1);
            int y0 = (int)sourceY, y1 = Math.Min(Height - 1, y0 + 1);
            var fy = sourceY - y0;
            for (var x = 0; x < width; x++)
            {
                double sourceX = Math.Clamp(area.Left + (x + 0.5) / scale - 0.5, 0, Width - 1);
                int x0 = (int)sourceX, x1 = Math.Min(Width - 1, x0 + 1);
                var fx = sourceX - x0;
                byte Mix(int channel)
                {
                    double Value(int px, int py) => Pixels[(py * Width + px) * 4 + channel];
                    return (byte)Math.Round((Value(x0, y0) * (1 - fx) + Value(x1, y0) * fx) * (1 - fy) + (Value(x0, y1) * (1 - fx) + Value(x1, y1) * fx) * fy);
                }

                var grey = shade(Mix(2), Mix(1), Mix(0));
                var offset = ((y + border) * fullWidth + x + border) * 4;
                output[offset] = output[offset + 1] = output[offset + 2] = grey;
            }
        }

        return new ScreenImage(fullWidth, fullHeight, output);
    }

    /// <summary>The same picture side by side several times.</summary>
    public ScreenImage Repeat(int times)
    {
        var output = new byte[Pixels.Length * times];
        for (var y = 0; y < Height; y++)
        {
            for (var copy = 0; copy < times; copy++)
            {
                Array.Copy(Pixels, y * Width * 4, output, (y * times + copy) * Width * 4, Width * 4);
            }
        }

        return new ScreenImage(Width * times, Height, output);
    }

    /// <summary>Average colour difference (0 to 255) between two equally large areas at different places.</summary>
    public static double Difference(ScreenImage first, Area firstArea, ScreenImage second, Area secondArea)
    {
        long total = 0, count = 0;
        for (var y = 0; y < firstArea.Bottom - firstArea.Top; y += 2)
        {
            for (var x = 0; x < firstArea.Right - firstArea.Left; x += 2)
            {
                var a = first.At((int)firstArea.Left + x, (int)firstArea.Top + y);
                var b = second.At((int)secondArea.Left + x, (int)secondArea.Top + y);
                total += Math.Abs(a.B - b.B) + Math.Abs(a.G - b.G) + Math.Abs(a.R - b.R);
                count += 3;
            }
        }

        return count == 0 ? 0 : (double)total / count;
    }

    /// <summary>
    /// Keeps only white text that has a blue outline, in black on white. Everything that can be reached from the edge of
    /// the area without crossing the outline is background, even when it is as white as the text.
    /// </summary>
    public ScreenImage InsideOutline(Area area)
    {
        int left = (int)area.Left, top = (int)area.Top, width = (int)(area.Right - area.Left), height = (int)(area.Bottom - area.Top);
        var output = new byte[width * height * 4];
        Array.Fill(output, (byte)255);
        var outside = new bool[width * height];
        var next = new Stack<(int X, int Y)>();
        void Visit(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height || outside[y * width + x])
            {
                return;
            }

            var (b, g, r) = At(left + x, top + y);
            if (b - r > 45 && b - g > 45)
            {
                return;
            }

            outside[y * width + x] = true;
            next.Push((x, y));
        }

        for (var x = 0; x < width; x++)
        {
            Visit(x, 0);
            Visit(x, height - 1);
        }

        for (var y = 0; y < height; y++)
        {
            Visit(0, y);
            Visit(width - 1, y);
        }

        while (next.TryPop(out var place))
        {
            Visit(place.X - 1, place.Y);
            Visit(place.X + 1, place.Y);
            Visit(place.X, place.Y - 1);
            Visit(place.X, place.Y + 1);
        }

        for (var place = 0; place < outside.Length; place++)
        {
            if (!outside[place])
            {
                var (b, g, r) = At(left + place % width, top + place / width);
                output[place * 4] = output[place * 4 + 1] = output[place * 4 + 2] = (byte)(255 - Math.Min(r, Math.Min(g, b)));
            }
        }

        return new ScreenImage(width, height, output);
    }

    /// <summary>Average colour difference (0 to 255) between the same area of two screenshots.</summary>
    public static double Difference(ScreenImage first, ScreenImage second, Area area)
    {
        if (first.Width != second.Width || first.Height != second.Height)
        {
            return 255;
        }

        long total = 0, count = 0;
        for (var y = Math.Max(0, (int)area.Top); y < Math.Min(first.Height, (int)area.Bottom); y += 2)
        {
            for (var x = Math.Max(0, (int)area.Left); x < Math.Min(first.Width, (int)area.Right); x += 2)
            {
                var a = first.At(x, y);
                var b = second.At(x, y);
                total += Math.Abs(a.B - b.B) + Math.Abs(a.G - b.G) + Math.Abs(a.R - b.R);
                count += 3;
            }
        }

        return count == 0 ? 0 : (double)total / count;
    }
}
