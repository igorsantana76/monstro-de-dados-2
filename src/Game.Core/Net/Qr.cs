using System.Text;

namespace Game.Core.Net;

/// <summary>
/// A small QR encoder for invitations: byte mode, error correction M, versions 1 to 10. The matrix has no quiet zone;
/// the renderer leaves a white margin around it.
/// </summary>
public static class Qr
{
    private sealed record Blocks(int Count, int Data, int Ec);

    // Error correction M: data codewords and the block layout of each version (ISO/IEC 18004 table 9).
    private static readonly int[] DataCodewords = [0, 16, 28, 44, 64, 86, 108, 124, 154, 182, 216];
    private static readonly Blocks[][] Layout =
    [
        [],
        [new(1, 16, 10)],
        [new(1, 28, 16)],
        [new(1, 44, 26)],
        [new(2, 32, 18)],
        [new(2, 43, 24)],
        [new(4, 27, 16)],
        [new(4, 31, 18)],
        [new(2, 38, 22), new(2, 39, 22)],
        [new(3, 36, 22), new(2, 37, 22)],
        [new(4, 43, 26), new(1, 44, 26)],
    ];
    private static readonly int[][] Alignment =
    [
        [],
        [],
        [6, 18],
        [6, 22],
        [6, 26],
        [6, 30],
        [6, 34],
        [6, 22, 38],
        [6, 24, 42],
        [6, 26, 46],
        [6, 28, 50],
    ];

