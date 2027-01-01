using System.Diagnostics;
using System.Numerics;
using Arch.Buffer;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>Who enters a run: a monster, what the shop allows and, in co-op, a name.</summary>
public sealed record Entrant(MonsterDef Monster, RunRules Rules, string Name = "", string Build = Builds.Manual, string Weapons = "", string Improvements = "", string Focus = "", string Outfit = "");

/// <summary>
/// One run: the world, its players and the pause-for-decision rule. Systems work on the player in use
/// (<see cref="Player"/>, <see cref="Stats"/>...); alone, that is always the same one.
/// </summary>
public sealed partial class Simulation : IDisposable
{
    public const float StepSeconds = 1f / 60f;
    /// <summary>Bump whenever a rule changes the run, so builds of the same game version only play together when the rules match.</summary>
    public const int RulesVersion = 6;

    /// <summary>Names of the slots of <see cref="StepProfileSeconds"/>, in the order of the systems in <see cref="StepAll"/>.</summary>
    public static readonly string[] StepProfileNames =
    [
        "relogio/evento", "jogador", "grade", "ult-cast", "inimigos", "armas", "zonas", "projeteis", "areas", "ult-run",
        "dano", "morte", "comandos", "pickup", "comandos2", "estruturas", "nivel", "eventos", "entrada", "final",
        "spawn", "sobrevivencia", "comandos3", "efeitos+revive", "fim",
    ];
    /// <summary>Seconds spent in each part of the rules, only while <see cref="ProfileSteps"/> is on.</summary>
    public readonly double[] StepProfileSeconds = new double[StepProfileNames.Length];
    /// <summary>Turns on the per-system stopwatch. Off in normal play so that no frame pays for it.</summary>
    public bool ProfileSteps { get; set; }
    private long _profileMark;

    public void ResetStepProfile() => Array.Clear(StepProfileSeconds);
    private void Lap(int slot)
    {
        if (!ProfileSteps) return;
        long now = Stopwatch.GetTimestamp();
        StepProfileSeconds[slot] += (now - _profileMark) / (double)Stopwatch.Frequency;
        _profileMark = now;
    }

    public World World { get; private set; } = World.Create();
    public CommandBuffer Commands { get; } = new();
    public Content Content { get; private set; }
    public Balance Balance => Content.Balance;
    public Combat Combat => Content.Combat;
    public Drops Drops => Content.Drops;
    public WorldConfig World_ => Content.World;
    public Cards CardRules => Content.Cards;
    public MonsterDef Monster => Player.Monster;
    public ulong Seed { get; }
    public Rng Rng { get; private set; } = null!;
    /// <summary>Lab only: each part of a run draws from a stream of its own, so two builds meet the same hordes.</summary>
    public bool SeparateStreams { get; init; }
    private Rng? _spawn, _cards, _loot, _combat;
    public Rng SpawnRng => SeparateStreams ? _spawn ??= new Rng(Seed ^ 0x535041574EUL) : Rng;
    public Rng CardRng => SeparateStreams ? _cards ??= new Rng(Seed ^ 0x4341524453UL) : Rng;
    public Rng LootRng => SeparateStreams ? _loot ??= new Rng(Seed ^ 0x4C4F4F5453UL) : Rng;
    public Rng CombatRng => SeparateStreams ? _combat ??= new Rng(Seed ^ 0x434F4D4241UL) : Rng;
    public Map Map { get; private set; } = null!;
    public PlayerState[] Players { get; }
    /// <summary>Which screen each player is on; players on the same screen share the team camera and its limit.</summary>
    public int[] Screens { get; }
    /// <summary>Per screen: the two local players there use split third-person views and are exempt from team limits.</summary>
    public bool[] SplitScreens { get; }
    /// <summary>Per screen: split was just turned off while the pair was far apart; team limits wait until they meet again.</summary>
    public bool[] GatherScreens { get; }
    /// <summary>The player in use. Between steps it is the one on this device.</summary>
    public PlayerState Player { get; private set; }
    /// <summary>Which player this device shows. It never changes what happens in the run.</summary>
    public int Local { get; private set; }
    public bool Coop => Players.Length > 1;
    /// <summary>Only for drawing one split-screen view as if this seat were the local one; never read by the rules.</summary>
    public void ViewSeat(int seat) => Local = Math.Clamp(seat, 0, Players.Length - 1);

    /// <summary>Whether this screen has split third-person views (only a pair of seats can).</summary>
    public bool IsSplit(int screen) => screen >= 0 && screen < SplitScreens.Length && SplitScreens[screen];
    public bool SplitScreenAt(int player) => player >= 0 && player < Screens.Length && IsSplit(Screens[player]);
    public bool GatherAt(int screen) => screen >= 0 && screen < GatherScreens.Length && GatherScreens[screen];

    /// <summary>Only a screen with exactly two seats can switch between split third-person and shared top-down.</summary>
    public bool CanSetSplit(int player) => player >= 0 && player < Players.Length && ScreenSize(player) == 2;

    /// <summary>Ordered from a command, so every device applies it on the same frame.</summary>
    public bool SetSplit(int player, bool on)
    {
        if (!CanSetSplit(player)) return false;
        int screen = Screens[player];
        if (SplitScreens[screen] == on) return false;
        SplitScreens[screen] = on;
        if (on) GatherScreens[screen] = false;
        else GatherScreens[screen] = SplitPairApart(screen);
        return true;
    }

