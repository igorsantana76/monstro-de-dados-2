using System.Diagnostics;
using System.Text;

namespace SoundGen;

public readonly record struct Note(double At, double Length, double Pitch, double Power);

/// <summary>Talks to the two outside programs: fluidsynth plays recorded instruments, ffmpeg packs the result as Ogg Vorbis.</summary>
public static class Files
{
    public static string SoundFont = "/usr/share/sounds/sf3/MuseScore_General_Full.sf3";
    private static readonly string Work = Directory.CreateTempSubdirectory("soundgen").FullName;
    private static int s_number;

    /// <summary>Plays notes (times in seconds) on a General MIDI instrument; <paramref name="kit"/> selects the drum channel.</summary>
    public static Buffer Play(int program, IEnumerable<Note> notes, bool kit = false)
    {
        string name = Path.Combine(Work, $"{Interlocked.Increment(ref s_number)}");
        const int ticks = 960; // per second: 480 a beat at 120 bpm
        int channel = kit ? 9 : 0;
        var events = new List<(int At, int Order, byte[] Data)> { (0, 0, [(byte)(0xC0 | channel), (byte)program]) };
        foreach (Note n in notes)
        {
            int at = (int)Math.Round(Math.Max(0, n.At) * ticks), end = Math.Max(at + 1, (int)Math.Round((n.At + n.Length) * ticks) - 1);
            byte key = (byte)Math.Round(n.Pitch), power = (byte)Math.Clamp(n.Power * 127, 1, 127);
            events.Add((at, 2, [(byte)(0x90 | channel), key, power]));
            events.Add((end, 1, [(byte)(0x80 | channel), key, 0]));
        }
        var track = new List<byte>();
        int now = 0;
        foreach ((int at, _, byte[] data) in events.OrderBy(e => e.At).ThenBy(e => e.Order))
        {
            uint wait = (uint)(at - now);
            for (int shift = 21; shift > 0; shift -= 7) if (wait >> shift != 0) track.Add((byte)(wait >> shift & 127 | 128));
            track.Add((byte)(wait & 127));
            track.AddRange(data);
            now = at;
        }
        track.AddRange([0, 0xFF, 0x2F, 0]);
        using (var midi = new BinaryWriter(File.Create(name + ".mid")))
        {
            midi.Write(Encoding.ASCII.GetBytes("MThd"));
            midi.Write([0, 0, 0, 6, 0, 0, 0, 1, 480 >> 8, 480 & 255]);
            midi.Write(Encoding.ASCII.GetBytes("MTrk"));
            midi.Write([(byte)(track.Count >> 24), (byte)(track.Count >> 16), (byte)(track.Count >> 8), (byte)track.Count]);
            midi.Write(track.ToArray());
        }
        Run("fluidsynth", "-ni", "-q", "-R", "0", "-C", "0", "-g", "0.8", "-r", $"{Buffer.Rate}", "-O", "s16", "-T", "wav", "-F", name + ".wav", SoundFont, name + ".mid");
        return ReadWav(name + ".wav");
    }

    private static Buffer ReadWav(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        int at = 12;
        while (Encoding.ASCII.GetString(bytes, at, 4) != "data") at += 8 + BitConverter.ToInt32(bytes, at + 4);
        int length = Math.Min(BitConverter.ToInt32(bytes, at + 4), bytes.Length - at - 8) / 4;
        var b = new Buffer(length);
        for (int i = 0; i < length; i++)
        {
            b.L[i] = BitConverter.ToInt16(bytes, at + 8 + i * 4) / 32768f;
            b.R[i] = BitConverter.ToInt16(bytes, at + 10 + i * 4) / 32768f;
        }
        return b;
    }

    public static void WriteOgg(Buffer b, string path, double quality, bool mono = false)
    {
        string wav = Path.Combine(Work, Path.GetFileNameWithoutExtension(path) + ".out.wav");
        using (var file = new BinaryWriter(File.Create(wav)))
        {
            file.Write(Encoding.ASCII.GetBytes("RIFF"));
            file.Write(36 + b.Length * 4);
            file.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            file.Write(16);
            file.Write((short)1);
            file.Write((short)2);
            file.Write(Buffer.Rate);
            file.Write(Buffer.Rate * 4);
            file.Write((short)4);
            file.Write((short)16);
            file.Write(Encoding.ASCII.GetBytes("data"));
            file.Write(b.Length * 4);
            for (int i = 0; i < b.Length; i++)
            {
                file.Write((short)Math.Clamp(b.L[i] * 32767, -32768, 32767));
                file.Write((short)Math.Clamp(b.R[i] * 32767, -32768, 32767));
            }
        }
        // Fixed stream number and no encoder name, so that the same sounds give the same files.
        Run("ffmpeg", "-y", "-loglevel", "error", "-i", wav, "-map_metadata", "-1", "-ac", mono ? "1" : "2", "-c:a", "libvorbis", "-q:a",
            quality.ToString(System.Globalization.CultureInfo.InvariantCulture), "-serial_offset", "1", "-fflags", "+bitexact", "-flags:a", "+bitexact", path);
    }

    private static void Run(string program, params string[] arguments)
    {
        try
        {
            using Process process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
            process.OutputDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException($"{program}: {errors}");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException($"{program} is missing. On Ubuntu: apt-get install fluidsynth musescore-general-soundfont ffmpeg");
        }
    }

    public static void Clean() => Directory.Delete(Work, true);
}
