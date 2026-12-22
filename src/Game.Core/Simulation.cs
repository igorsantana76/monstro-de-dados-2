using System.Numerics;
using Arch.Buffer;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>One run: the world, the player and the pause-for-decision rule.</summary>
public sealed partial class Simulation : IDisposable
{
    public const float StepSeconds = 1f / 60f;

    public World World { get; private set; } = World.Create();
    public CommandBuffer Commands { get; } = new();
    public Content Content { get; private set; }
    public Balance Balance => Content.Balance;
    public Combat Combat => Content.Combat;
    public Drops Drops => Content.Drops;
    public WorldConfig World_ => Content.World;
    public Cards CardRules => Content.Cards;
    public MonsterDef Monster { get; private set; }
    public ulong Seed { get; }
    public Rng Rng { get; private set; } = null!;
    public Map Map { get; private set; } = null!;
    public PlayerState Player { get; } = new();
    public Stats Stats { get; private set; } = new();
    public Stats Bonus { get; } = new();   // from towers
    public SpatialGrid Grid { get; } = new();
    public FlowField ToPlayer { get; } = new();
    public Autopilot Autopilot { get; } = new();

    public List<Hit> Hits { get; } = new(512);
    public List<Effect> Effects { get; } = new(256);
    public List<Zone> Zones { get; } = new(64);
    public List<Zone> Strikes { get; } = new(32);
    /// <summary>Message keys for the screen; the renderer empties the list.</summary>
    public List<string> Messages { get; } = [];

    public Decision? Decision { get; set; }
    public int PendingLevels;
    public Outcome Outcome { get; set; }
    public float Time { get; private set; }
    public float TotalTime { get; private set; }
    public int MapIndex { get; private set; }
    public int DifficultyIndex { get; }
    public MapDef Area => Content.Maps[MapIndex];
    public DifficultyDef Difficulty => Content.Difficulties[DifficultyIndex];
    public float RunLength => Balance.RunSeconds;
    /// <summary>When the final swarm begins: at zero on the clock, or when the player stays after the boss.</summary>
    public float FormatStart { get; set; }
    public bool Formatting => Time >= FormatStart;
    public bool BossDefeated;
    private bool _bossAsked, _toldMissing;
    public bool ObjectiveRequired => Difficulty.Objective != 0;
    public int ObjectiveDone, ObjectiveTotal;
    public bool ObjectiveMet => !ObjectiveRequired || ObjectiveDone >= ObjectiveTotal;
    public int Pirated;
    public Vector2 ArenaCenter;
    public int ArenaLeft;
    public bool ArenaReward;
    public RunRules Rules { get; }
    public HashSet<string> Banned { get; } = [];
    public int Rerolls;
    public bool BossCalled { get; set; }
    public List<Entity> Bosses { get; } = new(2);
    public int BossesLeft;
    public float FreezeAll;
    public bool Revived;
    public bool Idle;
    public long StepCount { get; private set; }
    /// <summary>Damage dealt, by power or ult id, for the result screen.</summary>
    public Dictionary<string, float> DamageBy { get; } = [];
    public UltDef Ult => Content.Ults.First(u => u.Id == Monster.Id);

    public Simulation(Content content, MonsterDef monster, ulong seed, RunRules? rules = null, int map = 0, int difficulty = 0)
    {
        Content = content;
        Monster = monster;
        Seed = seed;
        Rules = rules ?? new RunRules();
        MapIndex = Math.Clamp(map, 0, content.Maps.Length - 1);
        DifficultyIndex = Math.Clamp(difficulty, 0, content.Difficulties.Length - 1);
        Player.Powers.Add(new PowerSlot { Def = content.Powers.First(p => p.Id == monster.Power) });
        foreach ((string stat, float value) in Rules.Bonus) Bonus.Add(stat, value);
        Build();
        RecomputeStats();
        Player.Hp = MaxHp;
    }

    private void Build()
    {
        Rng = new Rng(Seed);
        Map = new Map(Seed, World_, Area, ObjectiveRequired);
        FormatStart = RunLength;
        ObjectiveTotal = ObjectiveRequired ? Map.Structures.Count(s => s.Kind is StructureKind.Node or StructureKind.Backup or StructureKind.Guardian) : 0;
        Player.Position = Player.Previous = Map.Start;
        ToPlayer.Build(Map, Player.Position);
    }

    public float MaxHp => Monster.MaxHp + Stats["maxHp"];

    /// <summary>Rebuilds the attribute list from everything that feeds it.</summary>
    public void RecomputeStats()
    {
        float before = Stats["maxHp"];
        var s = new Stats();
        foreach (string name in Stats.All)
            s.Add(name, Bonus[name]);
        foreach ((string stat, float value) in Monster.BaseStats) s.Add(stat, value);
        s.Add(Monster.PassiveStat, Monster.PassivePerLevel * (Player.Level - 1));
        foreach ((ProtocolDef p, int level) in Player.Protocols)
            if (p.Stat != "random") s.Add(p.Stat, p.Value * level); // random rolls are added to Bonus when picked
        foreach (ModuleDef m in Player.Modules)
        {
            s.Add(m.Stat, m.Value);
            if (m.Stat2 is { } second) s.Add(second, m.Value2);
        }
        for (int stage = 0; stage < Player.Stage; stage++)
        {
            Branch b = Monster.Branches[stage == 0 ? Player.First : Player.Second];
            s.Add(b.Stat, b.Value);
            s.Add(b.Stat2, b.Value2);
        }
        // Voltik's extra speed turns into damage.
        if (Monster.SpeedToDamage > 0) s.Add("damage", s["moveSpeed"] * Monster.SpeedToDamage);
        Stats = s;
        if (s["maxHp"] > before) Player.Hp = MathF.Min(MaxHp, Player.Hp + s["maxHp"] - before);
        Player.Hp = MathF.Min(Player.Hp, MaxHp);
    }