    /// <summary>Whether the pair of a screen is farther apart than the shared-camera limit allows. Who is choosing or downed counts too: nobody is pulled across the map.</summary>
    public bool SplitPairApart(int screen)
    {
        float limit = Content.Coop.TeamMaxDistance;
        if (limit <= 0) return false;
        Vector2 center = Vector2.Zero;
        int active = 0;
        bool first = true;
        Vector2 firstAt = default;
        foreach (PlayerState p in Players)
            if (Screens[p.Index] == screen) { center += p.Position; active++; if (first) { firstAt = p.Position; first = false; } }
        if (active < 2) return false;
        center /= active;
        foreach (PlayerState p in Players)
            if (Screens[p.Index] == screen && DetMath.Distance(p.Position, center) > limit) return true;
        return false;
    }
    public Stats Stats => Player.Stats;
    public Stats Bonus => Player.Bonus;
    /// <summary>Slots of the player in use, with those bought in the shop.</summary>
    public int PowerSlots => Balance.PowerSlots + Rules.ExtraPowerSlots;
    /// <summary>How much more quantity the player in use can still get from cards, modules and towers.</summary>
    public int QuantityRoom => Combat.QuantityMax - Player.Quantity;
    public int ProtocolSlots => Balance.ProtocolSlots + Rules.ExtraProtocolSlots;
    public SpatialGrid Grid { get; } = new();
    internal Workers Workers { get; }
    internal EnemySystem.Swarm Swarm { get; }
    public Autopilot Autopilot => Player.Autopilot;

    public List<Hit> Hits { get; } = new(512);
    public List<Effect> Effects { get; } = new(256);
    public List<Zone> Zones { get; } = new(64);
    public List<Zone> Strikes { get; } = new(32);
    public List<Area> Areas { get; } = new(16);
    /// <summary>Message keys for the screen; the renderer empties the list.</summary>
    public List<string> Messages { get; } = [];

    public Decision? Decision { get => Player.Decision; set => Player.Decision = value; }
    public Outcome Outcome { get; set; }
    /// <summary>The enemy that landed the final blow of a lost run; kept alive for the defeat scene.</summary>
    public Entity Killer { get; private set; }
    private Entity _pendingKiller;
    public bool HasKiller => Killer != Entity.Null && World.IsAlive(Killer);
    public Vector2? KillerAt => HasKiller ? World.Get<Position>(Killer).Value : null;

    internal void NoteLethalHit(Entity source)
    {
        if (_pendingKiller != Entity.Null && _pendingKiller != source && World.IsAlive(_pendingKiller)) World.Get<Enemy>(_pendingKiller).Killer = false;
        _pendingKiller = source;
        if (source != Entity.Null && World.IsAlive(source))
        {
            ref Enemy e = ref World.Get<Enemy>(source);
            e.Killer = true;
            if (e.Hp < 1) e.Hp = 1;
        }
    }

    private void ClearKillerProtection()
    {
        if (_pendingKiller != Entity.Null && World.IsAlive(_pendingKiller)) World.Get<Enemy>(_pendingKiller).Killer = false;
        _pendingKiller = Entity.Null;
    }

    private void CommitKiller()
    {
        Killer = _pendingKiller != Entity.Null && World.IsAlive(_pendingKiller) ? _pendingKiller : Entity.Null;
        _pendingKiller = Entity.Null;
    }
    public float Time { get; private set; }
    public float TotalTime { get; private set; }
    public int MapIndex { get; private set; }
    public int DifficultyIndex { get; }
    public MapDef Area => Content.Maps[MapIndex];
    /// <summary>Who is on this map: those who live here, in the order of the file, and maybe a visitor.</summary>
    public NpcDef[] Residents
    {
        get
        {
            if (_residentsOf != Content) (_residents, _residentsOf) = ([.. _here.Select(id => Content.Npcs.First(n => n.Id == id))], Content);
            return _residents;
        }
    }

    /// <summary>Who already made a deal in this run: nobody makes two.</summary>
    public HashSet<string> Dealt { get; } = [];

    private string[] _here = [];
    private NpcDef[] _residents = [];
    private Content? _residentsOf;

    /// <summary>The people of the map: its own and, with luck, some from the other maps on a visit.</summary>
    private void Settle(ulong seed, float luck)
    {
        var rng = new Rng(seed ^ 0xA0761D6478BD642FUL);
        List<string> own = [.. Content.Npcs.Where(n => n.Map == Area.Id).Select(n => n.Id)];
        List<string> others = [.. Content.Npcs.Where(n => n.Map != Area.Id && !Dealt.Contains(n.Id)).Select(n => n.Id)];
        int count = Map.Draw(rng, World_.NpcCount, World_, luck);
        while (own.Count > count) own.RemoveAt(rng.Range(0, own.Count));
        while (own.Count < count && others.Count > 0)
        {
            int pick = rng.Range(0, others.Count);
            own.Add(others[pick]);
            others.RemoveAt(pick);
        }
        (_here, _residentsOf) = ([.. own], null);
    }
    public DifficultyDef Difficulty => Content.Difficulties[DifficultyIndex];
    public float RunLength => Balance.RunSeconds;
    /// <summary>When the final swarm begins: at zero on the clock.</summary>
    public float FormatStart { get; set; }
    public bool Formatting => Time >= FormatStart;
    public bool BossDefeated;
    private bool _toldMissing;
    public bool ObjectiveRequired => Difficulty.Objective != 0;
    public int ObjectiveDone, ObjectiveTotal;
    public bool ObjectiveMet => !ObjectiveRequired || ObjectiveDone >= ObjectiveTotal;
    /// <summary>Chests of bosses still on the ground, and how much longer the end of the run waits for them.</summary>
    public int BossChests;
    public float ChestWait;
    public int Pirated;
    /// <summary>Arenas won on this map: each brings more minibosses.</summary>
    public int Quarantined;
    public Vector2 ArenaCenter;
    public int ArenaLeft;
    public bool ArenaReward;
    public RunRules Rules => Player.Rules;
    public HashSet<string> Banned => Player.Banned;
    public int Rerolls => Player.Rerolls;
    public bool BossCalled { get; set; }
    /// <summary>The bosses on their way, and what was left of it once they are here; null before the call.</summary>
    public Entrance? Entrance { get; set; }
    /// <summary>How long the clock of the run stood still for the bosses to come in.</summary>
    public float WaitedForBoss { get; set; }
    /// <summary>The events of this map: the one under way and what is left of it.</summary>
    public WaveState Waves { get; set; } = new();
    public List<Entity> Bosses { get; } = new(2);
    public int BossesLeft;
    public float FreezeAll;
    /// <summary>The map event under way, and how long ago it began.</summary>
    public EventDef? Event { get; set; }
    public float EventAge { get; set; }
    public bool Idle { get => Player.Idle; set => Player.Idle = value; }
    public long StepCount { get; private set; }
    /// <summary>Only for the first bonus of an account: nothing in the run looks at it.</summary>
    public int MinibossesBeaten { get; set; }
    /// <summary>Damage dealt, by power or ult id, for the result screen.</summary>
    public Dictionary<string, float> DamageBy => Player.DamageBy;
    public UltDef Ult => Content.Ults.First(u => u.Id == Monster.Id);

