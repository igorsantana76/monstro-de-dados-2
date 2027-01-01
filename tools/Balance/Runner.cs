using System.Globalization;
using System.Text;
using Game.Core;

namespace BalanceTool;

/// <summary>What one simulated run produced.</summary>
public sealed class RunResult
{
    public string Scenario = "", Hero = "";
    public ulong Seed;
    public int Map, Difficulty;
    public string Outcome = "";
    public bool Won, Victorious, Surviving, BossDefeated;
    public float Time, MapClock, BossCalledAt = -1, BossAt = -1, BossWait;
    public float Evo1At = -1, Evo2At = -1;
    public int Evo1Level = -1, Evo2Level = -1;
    public int Level = 1, Level240 = -1, Level300 = -1, Level360 = -1;
    public int Kills, Bits, ZipsOpened;
    public float Damage, DamageTaken, LifestealHealed, HpMax, Xp;
    public string Powers = "", Protocols = "", Modules = "", Stats = "", DamageBy = "", PowersAtBoss = "";
    public int AccountXp, Panels;
    public bool Miniboss;
    public readonly Dictionary<string, int> Offered = [];
    public readonly Dictionary<string, int> Picked = [];
}

/// <summary>Plays one full run with no screen, the autopilot steering and a fixed policy answering every card.</summary>
public static class Runner
{
    public const string CsvHeader = "scenario,hero,seed,map,difficulty,outcome,won,victorious,surviving,bossDefeated,time,mapClock,bossCalledAt,bossAt,bossWait,evo1At,evo1Level,evo2At,evo2Level,level,level240,level300,level360,kills,bits,zips,damage,damageTaken,lifestealHealed,hpMax,xp,powers,protocols,modules,stats,damageBy,powersAtBoss,accountXp,panelsOpened,miniboss";

