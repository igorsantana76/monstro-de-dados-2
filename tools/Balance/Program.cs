using System.Diagnostics;
using System.Globalization;
using BalanceTool;
using Game.Core;

string root = FindRoot();
string contentDirectory = Path.Combine(root, "content");
Content content = Content.Load(contentDirectory);

string command = args.Length > 0 ? args[0] : "help";
if (command == "run")
{
    if (args.Length < 2) { Console.Error.WriteLine("uso: balance run <cenario.json> [saida.csv]"); return 2; }
    string scenarioPath = Path.GetFullPath(args[1]);
    Scenario scenario = Scenario.Load(scenarioPath);
    string outPath = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.Combine(root, "artifacts", "balance", scenario.Name + ".csv");

    MonsterDef[] heroes = scenario.Heroes.Length == 0 || scenario.Heroes.Contains("all")
        ? content.Monsters
        : [.. scenario.Heroes.Select(id => content.Monsters.FirstOrDefault(m => m.Id == id)
            ?? throw new InvalidDataException($"herói desconhecido: {id}"))];
    ulong[] seeds = scenario.EffectiveSeeds();
    var pairs = (from hero in heroes from seed in seeds select (hero, seed)).ToArray();
    var results = new RunResult[pairs.Length];
    int threads = int.TryParse(Environment.GetEnvironmentVariable("BALANCE_THREADS"), out int chosen)
        ? Math.Max(1, chosen) : Environment.ProcessorCount;
    var clock = Stopwatch.StartNew();
    int done = 0;
    Parallel.For(0, pairs.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
    {
        results[i] = Runner.Run(content, scenario, pairs[i].hero, pairs[i].seed);
        int n = Interlocked.Increment(ref done);
        if (pairs.Length <= 40 || n % Math.Max(1, pairs.Length / 20) == 0)
            lock (results) Console.WriteLine($"  [{n}/{pairs.Length}] {results[i].Hero} seed {results[i].Seed}: {results[i].Outcome} {results[i].Time:0}s nível {results[i].Level}");
    });
    clock.Stop();

    Runner.WriteCsv(outPath, results);
    string offersPath = Path.ChangeExtension(outPath, ".offers.csv");
    Runner.WriteOffers(offersPath, results);
    Console.WriteLine();
    Summary(results, scenario);
    Console.WriteLine();
    Console.WriteLine($"{pairs.Length} partidas em {clock.Elapsed.TotalSeconds:0.0}s ({pairs.Length / Math.Max(0.01, clock.Elapsed.TotalSeconds):0.0} partidas/s), {threads} threads");
    Console.WriteLine($"Resultados: {outPath}");
    Console.WriteLine($"Ofertas:    {offersPath}");
    return 0;
}
if (command == "report")
{
    if (args.Length < 2) { Console.Error.WriteLine("uso: balance report <resultados.csv> [relatorio.html]"); return 2; }
    string csvPath = Path.GetFullPath(args[1]);
    string htmlPath = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.ChangeExtension(csvPath, ".html");
    Report.Build(csvPath, htmlPath);
    Console.WriteLine($"Relatório: {htmlPath}");
    return 0;
}
Console.WriteLine("Balance lab");
Console.WriteLine("  run <cenario.json> [saida.csv]     joga o cenário em paralelo e grava uma linha por partida");
Console.WriteLine("  report <resultados.csv> [html]     gera o relatório HTML a partir do CSV");
return 0;

static string FindRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "content"))) directory = directory.Parent;
    return directory?.FullName ?? Directory.GetCurrentDirectory();
}

static void Summary(RunResult[] results, Scenario scenario)
{
    Console.WriteLine($"Cenário {scenario.Name}: mapa {scenario.Map}, dificuldade {scenario.Difficulty}, piloto {scenario.Autopilot}");
    Console.WriteLine("herói          vitórias  taxa   tempo  nv4:00 nv5:00 nv6:00 evo1   evo2   dano   tomado  roubovida");
    foreach (var group in results.GroupBy(r => r.Hero))
    {
        RunResult[] list = [.. group];
        int wins = list.Count(r => r.Won);
        float Avg(Func<RunResult, float> value) => list.Average(value);
        float AvgLevel(Func<RunResult, int> value)
        {
            int[] levels = [.. list.Select(value).Where(v => v >= 0)];
            return levels.Length > 0 ? (float)levels.Average() : -1;
        }
        float AvgPositive(Func<RunResult, float> value)
        {
            float[] values = [.. list.Select(value).Where(v => v >= 0)];
            return values.Length > 0 ? values.Average() : -1;
        }
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{group.Key,-14} {wins,4}/{list.Length,-4} {100f * wins / list.Length,5:0.0}% {Avg(r => r.Time),6:0}s {AvgLevel(r => r.Level240),6:0.0} {AvgLevel(r => r.Level300),6:0.0} {AvgLevel(r => r.Level360),6:0.0} {AvgPositive(r => r.Evo1At),5:0}s {AvgPositive(r => r.Evo2At),5:0}s {Avg(r => r.Damage),6:0} {Avg(r => r.DamageTaken),7:0} {Avg(r => r.LifestealHealed),8:0}"));
    }
    int allWins = results.Count(r => r.Won);
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"total: {allWins}/{results.Length} ({100f * allWins / results.Length:0.0}% de vitória)"));
}