    /// <summary>Minimum enemies per step for the parallel push; 0 computes it on the workers from the first enemy.</summary>
    public int MinSeparationEnemies { get; }

    public Simulation(Content content, MonsterDef monster, ulong seed, RunRules? rules = null, int map = 0, int difficulty = 0, Workers? workers = null, int? minSeparationEnemies = null, string build = Builds.Manual, string weapons = "", string improvements = "", string focus = "")
        : this(content, [new Entrant(monster, rules ?? new RunRules(), "", build, weapons, improvements, focus)], seed, map, difficulty, 0, workers, minSeparationEnemies) { }

    public Simulation(Content content, IReadOnlyList<Entrant> entrants, ulong seed, int map = 0, int difficulty = 0, int local = 0, Workers? workers = null, int? minSeparationEnemies = null, IReadOnlyList<int>? screens = null, IReadOnlyList<bool>? split = null)
    {
        Content = content;
        Workers = workers ?? Game.Core.Workers.None;
        MinSeparationEnemies = Math.Max(0, minSeparationEnemies ?? content.Graphics.ThreadsMinEnemies);
        Seed = seed;
        MapIndex = Math.Clamp(map, 0, content.Maps.Length - 1);
        DifficultyIndex = Math.Clamp(difficulty, 0, content.Difficulties.Length - 1);
        Players = [.. entrants.Select((e, i) => new PlayerState { Index = i, Name = e.Name, Monster = e.Monster, Rules = e.Rules, Build = Builds.For(content, e), Weapons = Builds.Weapons(content, e.Weapons, e.Monster.Id), Improvements = Builds.Improvements(content, e.Improvements), Outfit = Outfit.Read(content, e.Monster.Id, e.Outfit) })];
        foreach (PlayerState player in Players) foreach (string locked in player.Rules.LockedIds) player.Banned.Add(locked);
        Screens = new int[Players.Length];
        for (int i = 0; i < Screens.Length; i++) Screens[i] = screens is not null && i < screens.Count ? screens[i] : i;
        int most = 0;
        foreach (int screen in Screens) if (screen > most) most = screen;
        SplitScreens = new bool[most + 1];
        GatherScreens = new bool[most + 1];
        if (split is not null)
            for (int i = 0; i < Players.Length && i < split.Count; i++)
                if (split[i] && ScreenSize(i) == 2) SplitScreens[Screens[i]] = true;
        Player = Players[0];
        Swarm = new EnemySystem.Swarm(this);
        Local = local;
        Rng = new Rng(Seed);
        foreach (PlayerState p in Players)
        {
            Player = p;
            p.Powers.Add(new PowerSlot { Def = content.Powers.First(x => x.Id == p.Monster.Power) });
            foreach ((string stat, float value) in p.Rules.Bonus) p.Bonus.Add(stat, value);
            RecomputeStats();
            p.Hp = MaxHp;
            p.CoinTime = p.Monster.CoinSeconds;
        }
        Use(Local);
        // Last: the luck of the heroes counts for what the map has.
        BuildMap();
    }

    private void BuildMap()
    {
        ulong seed = Seed + (ulong)Beaten.Count * 0x9E3779B9UL;
        float luck = TeamStat("luck") / Players.Length;
        Settle(seed, luck);
        Map = new Map(seed, World_, Area, ObjectiveRequired, _here.Length, luck, gentle: MapIndex == 0 && DifficultyIndex == 0, PerPlayer(Content.Coop.TowersPerPlayer));
        StartClock();
        ObjectiveTotal = ObjectiveRequired ? Map.Structures.Count(s => s.Kind is StructureKind.Node or StructureKind.Backup or StructureKind.Guardian) : 0;
        foreach (PlayerState p in Players)
        {
            float a = p.Index * MathF.Tau / Players.Length;
            p.Position = p.Previous = Coop ? Map.Start + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * 20 : Map.Start;
            p.Field.Build(Map, p.Position);
        }
    }

    // ---- The player in use ---------------------------------------------------------------------------------------

    public void Use(int index) => Player = Players[index];

    /// <summary>The closest player still standing.</summary>
    public void UseNearest(Vector2 at)
    {
        if (!Coop) return;
        float best = float.MaxValue;
        foreach (PlayerState p in Players)
        {
            float d = p.Downed || p.Choosing ? float.MaxValue : Vector2.DistanceSquared(at, p.Position);
            if (d < best) (Player, best) = (p, d);
        }
    }

    /// <summary>Any player still standing and not choosing, drawn at random.</summary>
    public void UseAny()
    {
        if (!Coop) return;
        int standing = Players.Count(p => !p.Downed && !p.Choosing);
        if (standing == 0) return;
        int pick = Rng.Range(0, standing);
        foreach (PlayerState p in Players)
            if (!p.Downed && !p.Choosing && pick-- == 0) { Player = p; return; }
    }