    public static RunResult Run(Content content, Scenario scenario, MonsterDef hero, ulong seed)
    {
        var result = new RunResult
        {
            Scenario = scenario.Name, Hero = hero.Id, Seed = seed, Map = scenario.Map, Difficulty = scenario.Difficulty,
        };
        Policy policy = new(scenario, content);
        Profile? account = scenario.NewAccount ? new Profile() : null;
        account?.Begin(content, hero.Id);
        RunRules rules = account?.Rules(content) ?? new RunRules(ExtraPowerSlots: scenario.ExtraPowerSlots, ExtraProtocolSlots: scenario.ExtraProtocolSlots);
        using var sim = new Simulation(content, hero, seed, rules,
            scenario.Map, scenario.Difficulty, build: scenario.Build)
        {
            Idle = !scenario.StandStill,
            SeparateStreams = scenario.SeparateStreams,
        };
        sim.Player.Autopilot.Style = Math.Clamp(scenario.Autopilot, 0, 2);

        int lastSerial = -1;
        float bossCalledAt = -1, bossAt = -1;
        while (sim.Outcome == Outcome.Running && sim.TotalTime < scenario.MaxSeconds)
        {
            if (sim.Decision is { } decision)
            {
                if (sim.Player.DecisionSerial != lastSerial)
                {
                    lastSerial = sim.Player.DecisionSerial;
                    foreach (Card card in decision.Cards)
                    {
                        string key = Policy.Key(card);
                        result.Offered[key] = result.Offered.GetValueOrDefault(key) + 1;
                    }
                    if (decision.Cards.Any(c => c.Kind == CardKind.Evolve))
                    {
                        if (sim.Player.Stage == 0 && result.Evo1At < 0) { result.Evo1At = sim.TotalTime; result.Evo1Level = sim.Player.Level; }
                        if (sim.Player.Stage == 1 && result.Evo2At < 0) { result.Evo2At = sim.TotalTime; result.Evo2Level = sim.Player.Level; }
                    }
                }
                int pick = policy.Choose(sim, decision);
                Card picked = decision.Cards[Math.Clamp(pick, 0, decision.Cards.Length - 1)];
                sim.Choose(pick);
                if (ReferenceEquals(sim.Decision, decision))
                {
                    for (int i = decision.Cards.Length - 1; i >= 0 && ReferenceEquals(sim.Decision, decision); i--)
                        if (decision.Cards[i].Price <= sim.Player.Bits) { picked = decision.Cards[i]; sim.Choose(i); }
                }
                if (ReferenceEquals(sim.Decision, decision))
                    throw new InvalidOperationException($"{hero.Id} seed {seed}: could not answer '{decision.Title}'");
                string pickedKey = Policy.Key(picked);
                result.Picked[pickedKey] = result.Picked.GetValueOrDefault(pickedKey) + 1;
                continue;
            }
            sim.Step(default);
            if (sim.Time >= 240 && result.Level240 < 0) result.Level240 = sim.Player.Level;
            if (sim.Time >= 300 && result.Level300 < 0) result.Level300 = sim.Player.Level;
            if (sim.Time >= 360 && result.Level360 < 0) result.Level360 = sim.Player.Level;
            if (sim.BossCalled && bossCalledAt < 0)
            {
                bossCalledAt = sim.TotalTime;
                result.PowersAtBoss = string.Join(';', sim.Player.Powers.Select(s => $"{s.Def.Id}:{s.Level}"));
            }
            if (sim.BossDefeated && bossAt < 0) bossAt = sim.TotalTime;
            if (sim.Victorious && !scenario.PlayOn) break;
        }

        PlayerState p = sim.Player;
        result.Victorious = sim.Victorious;
        result.Surviving = sim.Surviving;
        result.BossDefeated = sim.BossDefeated;
        result.Won = sim.Victorious || sim.Outcome == Outcome.Won;
        result.Outcome = result.Won ? "win" : sim.Outcome == Outcome.Lost ? "loss" : "timeout";
        result.Time = sim.TotalTime;
        result.MapClock = sim.MapClock;
        result.BossCalledAt = bossCalledAt;
        result.BossAt = bossAt;
        result.BossWait = sim.WaitedForBoss;
        result.Level = p.Level;
        result.Level240 = result.Level240 < 0 && sim.Time >= 240 ? p.Level : result.Level240;
        result.Level300 = result.Level300 < 0 && sim.Time >= 300 ? p.Level : result.Level300;
        result.Level360 = result.Level360 < 0 && sim.Time >= 360 ? p.Level : result.Level360;
        result.Kills = p.Kills;
        result.Bits = p.Bits;
        result.ZipsOpened = p.ZipsOpened;
        result.Damage = p.DamageBy.Values.Sum();
        result.DamageTaken = p.DamageTaken;
        result.LifestealHealed = p.LifestealHealed;
        result.HpMax = sim.MaxHp;
        result.Xp = p.Xp;
        result.Powers = string.Join(';', p.Powers.Select(s => $"{s.Def.Id}:{s.Level}"));
        result.Protocols = string.Join(';', p.Protocols.OrderBy(kv => kv.Key.Id, StringComparer.Ordinal).Select(kv => $"{kv.Key.Id}:{kv.Value}"));
        result.Modules = string.Join(';', p.Modules.GroupBy(m => m.Id).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}:{g.Count()}"));
        var stats = new List<string>();
        foreach (string name in Stats.All) stats.Add($"{name}={p.Stats[name].ToString("0.###", CultureInfo.InvariantCulture)}");
        result.Stats = string.Join(';', stats);
        result.DamageBy = string.Join(';', p.DamageBy.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value.ToString("0.#", CultureInfo.InvariantCulture)}"));
        result.Miniboss = sim.MinibossesBeaten > 0;
        if (account is not null)
        {
            account.Finish(sim, content);
            (result.AccountXp, result.Panels) = (account.XpGained, account.TotalPanels - 1); // the cover was there from the start
        }
        return result;
    }

    private static string Escape(string value) => value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    public static string CsvRow(RunResult r) => string.Join(',', new[]
    {
        r.Scenario, r.Hero, r.Seed.ToString(CultureInfo.InvariantCulture), r.Map.ToString(CultureInfo.InvariantCulture),
        r.Difficulty.ToString(CultureInfo.InvariantCulture), r.Outcome, r.Won ? "1" : "0", r.Victorious ? "1" : "0",
        r.Surviving ? "1" : "0", r.BossDefeated ? "1" : "0", F(r.Time), F(r.MapClock), F(r.BossCalledAt), F(r.BossAt), F(r.BossWait),
        F(r.Evo1At), r.Evo1Level.ToString(CultureInfo.InvariantCulture), F(r.Evo2At), r.Evo2Level.ToString(CultureInfo.InvariantCulture),
        r.Level.ToString(CultureInfo.InvariantCulture), r.Level240.ToString(CultureInfo.InvariantCulture),
        r.Level300.ToString(CultureInfo.InvariantCulture), r.Level360.ToString(CultureInfo.InvariantCulture),
        r.Kills.ToString(CultureInfo.InvariantCulture), r.Bits.ToString(CultureInfo.InvariantCulture), r.ZipsOpened.ToString(CultureInfo.InvariantCulture),
        F(r.Damage), F(r.DamageTaken), F(r.LifestealHealed), F(r.HpMax), F(r.Xp),
        Escape(r.Powers), Escape(r.Protocols), Escape(r.Modules), Escape(r.Stats), Escape(r.DamageBy), Escape(r.PowersAtBoss),
        r.AccountXp.ToString(CultureInfo.InvariantCulture), r.Panels.ToString(CultureInfo.InvariantCulture), r.Miniboss ? "1" : "0",
    });

    private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static void WriteCsv(string path, IEnumerable<RunResult> results)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var text = new StringBuilder();
        text.AppendLine(CsvHeader);
        foreach (RunResult r in results) text.AppendLine(CsvRow(r));
        File.WriteAllText(path, text.ToString());
    }

    public static void WriteOffers(string path, IEnumerable<RunResult> results)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var offered = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var picked = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (RunResult r in results)
        {
            foreach ((string key, int count) in r.Offered) offered[key] = offered.GetValueOrDefault(key) + count;
            foreach ((string key, int count) in r.Picked) picked[key] = picked.GetValueOrDefault(key) + count;
        }
        var text = new StringBuilder("card,offered,picked\n");
        foreach ((string key, int count) in offered)
            text.AppendLine($"{Escape(key)},{count.ToString(CultureInfo.InvariantCulture)},{picked.GetValueOrDefault(key).ToString(CultureInfo.InvariantCulture)}");
        File.WriteAllText(path, text.ToString());
    }
}
