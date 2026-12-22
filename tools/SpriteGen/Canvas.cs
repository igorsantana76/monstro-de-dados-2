using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SpriteGen;

/// <summary>RGBA8888 pixels (0xRRGGBBAA) with a minimal PNG writer, so the tool needs no packages.</summary>
internal sealed class Canvas(int width, int height)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    private readonly uint[] _pixels = new uint[width * height];

    public uint this[int x, int y]
    {
        get => x >= 0 && y >= 0 && x < Width && y < Height ? _pixels[y * Width + x] : 0;
        set { if (x >= 0 && y >= 0 && x < Width && y < Height) _pixels[y * Width + x] = value; }
    }

    public void Blit(Canvas source, int atX, int atY)
    {
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                this[atX + x, atY + y] = source[x, y];
    }

    public void Fill(int x, int y, int w, int h, uint color)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++) this[i, j] = color;
    }

    /// <summary>An ellipse shaded as a sphere: ramp runs dark to light, lit from the top left.</summary>
    public void Ball(float cx, float cy, float rx, float ry, uint[] ramp)
    {
        for (int y = (int)(cy - ry) - 1; y <= cy + ry + 1; y++)
            for (int x = (int)(cx - rx) - 1; x <= cx + rx + 1; x++)
            {
                float nx = (x + 0.5f - cx) / rx, ny = (y + 0.5f - cy) / ry;
                float d = nx * nx + ny * ny;
                if (d > 1) continue;
                float light = (-0.5f * nx - 0.62f * ny + 0.6f * MathF.Sqrt(1 - d)) * 0.5f + 0.5f;
                this[x, y] = ramp[Math.Clamp((int)(light * ramp.Length), 0, ramp.Length - 1)];
            }
    }

    /// <summary>Surrounds the shape; the lit top-left side gets the softer tone.</summary>
    public void Outline(uint shadowSide, uint litSide)
    {
        var edge = new List<(int X, int Y, uint Color)>();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (this[x, y] != 0) continue;
                bool shadow = this[x - 1, y] != 0 || this[x, y - 1] != 0;
                bool lit = this[x + 1, y] != 0 || this[x, y + 1] != 0;
                if (shadow || lit) edge.Add((x, y, shadow ? shadowSide : litSide));
            }
        foreach ((int x, int y, uint color) in edge) this[x, y] = color;
    }

    public void SavePng(string path)
    {
        using FileStream file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Height);
        header[8] = 8; // bits per channel
        header[9] = 6; // RGBA
        Chunk(file, "IHDR", header);
        Span<byte> rgba = stackalloc byte[4];
        using var data = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionLevel.SmallestSize, leaveOpen: true))
            for (int y = 0; y < Height; y++)
            {
                zlib.WriteByte(0); // no row filter
                for (int x = 0; x < Width; x++)
                {
                    BinaryPrimitives.WriteUInt32BigEndian(rgba, this[x, y]);
                    zlib.Write(rgba);
                }
            }
        Chunk(file, "IDAT", data.ToArray());
        Chunk(file, "IEND", []);
    }

    private static void Chunk(Stream output, string type, byte[] data)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        output.Write(body);
        uint crc = ~0u;
        foreach (byte b in body)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        output.Write(number);
    }
}