    /// <summary>Runs something once per player.</summary>
    public void Everyone(Action<Simulation> action)
    {
        PlayerState before = Player;
        foreach (PlayerState p in Players) { Player = p; action(this); }
        Player = before;
    }

    public float TeamStat(string name)
    {
        float sum = 0;
        foreach (PlayerState p in Players) sum += p.Stats[name];
        return sum;
    }

    /// <summary>How many people share this player's screen (local co-op).</summary>
    public int ScreenSize(int player)
    {
        int screen = Screens[player], count = 0;
        foreach (int s in Screens) if (s == screen) count++;
        return count;
    }

    /// <summary>Whether a spawn here would fall inside the visible area of a shared screen group.</summary>
    public bool TeamSpawnBlocked(Vector2 at)
    {
        if (Players.Length < 2) return false;
        float clear = Content.Coop.TeamSpawnClear;
        if (clear <= 0) return false;
        var seen = new HashSet<int>();
        foreach (PlayerState p in Players)
        {
            if (p.Downed || !seen.Add(Screens[p.Index]) || ScreenSize(p.Index) < 2) continue;
            if (IsSplit(Screens[p.Index]) || GatherAt(Screens[p.Index])) continue;
            Vector2 sum = Vector2.Zero;
            int active = 0;
            foreach (PlayerState q in Players)
                if (q.Index != p.Index && Screens[q.Index] == Screens[p.Index] || q.Index == p.Index)
                {
                    if (q.Downed) continue;
                    sum += q.Position;
                    active++;
                }
            if (active == 0) continue;
            Vector2 center = sum / active;
            if (Vector2.DistanceSquared(at, center) < clear * clear) return true;
        }
        return false;
    }

    /// <summary>1 when alone, plus this share for each further player.</summary>
    public float PerPlayer(float share) => 1 + share * (Players.Length - 1);

    public int XpNeeded(int level) => (int)(Systems.LevelSystem.XpFor(Balance, level) * PerPlayer(Content.Coop.XpPerPlayer));

    /// <summary>The run stands still: somebody has cards to answer, or a beaten map is being celebrated.</summary>
    public bool AnyDecision
    {
        get
        {
            if (Cheering) return true;
            foreach (PlayerState p in Players) if (p.Decision is not null) return true;
            return false;
        }
    }

    /// <summary>Somebody in the group is choosing a card.</summary>
    public bool SomeoneChoosing
    {
        get
        {
            foreach (PlayerState p in Players) if (p.Decision is not null) return true;
            return false;
        }
    }

    /// <summary>Every player still on their feet is choosing at the same time: the world may stand still.</summary>
    public bool EveryoneChoosing
    {
        get
        {
            if (!Coop) return Player.Choosing;
            bool any = false;
            foreach (PlayerState p in Players)
            {
                if (p.Downed) continue;
                any = true;
                if (p.Decision is null) return false;
            }
            return any;
        }
    }

    /// <summary>The world does not advance for the choices of this step.</summary>
    public bool PausedForChoice => Coop ? EveryoneChoosing : Player.Choosing;

    /// <summary>The world stands still for cards or for the scene of a beaten map.</summary>
    public bool WorldPaused => Held >= 0 || Cheering || PausedForChoice;

    /// <summary>Co-op: who stopped the run for everybody with the pause, or -1. Not even the time to choose a card passes.</summary>
    public int Held { get; private set; } = -1;

    public void Hold(int player, bool on) => Held = !on || Outcome != Outcome.Running ? -1 : Held >= 0 ? Held : player;

    /// <summary>A decision shared by the group is open.</summary>
    public bool GroupDecisionOpen => _groupDecision is not null;

    private Decision? _groupDecision;

    /// <summary>A present, standing player votes; absent (Away) and autopilot (Idle) players neither vote nor block.</summary>
    private static bool IsVoter(PlayerState p) => !p.Downed && !p.Away && !p.Idle;

    /// <summary>A message meant only for the player in use.</summary>
    public void Tell(string key) { if (Player.Index == Local) Messages.Add(key); }

    public void AddHit(Entity target, float damage, bool freeze, bool slow, string source = "", int owner = -1) =>
        Hits.Add(new Hit(target, damage, freeze, slow, source, owner < 0 ? Player.Index : owner));

    public void AddZone(Zone zone)
    {
        zone.Owner = Player.Index;
        Zones.Add(zone);
    }

    public float MaxHp => Monster.MaxHp + Stats["maxHp"];

    /// <summary>One item and all its copies: linear, hyperbolic chance or a single unique copy; conditional items are read in DamageSystem.</summary>
    private void ApplyItem(Stats s, ModuleDef m, int copies)
    {
        if (m.Kind == "conditional") return;
        if (m.Effect == "damagePerLevel")
        {
            float levelTimes = m.Stack == "unique" ? 1 : copies;
            s.Add(m.Stat, m.Value * MathF.Max(0, Player.TotalLevel - 1) * levelTimes);
            return;
        }
        string stat = m.Effect != "" && Stats.Exists(m.Effect) ? m.Effect : m.Stat;
        if (m.Kind == "proc" && !ItemRules.TriggerMatches(stat, m.Trigger)) return;
        if (m.Stack == "hyperbolic")
        {
            float p = Math.Clamp(m.Value, 0f, 1f);
            s.Add(stat, 1f - DetMath.Pow(1f - p, copies));
            if (m.Stat2 is { } second) s.Add(second, m.Value2 * copies);
            return;
        }
        float times = m.Stack == "unique" ? 1 : copies;
        s.Add(stat, m.Value * times);
        if (m.Stat2 is { } other) s.Add(other, m.Value2 * times);
    }

