using System.Collections.Concurrent;
using System.Globalization;
using Game.Core;

// Plays many runs with the autopilot, without a screen, and tells how many it wins with each monster.
// Usage: dotnet run -c Release --project tools/Balance -- [options]
//   --monsters zunzo,glub   only these (all by default)
//   --difficulties 0,1,2    0 = Normal (the default), 1 = Desafio, 2 = Hardcore
//   --runs 300              runs per monster and difficulty, shared evenly by the maps
//   --seed 0                first seed; confirm a result with another one, such as 100000
//   --set monsters:zunzo.maxHp=95,ults:zunzo.damage=20     tries values without touching the files
//   --sweep monsters:zunzo.baseStats.damage=0,0.2,0.4      measures once per value; {id} in the path stands for each monster
//   --target 45-50          marks who is outside
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string Option(string name, string fallback) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : fallback;

string? folder = Directory.GetCurrentDirectory();
while (folder is not null && !File.Exists(Path.Combine(folder, "Game.slnx"))) folder = Path.GetDirectoryName(folder);
if (folder is null) throw new InvalidOperationException("run it from inside the repository");
folder = Path.Combine(folder, "content");

int runs = int.Parse(Option("--runs", "300"));
ulong first = ulong.Parse(Option("--seed", "0"));
int[] difficulties = [.. Option("--difficulties", "0").Split(',').Select(int.Parse)];
float[] target = [.. Option("--target", "45-50").Split('-').Select(float.Parse)];
Content plain = Content.Load(folder);
string[] monsters = Option("--monsters", "") is { Length: > 0 } some ? some.Split(',') : [.. plain.Monsters.Select(m => m.Id)];
foreach (string id in monsters) if (plain.Monsters.All(m => m.Id != id)) throw new ArgumentException($"no monster '{id}'");
string[] set = Option("--set", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
string sweep = Option("--sweep", "");
string[] values = sweep == "" ? [""] : sweep[(sweep.IndexOf('=') + 1)..].Split(',');

Console.WriteLine($"{runs} runs each, seeds from {first}; the margin is two standard errors");
Console.WriteLine($"{"monster",-11}{"level",-7}{"value",-9}{"wins",6}{"margin",8}   per map          time  kills  level");
foreach (string value in values)
    foreach (string id in monsters)
    {
        Content content = Load(sweep == "" ? set : [.. set, sweep[..(sweep.IndexOf('=') + 1)].Replace("{id}", id) + value]);
        foreach (int difficulty in difficulties) Measure(content, id, difficulty, value);
    }

Content Load(string[] changes)
{
    var files = new Dictionary<string, Dictionary<string, string>>();
    foreach (string change in changes)
    {
        int colon = change.IndexOf(':'), equals = change.IndexOf('=');
        if (colon < 0 || equals < colon) throw new ArgumentException($"'{change}' is not file:path=value");
        string file = change[..colon] + ".json", path = change[(colon + 1)..equals];
        if (Settings.Parse(File.ReadAllText(Path.Combine(folder, file))).All(s => s.Path != path)) throw new ArgumentException($"{file} has no '{path}'");
        if (!files.TryGetValue(file, out var into)) files[file] = into = [];
        into[path] = change[(equals + 1)..];
    }
    return Content.Load(file =>
    {
        string text = File.ReadAllText(Path.Combine(folder, file));
        return files.TryGetValue(file, out var into) ? Settings.Apply(text, into) : text;
    });
}

void Measure(Content content, string id, int difficulty, string value)
{
    int maps = content.Maps.Length;
    var results = new ConcurrentBag<(int Map, bool Won, float Time, int Kills, int Level)>();
    Parallel.For(0, runs, i =>
    {
        ulong seed = first + (ulong)(i / maps) + 1;
        using var sim = new Simulation(content, content.Monsters.First(m => m.Id == id), seed, map: i % maps, difficulty: difficulty) { Idle = true };
        // Far more than a run lasts, so that a stuck one ends and counts as lost.
        for (int step = 0; step < 60 * 60 * 20 && sim.Outcome == Outcome.Running; step++)
        {
            // Cards are dealt at random, so the first is as good as any. Evolutions are not: each pair of branches gets its share of the runs.
            if (sim.Decision is { } decision) sim.Choose(decision.Cards[0].Kind == CardKind.Evolve ? (int)(seed >> sim.Player.Stage & 1) : 0);
            sim.Step(default);
        }
        results.Add((i % maps, sim.Outcome == Outcome.Won, sim.TotalTime, sim.Player.Kills, sim.Player.Level));
    });
    double Wins(IEnumerable<(int Map, bool Won, float Time, int Kills, int Level)> of) => of.Average(r => r.Won ? 100.0 : 0);
    double wins = Wins(results), margin = 2 * Math.Sqrt(Math.Max(wins, 1) * Math.Max(100 - wins, 1) / runs);
    string perMap = string.Join(' ', Enumerable.Range(0, maps).Select(m => $"{Wins(results.Where(r => r.Map == m)),3:0}%"));
    string mark = sweep != "" || difficulty != 0 ? "" : wins < target[0] ? "  below" : wins > target[1] ? "  above" : "  ok";
    Console.WriteLine($"{id,-11}{difficulty,-7}{value,-9}{wins,5:0.0}%{margin,7:0.0}   {perMap,-15}{results.Average(r => r.Time),5:0}s{results.Average(r => r.Kills),7:0}{results.Average(r => r.Level),7:0.0}{mark}");
}