    // System order is declared here and nowhere else.
    public void Step(in InputSnapshot input)
    {
        if (Decision is not null || Outcome != Outcome.Running) return;
        bool wasFormatting = Formatting;
        Time += StepSeconds;
        TotalTime += StepSeconds;
        StepCount++;
        if (Formatting && !wasFormatting) Messages.Add("format");
        FreezeAll = MathF.Max(0, FreezeAll - StepSeconds);

        InputSnapshot act = Idle ? Autopilot.Steer(this) : input;
        PlayerSystem.Run(this, act);
        if ((StepCount % 10) == 0 && ToPlayer.Target != Map.TileOf(Player.Position)) ToPlayer.Build(Map, Player.Position);
        GridSystem.Run(this);
        if (act.Ult) UltSystem.Cast(this);
        EnemySystem.Run(this);
        WeaponSystem.Run(this);
        ProjectileSystem.Run(this);
        UltSystem.Run(this);
        DamageSystem.Run(this);
        DeathSystem.Run(this);
        Commands.Playback(World);
        PickupSystem.Run(this);
        Commands.Playback(World);
        StructureSystem.Run(this);
        LevelSystem.Run(this);
        SpawnSystem.Run(this);
        Commands.Playback(World);
        EffectSystem.Run(this);
        if (Player.Hp <= 0) Die();
        else if (BossDefeated && !_bossAsked && Decision is null)
        {
            if (ObjectiveMet)
            {
                _bossAsked = true;
                Decision = Offers.BossDown(this);
            }
            else if (!_toldMissing)
            {
                _toldMissing = true;
                Messages.Add("objectiveMissing");
            }
        }
    }

    /// <summary>A win needs every boss down and, above Normal, the objective too.</summary>
    public bool Victorious => BossDefeated && ObjectiveMet;

    private void Die()
    {
        if (!Revived && Stats["revive"] > 0 && Difficulty.CanRevive != 0)
        {
            Revived = true;
            Player.Hp = MaxHp / 2;
            Player.Invulnerable = 2;
            Messages.Add("revived");
        }
        else Outcome = Victorious ? Outcome.Won : Outcome.Lost;
    }

    public void Choose(int index)
    {
        if (Decision is not { } decision || index < 0 || index >= decision.Cards.Length) return;
        Decision = null;
        Offers.Apply(this, decision, decision.Cards[index]);
        Autopilot.Forget();
    }

    public int RerollCost => CardRules.RerollBaseCost + Rerolls * CardRules.RerollStepCost;

    /// <summary>Level-up cards only, when unlocked in the shop.</summary>
    public void Reroll()
    {
        if (Decision is not { LevelUp: true } || !Rules.CanReroll || Player.Bits < RerollCost) return;
        Player.Bits -= RerollCost;
        Rerolls++;
        Decision = Offers.LevelUp(this);
    }

    public void Skip()
    {
        if (Decision is not { LevelUp: true } || !Rules.CanSkip) return;
        Player.Bits += CardRules.SkipBits;
        Decision = null;
    }

    public void Ban(int index)
    {
        if (Decision is not { LevelUp: true } decision || !Rules.CanBan || index < 0 || index >= decision.Cards.Length) return;
        string id = decision.Cards[index].Id;
        if (id == "") return;
        Banned.Add(id);
        Decision = Offers.LevelUp(this);
    }

    public void Effect(EffectKind kind, Vector2 from, Vector2 to, float size, float duration, int value = 0)
    {
        if (Effects.Count < 250)
            Effects.Add(new Effect { Kind = kind, From = from, To = to, Size = size, Life = duration, Duration = duration, Value = value });
    }

    /// <summary>
    /// Swaps in freshly edited files in the middle of a run. Living enemies take their new numbers; the map
    /// keeps its layout until the next sector.
    /// </summary>
    public void Reload(Content content)
    {
        Content old = Content;
        Content = content;
        Monster = content.Monsters.FirstOrDefault(m => m.Id == Monster.Id) ?? Monster;
        foreach (PowerSlot slot in Player.Powers) slot.Def = content.Powers.FirstOrDefault(d => d.Id == slot.Def.Id) ?? slot.Def;
        var protocols = Player.Protocols.ToArray();
        Player.Protocols.Clear();
        foreach ((ProtocolDef def, int level) in protocols)
            Player.Protocols[content.Protocols.FirstOrDefault(d => d.Id == def.Id) ?? def] = level;
        for (int i = 0; i < Player.Modules.Count; i++)
            Player.Modules[i] = content.Modules.FirstOrDefault(d => d.Id == Player.Modules[i].Id) ?? Player.Modules[i];

        foreach (ref Chunk chunk in World.Query(in Systems.GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                int type = content.EnemyIndex(old.Enemies[e.Type].Id);
                e.Type = Math.Max(0, type);
                Enemy fresh = Spawning.Make(this, e.Type, e.Elite, e.Miniboss);
                (e.Speed, e.Radius, e.Damage) = (fresh.Speed, fresh.Radius, fresh.Damage);
            }
        }
        // Open cards were written from the old numbers: deal level-up cards again, close the rest.
        if (Decision is { LevelUp: true }) PendingLevels++;
        if (Decision is not null) Decision = null;
        _bossAsked = false;
        MapIndex = Math.Min(MapIndex, content.Maps.Length - 1);
        RecomputeStats();
    }

    public void Dispose()
    {
        Commands.Dispose();
        World.Destroy(World);
    }
}