    /// <summary>Bonus damage from carried conditional items that match a condition.</summary>
    public float ConditionalBonus(string condition) => Player.ConditionalBonuses.GetValueOrDefault(condition);

    /// <summary>Rebuilds the attribute list from everything that feeds it.</summary>
    public void RecomputeStats()
    {
        float before = Stats["maxHp"];
        var s = new Stats();
        foreach (string name in Stats.All)
            s.Add(name, Bonus[name]);
        foreach ((string stat, float value) in Monster.BaseStats) s.Add(stat, value);
        // Every hero gains +hpPerLevel max HP for each level above 1.
        s.Add("maxHp", Balance.HpPerLevel * (Player.TotalLevel - 1));
        PassiveDef passive = Monster.Passive;
        float first = passive.PerLevel * (Player.TotalLevel - 1);
        if (passive.Cap > 0) first = MathF.Min(first, passive.Cap);
        s.Add(passive.Stat, first);
        if (passive.Stat2 != "")
        {
            float second = passive.PerLevel2 * (Player.TotalLevel - 1);
            if (passive.Cap2 > 0) second = MathF.Min(second, passive.Cap2);
            s.Add(passive.Stat2, second);
        }
        foreach ((ProtocolDef p, int level) in Player.Protocols)
            if (p.Stat != "random") s.Add(p.Stat, p.Value * level); // random rolls are added to Bonus when picked
        Player.ModuleCounts.Clear();
        foreach (ModuleDef module in Player.Modules)
            Player.ModuleCounts[module.Id] = Player.ModuleCounts.TryGetValue(module.Id, out int copies) ? copies + 1 : 1;
        Player.ConditionalBonuses.Clear();
        foreach ((string id, int copies) in Player.ModuleCounts)
        {
            ModuleDef module = Content.Modules.First(m => m.Id == id);
            if (module.Kind == "conditional" && module.Effect == "damage")
                Player.ConditionalBonuses[module.Condition] = Player.ConditionalBonuses.GetValueOrDefault(module.Condition) + module.Value * copies;
            ApplyItem(s, module, copies);
        }
        Player.Quantity = Math.Clamp((int)DetMath.Round(s["count"]), 0, Combat.QuantityMax);
        s.Add("count", Player.Quantity - s["count"]);
        for (int stage = 0; stage < Player.Stage; stage++)
        {
            Branch b = Monster.Branches[stage == 0 ? Player.First : Player.Second];
            s.Add(b.Stat, b.Value);
            s.Add(b.Stat2, b.Value2);
        }
        s.Add("damage", MathF.Min(Combat.PoseDamageMax, Player.Poses * Combat.PoseDamage));
        if (Player.Coin == CoinSide.Human) { s.Add("regen", Combat.CoinRegen); s.Add("armor", Combat.CoinArmor); }
        if (Player.Coin == CoinSide.Machine) { s.Add("damage", Combat.CoinDamage); s.Add("area", Combat.CoinArea); }
        // Voltik's extra speed turns into damage (the effect decides whether the passive uses speed at all).
        if (passive.Effect == "speed_to_damage" && passive.SpeedToDamage > 0) s.Add("damage", s["moveSpeed"] * passive.SpeedToDamage);
        // Armor can never reach 100%: the cap lives in combat.json armorMax.
        s.Set("armor", MathF.Min(s["armor"], Combat.ArmorMax));
        // Difficulty and Luck are independent stats.
        Player.Stats = s;
        if (s["maxHp"] > before) Player.Hp = MathF.Min(MaxHp, Player.Hp + s["maxHp"] - before);
        Player.Hp = MathF.Min(Player.Hp, MaxHp);
    }

    public void Step(in InputSnapshot input) => StepAll([input]);

    // System order is declared here and nowhere else.
    public void StepAll(ReadOnlySpan<InputSnapshot> inputs)
    {
        if (Outcome != Outcome.Running || Held >= 0) return;
        // The rules never read which player this device shows; make the starting player the same everywhere.
        Use(0);
        if (Cheering) { Cheer(); Use(Local); return; }
        if (Coop)
        {
            TickDecisions();
            if (Outcome != Outcome.Running) { Use(Local); return; }
            if (EveryoneChoosing) { Use(Local); return; }
        }
        else if (Player.Choosing) { Use(Local); return; }
        if (ProfileSteps) _profileMark = Stopwatch.GetTimestamp();
        bool wasFormatting = Formatting;
        Time += StepSeconds;
        TotalTime += StepSeconds;
        StepCount++;
        if (Formatting && !wasFormatting) Messages.Add("format");
        FreezeAll = MathF.Max(0, FreezeAll - StepSeconds);
        foreach (PlayerState p in Players) if (p.DecisionSafety > 0) p.DecisionSafety = MathF.Max(0, p.DecisionSafety - StepSeconds);
        EventSystem.Watch(this);
        Lap(0);

        Span<bool> casts = stackalloc bool[Players.Length];
        foreach (PlayerState p in Players)
        {
            Player = p;
            if (p.Choosing) { p.Previous = p.Position; p.PreviousYaw = p.Yaw; continue; }
            if (p.Downed) { p.Previous = p.Position; p.PreviousYaw = p.Yaw; continue; }
            InputSnapshot act = p.Idle || p.Away ? p.Autopilot.Steer(this) : inputs[p.Index];
            PlayerSystem.Run(this, act);
            casts[p.Index] = act.Ult;
            if ((StepCount % 10) == 0 && p.Field.Target != Map.TileOf(p.Position)) p.Field.Build(Map, p.Position);
        }
        Systems.TeamSystem.Run(this);
        Lap(1);
        GridSystem.Run(this);
        Lap(2);
        foreach (PlayerState p in Players) if (casts[p.Index] && !p.Choosing) { Player = p; UltSystem.Cast(this); }
        Lap(3);
        EnemySystem.Run(this);
        Lap(4);
        foreach (PlayerState p in Players) if (!p.Downed && !p.Choosing) { Player = p; WeaponSystem.Run(this); }
        Lap(5);
        WeaponSystem.RunZones(this);
        Lap(6);
        ProjectileSystem.Run(this);
        Lap(7);
        AreaSystem.Run(this);
        Lap(8);
        foreach (PlayerState p in Players) if (!p.Downed && !p.Choosing) { Player = p; UltSystem.Run(this); }
        Lap(9);
        DamageSystem.Run(this);
        Lap(10);
        DeathSystem.Run(this);
        Lap(11);
        Commands.Playback(World);
        Lap(12);
        PickupSystem.Run(this);
        Lap(13);
        Commands.Playback(World);
        Lap(14);
        StructureSystem.Run(this);
        Lap(15);
        LevelSystem.Run(this);
        Lap(16);
        EventSystem.Run(this);
        Lap(17);
        EntranceSystem.Run(this);
        Lap(18);
        FinaleSystem.Run(this);
        Lap(19);
        SpawnSystem.Run(this);
        Lap(20);
        SurvivalSystem.Run(this);
        Lap(21);
        Commands.Playback(World);
        Lap(22);
        EffectSystem.Run(this);
        if (Coop) ReviveSystem.Run(this);
        Builds.Run(this);
        Lap(23);
        bool fell = false;
        foreach (PlayerState p in Players)
            if (p.Hp <= 0 && !p.Downed) { Player = p; Die(); fell = true; }
        Use(Local);
        GoOn(fell);
        Lap(24);
    }