    /// <summary>The modules of the QR code, dark = true. Square, version 1 at 17 modules; larger as needed.</summary>
    public static bool[,] Encode(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int version = 0;
        for (int v = 1; v <= 10; v++)
        {
            int countBits = v <= 9 ? 8 : 16;
            int capacityBits = DataCodewords[v] * 8 - 4 - countBits;
            if (bytes.Length * 8 <= capacityBits) { version = v; break; }
        }
        if (version == 0) throw new ArgumentException("texto longo demais para o QR", nameof(text));

        byte[] data = Data(bytes, version);
        byte[] all = Interleave(data, version);
        int size = 17 + 4 * version;
        bool[,] modules = new bool[size, size];
        bool[,] function = new bool[size, size];

        void SetFunction(int r, int c, bool dark)
        {
            if (r < 0 || c < 0 || r >= size || c >= size) return;
            function[r, c] = true;
            modules[r, c] = dark;
        }

        void Finder(int top, int left)
        {
            for (int dr = -1; dr <= 7; dr++)
            for (int dc = -1; dc <= 7; dc++)
            {
                int r = top + dr, c = left + dc;
                if (r < 0 || c < 0 || r >= size || c >= size) continue;
                function[r, c] = true;
                bool dark = dr is >= 0 and <= 6 && dc is >= 0 and <= 6
                    && (dr is 0 or 6 || dc is 0 or 6 || (dr is >= 2 and <= 4 && dc is >= 2 and <= 4));
                modules[r, c] = dark;
            }
        }
        Finder(0, 0);
        Finder(0, size - 7);
        Finder(size - 7, 0);

        // Timing patterns.
        for (int i = 8; i < size - 8; i++)
        {
            if (!function[6, i]) SetFunction(6, i, i % 2 == 0);
            if (!function[i, 6]) SetFunction(i, 6, i % 2 == 0);
        }

        // Alignment patterns, skipping the ones that would overlap a finder.
        int[] centers = Alignment[version];
        foreach (int cr in centers)
        foreach (int cc in centers)
        {
            if ((cr <= 8 && cc <= 8) || (cr <= 8 && cc >= size - 9) || (cr >= size - 9 && cc <= 8)) continue;
            for (int dr = -2; dr <= 2; dr++)
            for (int dc = -2; dc <= 2; dc++)
            {
                bool dark = Math.Abs(dr) == 2 || Math.Abs(dc) == 2 || (dr == 0 && dc == 0);
                SetFunction(cr + dr, cc + dc, dark);
            }
        }

        // Dark module and the space of the format information.
        SetFunction(size - 8, 8, true);
        int[,] first =
        {
            { 8, 0 }, { 8, 1 }, { 8, 2 }, { 8, 3 }, { 8, 4 }, { 8, 5 }, { 8, 7 }, { 8, 8 },
            { 7, 8 }, { 5, 8 }, { 4, 8 }, { 3, 8 }, { 2, 8 }, { 1, 8 }, { 0, 8 },
        };
        int[,] second =
        {
            { size - 1, 8 }, { size - 2, 8 }, { size - 3, 8 }, { size - 4, 8 }, { size - 5, 8 }, { size - 6, 8 }, { size - 7, 8 },
            { 8, size - 8 }, { 8, size - 7 }, { 8, size - 6 }, { 8, size - 5 }, { 8, size - 4 }, { 8, size - 3 }, { 8, size - 2 }, { 8, size - 1 },
        };
        for (int i = 0; i < 15; i++)
        {
            function[first[i, 0], first[i, 1]] = true;
            function[second[i, 0], second[i, 1]] = true;
        }

        if (version >= 7)
        {
            int bits = version;
            int rem = bits;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int value = (bits << 12) | rem;
            for (int i = 0; i < 18; i++)
            {
                bool dark = ((value >> i) & 1) != 0;
                SetFunction(i / 3, size - 11 + i % 3, dark);
                SetFunction(size - 11 + i % 3, i / 3, dark);
            }
        }

        // Data, in the two-column zigzag from the bottom-right corner, mask 0.
        int totalBits = all.Length * 8, bit = 0;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            bool up = ((right + 1) & 2) == 0;
            for (int step = 0; step < size; step++)
            for (int side = 0; side < 2; side++)
            {
                int r = up ? size - 1 - step : step, c = right - side;
                if (function[r, c]) continue;
                bool dark = bit < totalBits && ((all[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                bit++;
                if ((r + c) % 2 == 0) dark = !dark;
                modules[r, c] = dark;
            }
        }

        // Format bits for level M (00) and mask 0.
        int format = 0;
        int rest = format;
        for (int i = 0; i < 10; i++) rest = (rest << 1) ^ ((rest >> 9) * 0x537);
        int fmt = ((format << 10) | rest) ^ 0x5412;
        for (int i = 0; i < 15; i++)
        {
            bool dark = ((fmt >> i) & 1) != 0;
            modules[first[i, 0], first[i, 1]] = dark;
            modules[second[i, 0], second[i, 1]] = dark;
        }
        return modules;
    }

    private static byte[] Data(byte[] bytes, int version)
    {
        int countBits = version <= 9 ? 8 : 16;
        int capacity = DataCodewords[version];
        var bits = new List<bool>(capacity * 8);
        void Put(int value, int count) { for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
        Put(4, 4);
        Put(bytes.Length, countBits);
        foreach (byte b in bytes) Put(b, 8);
        int left = capacity * 8 - bits.Count;
        Put(0, Math.Min(4, left));
        while (bits.Count % 8 != 0) bits.Add(false);
        var data = new List<byte>(capacity);
        for (int i = 0; i < bits.Count; i += 8)
        {
            int value = 0;
            for (int k = 0; k < 8; k++) value = value << 1 | (bits[i + k] ? 1 : 0);
            data.Add((byte)value);
        }
        bool pad = true;
        while (data.Count < capacity) { data.Add((byte)(pad ? 0xEC : 0x11)); pad = !pad; }
        return [.. data];
    }

    private static byte[] Interleave(byte[] data, int version)
    {
        var blocks = new List<(byte[] Data, byte[] Ec)>();
        int at = 0;
        foreach (Blocks group in Layout[version])
        {
            for (int n = 0; n < group.Count; n++)
            {
                byte[] part = data.AsSpan(at, group.Data).ToArray();
                at += group.Data;
                blocks.Add((part, ErrorCorrection(part, group.Ec)));
            }
        }
        var result = new List<byte>();
        int maxData = blocks.Max(b => b.Data.Length), maxEc = blocks.Max(b => b.Ec.Length);
        for (int i = 0; i < maxData; i++) foreach (var b in blocks) if (i < b.Data.Length) result.Add(b.Data[i]);
        for (int i = 0; i < maxEc; i++) foreach (var b in blocks) if (i < b.Ec.Length) result.Add(b.Ec[i]);
        return [.. result];
    }

    private static readonly byte[] Exp = BuildExp();
    private static readonly byte[] Log = BuildLog();

    private static byte[] BuildExp()
    {
        byte[] exp = new byte[512];
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            exp[i] = (byte)x;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= 0x11D;
        }
        for (int i = 255; i < 512; i++) exp[i] = exp[i - 255];
        return exp;
    }

    private static byte[] BuildLog()
    {
        byte[] log = new byte[256];
        for (int i = 0; i < 255; i++) log[Exp[i]] = (byte)i;
        return log;
    }

    private static byte Mul(byte a, byte b) => a == 0 || b == 0 ? (byte)0 : Exp[Log[a] + Log[b]];

    private static byte[] ErrorCorrection(byte[] data, int count)
    {
        // Generator polynomial of the Reed-Solomon code, high coefficient first.
        byte[] gen = new byte[count + 1];
        gen[0] = 1;
        for (int i = 0; i < count; i++)
            for (int j = i + 1; j >= 1; j--)
                gen[j] ^= Mul(gen[j - 1], Exp[i]);
        byte[] ec = new byte[count];
        foreach (byte b in data)
        {
            byte factor = (byte)(b ^ ec[0]);
            for (int j = 0; j < count; j++)
            {
                ec[j] = (byte)((j == count - 1 ? 0 : ec[j + 1]) ^ Mul(gen[j + 1], factor));
            }
        }
        return ec;
    }
}
