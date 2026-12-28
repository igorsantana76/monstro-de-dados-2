using SoundGen;

// Writes the sounds and tunes of assets/audio. Needs fluidsynth, ffmpeg and the MuseScore_General sound font:
//   apt-get install fluidsynth musescore-general-soundfont ffmpeg
// Usage: dotnet run -c Release --project tools/SoundGen [-- name name ...]   (nothing named = everything)
string root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "Game.slnx"))) root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Run it inside the repository.");
string audio = Path.Combine(root, "assets", "audio");
Directory.CreateDirectory(audio);
bool Wanted(string name) => args.Length == 0 || args.Contains(name);

// The beats of the tunes, which need none of those programs: "-- beats" writes only them.
foreach ((string name, Func<Song> write) in Songs.All)
    if (name != "music_menu" && (Wanted(name) || Wanted("beats")) && name["music_".Length..] is var map) File.WriteAllText(Path.Combine(root, "content", $"beats_{map}.json"), write().Score(map));

var log = new System.Collections.Concurrent.ConcurrentBag<string>();
try
{
    Parallel.ForEach(Effects.Names.Where(Wanted), new ParallelOptions { MaxDegreeOfParallelism = 3 }, name =>
    {
        SoundGen.Buffer sound = Effects.Render(name);
        Files.WriteOgg(sound, Path.Combine(audio, name + ".ogg"), 3);
        log.Add($"{name,-16} {sound.Length / (double)SoundGen.Buffer.Rate,6:0.00} s {Dsp.Loudness(sound),6:0.0} LUFS");
    });
    Parallel.ForEach(Songs.All.Where(s => Wanted(s.Name)), new ParallelOptions { MaxDegreeOfParallelism = 2 }, song =>
    {
        var parts = new Dictionary<string, double>();
        SoundGen.Buffer tune = song.Write().Render(parts);
        Files.WriteOgg(tune, Path.Combine(audio, song.Name + ".ogg"), 2.5);
        log.Add($"{song.Name,-16} {tune.Length / (double)SoundGen.Buffer.Rate,6:0.0} s {Dsp.Loudness(tune),6:0.0} LUFS  parts: {string.Join(' ', parts.OrderBy(p => p.Key).Select(p => $"{p.Key}:{p.Value:0}"))}");
    });
}
finally { Files.Clean(); }
foreach (string line in log.Order()) Console.WriteLine(line);