    /// <summary>Co-op waits for each choice, but not forever; the timer runs every step, moving or not.</summary>
    private void TickDecisions()
    {
        // A returning voter or one who just closed a personal card joins the group vote that is still open.
        if (_groupDecision is { } group)
            foreach (PlayerState p in Players)
                if (IsVoter(p) && p.Decision is null) p.Decision = group;
        foreach (PlayerState p in Players)
        {
            if (p.Decision is not { } decision) continue;
            // Away/Idle/Downed keep a group card but do not age or vote it while absent.
            if (decision.Group && !IsVoter(p)) continue;
            p.DecisionAge += StepSeconds;
            if (p.DecisionAge < (p.Away || p.Idle ? Content.Coop.IdleDecisionSeconds : Content.Coop.DecisionSeconds)) continue;
            if (p.DecisionVoted) continue;
            Use(p.Index);
            AutoChoose(decision);
        }
        Use(0);
        SettleGroup();
    }

    /// <summary>Resolves the group vote as soon as every present voter has voted, or with no present voter.</summary>
    private void SettleGroup()
    {
        if (_groupDecision is not { } group) return;
        bool any = false, all = true;
        foreach (PlayerState p in Players)
        {
            if (!IsVoter(p)) continue;
            any = true;
            if (p.Decision is { Group: true } && ReferenceEquals(p.Decision, group) && p.DecisionVoted) continue;
            all = false;
        }
        if (!any) ResolveGroup(group, auto: true);
        else if (all) ResolveGroup(group, auto: false);
    }

    /// <summary>The option nobody has to pay for, or the first card the player can pay for; -1 when none fits.</summary>
    private static int AutoPick(PlayerState p, Decision decision)
    {
        int safe = Array.FindIndex(decision.Cards, c => c.Kind is CardKind.Leave or CardKind.Stay);
        if (safe >= 0) return safe;
        for (int i = 0; i < decision.Cards.Length; i++) if (decision.Cards[i].Price <= p.Bits) return i;
        return -1;
    }

    private void AutoChoose(Decision decision)
    {
        PlayerState p = Player;
        if (p.Decision != decision) return;
        int pick = AutoPick(p, decision);
        if (pick < 0)
        {
            if (decision.LevelUp && p.Rules.CanSkip) { Skip(); return; }
            CloseDecision(p, decision, -1);
            return;
        }
        Choose(pick);
    }

