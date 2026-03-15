using System.IO.Compression;

namespace CustomFoilSolver.Visualization;

internal sealed class PngCanvas
{
    private readonly byte[] pixels;

    public PngCanvas(int width, int height, RgbaColor background)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Canvas width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Canvas height must be positive.");
        }

        Width = width;
        Height = height;
        pixels = new byte[width * height * 4];
        Clear(background);
    }

    public int Width { get; }

    public int Height { get; }

    public void Clear(RgbaColor color)
    {
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = color.R;
            pixels[index + 1] = color.G;
            pixels[index + 2] = color.B;
            pixels[index + 3] = color.A;
        }
    }

    public void FillRect(double x, double y, double width, double height, RgbaColor color)
    {
        var left = ClampToPixelIndex(Math.Floor(x), Width);
        var top = ClampToPixelIndex(Math.Floor(y), Height);
        var right = ClampToPixelIndex(Math.Ceiling(x + width), Width);
        var bottom = ClampToPixelIndex(Math.Ceiling(y + height), Height);

        for (var pixelY = top; pixelY < bottom; pixelY++)
        {
            for (var pixelX = left; pixelX < right; pixelX++)
            {
                SetPixel(pixelX, pixelY, color);
            }
        }
    }

    public void StrokeRect(double x, double y, double width, double height, RgbaColor color, int thickness = 1)
    {
        FillRect(x, y, width, thickness, color);
        FillRect(x, y + height - thickness, width, thickness, color);
        FillRect(x, y, thickness, height, color);
        FillRect(x + width - thickness, y, thickness, height, color);
    }

    public void DrawLine(double x0, double y0, double x1, double y1, RgbaColor color, int thickness = 1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (steps <= double.Epsilon)
        {
            PlotThickPoint((int)Math.Round(x0, MidpointRounding.AwayFromZero), (int)Math.Round(y0, MidpointRounding.AwayFromZero), color, thickness);
            return;
        }

        var stepX = dx / steps;
        var stepY = dy / steps;
        var x = x0;
        var y = y0;
        for (var step = 0; step <= (int)Math.Ceiling(steps); step++)
        {
            PlotThickPoint((int)Math.Round(x, MidpointRounding.AwayFromZero), (int)Math.Round(y, MidpointRounding.AwayFromZero), color, thickness);
            x += stepX;
            y += stepY;
        }
    }

    public void DrawPolyline(IReadOnlyList<(double X, double Y)> points, RgbaColor color, int thickness = 1, bool closed = false)
    {
        if (points.Count < 2)
        {
            return;
        }

        for (var index = 1; index < points.Count; index++)
        {
            DrawLine(points[index - 1].X, points[index - 1].Y, points[index].X, points[index].Y, color, thickness);
        }

        if (closed)
        {
            DrawLine(points[^1].X, points[^1].Y, points[0].X, points[0].Y, color, thickness);
        }
    }

    public void FillPolygon(IReadOnlyList<(double X, double Y)> points, RgbaColor color)
    {
        if (points.Count < 3)
        {
            return;
        }

        var minY = Math.Max(0, (int)Math.Floor(points.Min(point => point.Y)));
        var maxY = Math.Min(Height - 1, (int)Math.Ceiling(points.Max(point => point.Y)));

        for (var pixelY = minY; pixelY <= maxY; pixelY++)
        {
            var scanY = pixelY + 0.5;
            var intersections = new List<double>();
            for (var index = 0; index < points.Count; index++)
            {
                var current = points[index];
                var next = points[(index + 1) % points.Count];
                var minEdgeY = Math.Min(current.Y, next.Y);
                var maxEdgeY = Math.Max(current.Y, next.Y);
                if (scanY < minEdgeY || scanY >= maxEdgeY || Math.Abs(next.Y - current.Y) <= double.Epsilon)
                {
                    continue;
                }

                var t = (scanY - current.Y) / (next.Y - current.Y);
                intersections.Add(current.X + (t * (next.X - current.X)));
            }

            intersections.Sort();
            for (var index = 0; index + 1 < intersections.Count; index += 2)
            {
                var left = Math.Max(0, (int)Math.Floor(intersections[index]));
                var right = Math.Min(Width - 1, (int)Math.Ceiling(intersections[index + 1]));
                for (var pixelX = left; pixelX <= right; pixelX++)
                {
                    SetPixel(pixelX, pixelY, color);
                }
            }
        }
    }

    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var stream = File.Create(path);
        WritePng(stream);
    }

    private void PlotThickPoint(int centerX, int centerY, RgbaColor color, int thickness)
    {
        var radius = Math.Max(0, thickness - 1);
        for (var offsetY = -radius; offsetY <= radius; offsetY++)
        {
            for (var offsetX = -radius; offsetX <= radius; offsetX++)
            {
                SetPixel(centerX + offsetX, centerY + offsetY, color);
            }
        }
    }

    private void SetPixel(int x, int y, RgbaColor color)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }

        var index = ((y * Width) + x) * 4;
        pixels[index] = color.R;
        pixels[index + 1] = color.G;
        pixels[index + 2] = color.B;
        pixels[index + 3] = color.A;
    }

    private void WritePng(Stream output)
    {
        output.Write(PngConstants.Signature, 0, PngConstants.Signature.Length);
        WriteChunk(output, "IHDR", BuildHeaderData());
        WriteChunk(output, "IDAT", BuildCompressedImageData());
        WriteChunk(output, "IEND", []);
    }

    private byte[] BuildHeaderData()
    {
        var data = new byte[13];
        WriteBigEndian(data, 0, Width);
        WriteBigEndian(data, 4, Height);
        data[8] = 8;
        data[9] = 6;
        data[10] = 0;
        data[11] = 0;
        data[12] = 0;
        return data;
    }

    private byte[] BuildCompressedImageData()
    {
        using var rawData = new MemoryStream();
        for (var y = 0; y < Height; y++)
        {
            rawData.WriteByte(0);
            rawData.Write(pixels, y * Width * 4, Width * 4);
        }

        rawData.Position = 0;
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            rawData.CopyTo(zlib);
        }

        return compressed.ToArray();
    }

    private static void WriteChunk(Stream output, string chunkType, byte[] data)
    {
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(chunkType);
        var lengthBytes = new byte[4];
        WriteBigEndian(lengthBytes, 0, data.Length);
        output.Write(lengthBytes, 0, lengthBytes.Length);
        output.Write(typeBytes, 0, typeBytes.Length);
        output.Write(data, 0, data.Length);

        var crc = Crc32.Compute(typeBytes, data);
        var crcBytes = new byte[4];
        WriteBigEndian(crcBytes, 0, unchecked((int)crc));
        output.Write(crcBytes, 0, crcBytes.Length);
    }

    private static void WriteBigEndian(byte[] target, int offset, int value)
    {
        target[offset] = (byte)((value >> 24) & 0xFF);
        target[offset + 1] = (byte)((value >> 16) & 0xFF);
        target[offset + 2] = (byte)((value >> 8) & 0xFF);
        target[offset + 3] = (byte)(value & 0xFF);
    }

    private static int ClampToPixelIndex(double value, int limit)
    {
        return (int)Math.Clamp(value, 0, limit);
    }

    private static class PngConstants
    {
        public static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    }

    private static class Crc32
    {
        private static readonly uint[] Table = BuildTable();

        public static uint Compute(byte[] typeBytes, byte[] data)
        {
            var crc = uint.MaxValue;
            crc = Update(crc, typeBytes);
            crc = Update(crc, data);
            return ~crc;
        }

        private static uint Update(uint seed, byte[] buffer)
        {
            var crc = seed;
            for (var index = 0; index < buffer.Length; index++)
            {
                crc = Table[(crc ^ buffer[index]) & 0xFF] ^ (crc >> 8);
            }

            return crc;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint index = 0; index < table.Length; index++)
            {
                var crc = index;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) == 1 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
                }

                table[index] = crc;
            }

            return table;
        }
    }
}

internal readonly record struct RgbaColor(byte R, byte G, byte B, byte A = 255)
{
    public static RgbaColor FromHex(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var hex = value.StartsWith('#') ? value[1..] : value;
        return hex.Length switch
        {
            6 => new RgbaColor(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex.Substring(2, 2), 16),
                Convert.ToByte(hex.Substring(4, 2), 16),
                255),
            8 => new RgbaColor(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex.Substring(2, 2), 16),
                Convert.ToByte(hex.Substring(4, 2), 16),
                Convert.ToByte(hex.Substring(6, 2), 16)),
            _ => throw new ArgumentException("Hex colors must have 6 or 8 characters.", nameof(value)),
        };
    }
}