    /// <summary>A number that two devices share only while their runs are identical.</summary>
    public uint Checksum()
    {
        uint hash = 2166136261;
        void Mix(uint value) => hash = (hash ^ value) * 16777619;
        Mix((uint)StepCount);
        Mix((uint)Rng.State);
        Mix((uint)(Rng.State >> 32));
        Mix(BitConverter.SingleToUInt32Bits(EventAge));
        Mix((uint)BossChests);
        Mix((uint)(MapIndex * 4 + (Surviving ? 1 : 0)));
        Mix((uint)(Travels * 31 + Map.Rubble.Count));
        Mix(BitConverter.SingleToUInt32Bits(BossMoment));
        Mix((uint)(SurvivalBossAtStart ? 1 : 0));
        Mix(BitConverter.SingleToUInt32Bits(SurvivalBossFellAt));
        Mix(BitConverter.SingleToUInt32Bits(SurvivalSide));
        Mix((uint)SurvivalSpawn);
        Mix(BitConverter.SingleToUInt32Bits(Time));
        Mix(BitConverter.SingleToUInt32Bits(TravelLeft));
        Mix((uint)Waves.Left);
        Mix((uint)((int)Waves.Style + Waves.StyleKind * 8));
        Mix(BitConverter.SingleToUInt32Bits(Waves.StyleAge) ^ BitConverter.SingleToUInt32Bits(Waves.StyleSide) * 31);
        Mix(BitConverter.SingleToUInt32Bits(Waves.Age));
        Mix(BitConverter.SingleToUInt32Bits(Waves.Waiting));
        if (Entrance is { } entrance) Mix((uint)entrance.Landed * 31 + BitConverter.SingleToUInt32Bits(entrance.Age));
        Mix(BitConverter.SingleToUInt32Bits(ChestWait));
        Mix(BitConverter.SingleToUInt32Bits(CheerAge));
        foreach (Area area in Areas)
        {
            Mix((uint)area.Kind);
            Mix(BitConverter.SingleToUInt32Bits(area.Yaw));
            Mix(BitConverter.SingleToUInt32Bits(area.Life));
        }
        Mix(_groupDecision is null ? 0u : 1u);
        for (int screen = 0; screen < SplitScreens.Length; screen++)
            Mix((uint)((SplitScreens[screen] ? 1 : 0) | (GatherScreens[screen] ? 2 : 0)) << (screen % 16) * 2);
        foreach (PlayerState p in Players)
        {
            Mix(BitConverter.SingleToUInt32Bits(p.Position.X));
            Mix(BitConverter.SingleToUInt32Bits(p.Position.Y));
            Mix(BitConverter.SingleToUInt32Bits(p.Yaw));
            Mix(BitConverter.SingleToUInt32Bits(p.Hp));
            Mix((uint)(p.Bits * 31 + p.Xp));
            Mix((uint)(p.Level + p.TotalLevel * 256));
            Mix((uint)(p.Poses * 31 + (int)p.Coin * 7 + p.Leaps));
            Mix(BitConverter.SingleToUInt32Bits(p.PoseCooldown));
            Mix(BitConverter.SingleToUInt32Bits(p.LeapTime));
            Mix(BitConverter.SingleToUInt32Bits(p.Mire.Wait) ^ BitConverter.SingleToUInt32Bits(p.Mire.Left) * 31);
            Mix(BitConverter.SingleToUInt32Bits(p.ShockWait));
            Mix((uint)(p.DecisionSerial + p.PendingLevels * 4096));
            Mix(BitConverter.SingleToUInt32Bits(p.Shove.X) ^ BitConverter.SingleToUInt32Bits(p.Shove.Y) * 31);
            Mix(BitConverter.SingleToUInt32Bits(p.Knock.X) ^ BitConverter.SingleToUInt32Bits(p.KnockLeft) * 31);
            Mix((uint)(p.DecisionSerial * 31 + (p.Choosing ? 1 : 0) + (p.DecisionVoted ? 2 : 0) + (p.Downed ? 4 : 0)));
            Mix(BitConverter.SingleToUInt32Bits(p.DecisionAge));
            Mix(BitConverter.SingleToUInt32Bits(p.DecisionSafety));
            Mix((uint)(p.DecisionVote + 2) ^ (uint)p.PendingLevels * 65537);
        }
        foreach (ref Chunk chunk in World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                Mix(BitConverter.SingleToUInt32Bits(positions[i].Value.X));
                Mix(BitConverter.SingleToUInt32Bits(enemies[i].Hp));
                Mix((uint)enemies[i].Cuts);
                Mix((uint)enemies[i].Frame.Lost | (uint)enemies[i].Frame.Worn << 8 | (uint)enemies[i].Frame.Level << 16 | (uint)enemies[i].Frame.Size << 24);
                Mix(BitConverter.SingleToUInt32Bits(enemies[i].Stun));
            }
        }
        return hash;
    }

    /// <summary>A win needs every boss down and, above Normal, the objective too.</summary>
    public bool Victorious => BossDefeated && ObjectiveMet;

    private void Die()
    {
        if (!Player.Revived && Stats["revive"] > 0 && Difficulty.CanRevive != 0)
        {
            Player.Revived = true;
            Player.Hp = MaxHp / 2;
            Player.Invulnerable = 2;
            ClearKillerProtection();
            Tell("revived");
            return;
        }
        if (Coop)
        {
            // The others can still get this one back on its feet.
            Player.Hp = 0;
            Player.Downed = true;
            Player.Rescue = 0;
            Player.Trapped = false;
            Player.RollTime = Player.UltTime = Player.LeapTime = 0;
            Messages.Add("fell");
            if (Players.Any(p => !p.Downed)) { ClearKillerProtection(); return; }
        }
        if (Victorious) { ClearKillerProtection(); Outcome = Outcome.Won; return; }
        CommitKiller();
        Outcome = Outcome.Lost;
    }

    public void Choose(int index)
    {
        PlayerState p = Player;
        if (p.Decision is not { } decision || index < 0 || index >= decision.Cards.Length || decision.Cards[index].Price > p.Bits) return;
        if (decision.Group)
        {
            if (p.DecisionVoted) return;
            (p.DecisionVote, p.DecisionVoted) = (index, true);
            SettleGroup();
            return;
        }
        CloseDecision(p, decision, index);
    }

    /// <summary>Closes one player's decision and applies the card, with the short protection afterwards.</summary>
    private void CloseDecision(PlayerState p, Decision decision, int index)
    {
        PlayerState caller = Player;
        Use(p.Index);
        p.Decision = null;
        if (decision.Chest && !decision.PickOne) foreach (Card card in decision.Cards) Offers.Apply(this, decision, card);
        else if (index >= 0) Offers.Apply(this, decision, decision.Cards[index]);
        if (Coop && p.Decision is null) p.DecisionSafety = Content.Coop.DecisionSafetySeconds;
        p.Autopilot.Forget();
        Player = caller;
    }

    /// <summary>A build takes a card by itself. There was no stop, so there is no protection after it either.</summary>
    internal void TakeAlone(PlayerState p, Decision decision, int index)
    {
        float safety = p.DecisionSafety;
        CloseDecision(p, decision, index);
        p.DecisionSafety = safety;
    }

    /// <summary>
    /// The group voted; the same option wins by unanimity among present voters, otherwise the safe option does nothing.
    /// With no present voter (or an autopilot-only run) the safe automatic choice resolves it, once.
    /// </summary>
    private void ResolveGroup(Decision decision, bool auto)
    {
        PlayerState[] voters = [.. Players.Where(IsVoter)];
        PlayerState[] holders = [.. Players.Where(p => p.Decision is { Group: true } d && ReferenceEquals(d, decision))];
        int safe = Array.FindIndex(decision.Cards, c => c.Kind is CardKind.Leave or CardKind.Stay);
        if (safe < 0) safe = 0;
        int choose = safe;
        if (!auto && voters.Length > 0)
        {
            int first = voters[0].DecisionVote;
            bool unanimous = first >= 0 && voters.All(p => p.Decision is { Group: true } d && ReferenceEquals(d, decision)
                && p.DecisionVoted && p.DecisionVote == first && decision.Cards[first].Price <= p.Bits);
            if (unanimous) choose = first;
        }
        PlayerState caller = voters.FirstOrDefault() ?? holders.FirstOrDefault() ?? Players[0];
        PlayerState before = Player;
        Use(caller.Index);
        foreach (PlayerState p in holders) p.Decision = null;
        Card card = decision.Cards[choose];
        Offers.Apply(this, decision, card);
        if (card.Kind == CardKind.Leave && decision.Source is { } source)
            foreach (PlayerState p in Players) if (!p.Downed) source.Decline(p);
        if (Coop) foreach (PlayerState p in holders) p.DecisionSafety = Content.Coop.DecisionSafetySeconds;
        foreach (PlayerState p in holders) p.Autopilot.Forget();
        _groupDecision = null;
        Player = before;
    }

    /// <summary>
    /// Opens the same choice for the present standing players: the portal is a decision of the group. Absent players keep
    /// whatever personal decision they had; anyone present with a personal decision joins after closing it.
    /// </summary>
    public void OpenGroupDecision(Decision decision)
    {
        if (!Coop) { Player.Decision = decision with { Group = false }; return; }
        if (_groupDecision is not null) return;
        _groupDecision = decision with { Group = true };
        foreach (PlayerState p in Players)
            if (IsVoter(p) && p.Decision is null) p.Decision = _groupDecision;
    }

    public int RerollCost => CardRules.RerollBaseCost + Rerolls * CardRules.RerollStepCost;

    /// <summary>Level-up cards only, when unlocked in the shop.</summary>
    public void Reroll()
    {
        if (Decision is not { LevelUp: true } || !Rules.CanReroll || Player.Bits < RerollCost) return;
        Player.Bits -= RerollCost;
        Player.Rerolls++;
        Decision = Offers.LevelUp(this);
    }

    public void Skip()
    {
        PlayerState p = Player;
        if (p.Decision is not { LevelUp: true } decision || !p.Rules.CanSkip) return;
        PlayerState caller = Player;
        Use(p.Index);
        p.Bits += CardRules.SkipBits;
        p.Decision = null;
        if (Coop) p.DecisionSafety = Content.Coop.DecisionSafetySeconds;
        p.Autopilot.Forget();
        Player = caller;
    }

    public void Ban(int index)
    {
        if (Decision is not { LevelUp: true } decision || !Rules.CanBan || index < 0 || index >= decision.Cards.Length) return;
        string id = decision.Cards[index].Id;
        if (id == "") return;
        Banned.Add(id);
        Decision = Offers.LevelUp(this);
    }

    public void Effect(EffectKind kind, Vector2 from, Vector2 to, float size, float duration, int value = 0, Frame frame = default)
    {
        if (Effects.Count < 250)
            Effects.Add(new Effect { Kind = kind, From = from, To = to, Size = size, Life = duration, Duration = duration, Value = value, Owner = Player.Index, Frame = frame });
    }

    /// <summary>
    /// Swaps in freshly edited files in the middle of a run. Living enemies take their new numbers; the map
    /// keeps its layout until the next sector.
    /// </summary>
    public void Reload(Content content)
    {
        Content old = Content;
        Content = content;
        foreach (PlayerState p in Players)
        {
            p.Monster = content.Monsters.FirstOrDefault(m => m.Id == p.Monster.Id) ?? p.Monster;
            foreach (PowerSlot slot in p.Powers) slot.Def = content.Powers.FirstOrDefault(d => d.Id == slot.Def.Id) ?? slot.Def;
            var protocols = p.Protocols.ToArray();
            p.Protocols.Clear();
            foreach ((ProtocolDef def, int level) in protocols)
                p.Protocols[content.Protocols.FirstOrDefault(d => d.Id == def.Id) ?? def] = level;
            for (int i = 0; i < p.Modules.Count; i++)
                p.Modules[i] = content.Modules.FirstOrDefault(d => d.Id == p.Modules[i].Id) ?? p.Modules[i];
        }

        foreach (ref Chunk chunk in World.Query(in Systems.GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                int type = content.EnemyIndex(old.Enemies[e.Type].Id);
                e.Type = Math.Max(0, type);
                Enemy fresh = Spawning.Make(this, e.Type, e.Elite, e.Miniboss, e.Frame.Size > 0 ? e.Frame : null);
                float scale = e.Scale > 0 ? e.Scale : 1;
                (e.Speed, e.Radius, e.Damage, e.Frame) = (fresh.Speed, fresh.Radius * scale, fresh.Damage, fresh.Frame);
            }
        }
        // Open cards were written from the old numbers: deal level-up cards again, close the rest.
        foreach (PlayerState p in Players)
        {
            if (p.Decision is { LevelUp: true }) p.PendingLevels++;
            p.Decision = null;
        }
        if (Waves.Now is { } wave) Waves.Now = content.Waves.FirstOrDefault(x => x.Id == wave.Id);
        if (Event is { } running) Event = content.Events.FirstOrDefault(x => x.Id == running.Id);
        MapIndex = Math.Min(MapIndex, content.Maps.Length - 1);
        Everyone(sim => sim.RecomputeStats());
    }

    public void Dispose()
    {
        Commands.Dispose();
        World.Destroy(World);
    }
}
