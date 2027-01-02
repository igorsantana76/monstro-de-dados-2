using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core;

// What a beaten map leads to: survival where the way ends, or the next map (asked for by Igor).
public sealed partial class Simulation
{
    /// <summary>The maps beaten so far in this run, in order. They count as won whatever happens next.</summary>
    public List<int> Beaten { get; } = [];
    /// <summary>After the boss where the way ends: the clock counts up and the run lasts until somebody falls or leaves by the portal.</summary>
    public bool Surviving { get; private set; }
    /// <summary>Seconds until the next map; 0 when nobody is on the way.</summary>
    public float TravelLeft { get; private set; }
    /// <summary>Seconds inside the final swarm and in survival, which pay more.</summary>
    public float Overtime { get; private set; }
    /// <summary>The last whole minute of survival that brought its minibosses.</summary>
    public int SurvivedMinutes;
    /// <summary>How many times this run has gone to another map.</summary>
    public int Travels { get; private set; }
    private float _arrived;
    /// <summary>Seconds on this map: the strength of the enemies counts from here.</summary>
    public float MapClock => TotalTime - _arrived;
    /// <summary>The numbers of the enemies: of the difficulty chosen on the first map, and of the easiest after a trip.</summary>
    public DifficultyDef Foes => Travels > 0 ? Content.Difficulties[0] : Difficulty;
    /// <summary>The moment in the life of the boss, fixed when it is called.</summary>
    public float BossMoment;
    /// <summary>Survival began with a boss alive: its multipliers start at the base and stay frozen until it falls or the cap.</summary>
    public bool SurvivalBossAtStart;
    /// <summary>Seconds of survival when the last boss fell, or -1 while none has.</summary>
    public float SurvivalBossFellAt = -1;
    /// <summary>Direction from the hero where the survival block comes from, and the slot of the next enemy in it.</summary>
    public float SurvivalSide;
    public int SurvivalSpawn;
    /// <summary>Minibosses of the hordes so far, which gives each the next name.</summary>
    public int NanoBosses;
    private bool _settled;

    /// <summary>Above Normal, a beaten map leads to the next one. With friends it is survival or leaving (asked for by Igor).</summary>
    public bool HasNextMap => (!Coop || Content.Coop.NextMap != 0) && Difficulty.NextMap != 0 && MapIndex + 1 < Content.Maps.Length;

    /// <summary>Sets the clock of a map to its beginning.</summary>
    private void StartClock() => (Time, WaitedForBoss, FormatStart) = (0, 0, RunLength + Balance.BossGraceSeconds);

    /// <summary>At the end of each step: notes the win, waits for the chest, and then goes on.</summary>
    private void GoOn(bool fell)
    {
        if (Formatting || Surviving) Overtime += StepSeconds;
        if (Surviving && BossDefeated && SurvivalBossFellAt < 0) SurvivalBossFellAt = Time;
        if (Victorious && !Beaten.Contains(MapIndex))
        {
            Beaten.Add(MapIndex);
            if (Cheers && !fell) StartCheer();
        }
        if (BossDefeated && !AnyDecision) ChestWait = MathF.Max(0, ChestWait - StepSeconds);
        if (fell || Outcome != Outcome.Running || !BossDefeated || AnyDecision) return;
        if (TravelLeft > 0)
        {
            TravelLeft -= StepSeconds;
            if (TravelLeft <= 0) NextMap();
            return;
        }
        if (_settled || BossChests > 0 && ChestWait > 0) return;
        if (!ObjectiveMet)
        {
            if (!_toldMissing) Messages.Add("objectiveMissing");
            _toldMissing = true;
            return;
        }
        _settled = true;
        PickupSystem.PullAll(this);
        if (!HasNextMap)
        {
            // Beaten after the clock ran out: survival is already going, only the way out opens.
            if (Surviving) { BossCalled = false; OpenPortals(); }
            else Survive(keepBoss: false);
            return;
        }
        TravelLeft = MathF.Max(StepSeconds, Content.Survival.TravelSeconds);
        Messages.Add("travel");
    }

    // ---- The scene of a beaten map (decision 85): the run stands still until everybody has seen it ---------------------

    /// <summary>Somebody is watching, so a beaten map stops the run for its scene.</summary>
    public bool Cheers { get; init; }
    public bool Cheering { get; private set; }
    /// <summary>Seconds of the scene so far.</summary>
    public float CheerAge { get; private set; }
    /// <summary>Where the last boss fell, and when.</summary>
    public (Vector2 At, float When)? BossFell { get; set; }
    /// <summary>The boss whose fall won the map, for the scene to show it; null when something else did.</summary>
    public Vector2? CheerBoss => BossFell is { } fell && TotalTime - fell.When < 0.5f ? fell.At : null;

    private void StartCheer()
    {
        (Cheering, CheerAge) = (true, 0);
        foreach (PlayerState p in Players) p.Cheered = false;
    }

    /// <summary>The player in use wants the run to go on.</summary>
    public void GoOnPlaying()
    {
        if (Cheering) Player.Cheered = true;
    }

    /// <summary>Only what is falling apart still moves, slowly.</summary>
    private void Cheer()
    {
        CheerAge += StepSeconds;
        EffectSystem.Run(this, Content.Survival.CheerSlow);
        bool late = Coop && CheerAge >= Content.Coop.CheerSeconds;
        if (!late && !Players.All(p => p.Cheered || p.Idle || p.Away)) return;
        (Cheering, CheerAge) = (false, 0);
        // Nobody has looked at the enemies for a while.
        foreach (PlayerState p in Players) p.Invulnerable = MathF.Max(p.Invulnerable, Content.Survival.CheerSafety);
    }

    /// <summary>The clock goes back to zero and counts up. With <paramref name="keepBoss"/> the boss stays where it is and can still be beaten.</summary>
    public void Survive(bool keepBoss)
    {
        Surviving = true;
        SurvivedMinutes = 0;
        SurvivalBossAtStart = keepBoss && BossCalled && !BossDefeated;
        SurvivalBossFellAt = -1;
        SurvivalSide = SpawnRng.Range(0, MathF.Tau);
        SurvivalSpawn = 0;
        StartClock();
        FormatStart = float.MaxValue;
        if (!keepBoss)
        {
            BossCalled = false;
            Entrance = null;
            Bosses.Clear();
            OpenPortals();
        }
        Messages.Add("survival");
    }

    private void OpenPortals()
    {
        foreach (Structure s in Map.Structures)
        {
            if (s.Kind != StructureKind.Portal) continue;
            // It is open again, as the way out. Whoever is on it now has to come back.
            (s.Used, s.Charge) = (false, 0);
            foreach (PlayerState p in Players) s.Decline(p);
        }
    }

    /// <summary>The inner walls of the map fall, and the ways around them are found again.</summary>
    public void Shatter()
    {
        Map.Shatter();
        foreach (PlayerState p in Players) p.Field.Build(Map, p.Position);
    }

    /// <summary>The heroes take everything they have; nothing of the old map comes along.</summary>
    private void NextMap()
    {
        Commands.Playback(World);
        World.Destroy(World);
        World = World.Create();
        MapIndex++;
        Travels++;
        _arrived = TotalTime;
        (Surviving, SurvivedMinutes, BossMoment, SurvivalBossAtStart, SurvivalBossFellAt, SurvivalSide, SurvivalSpawn) = (false, 0, 0, false, -1, 0, 0);
        Hits.Clear();
        Effects.Clear();
        Zones.Clear();
        Strikes.Clear();
        Areas.Clear();
        Bosses.Clear();
        (Entrance, Event, EventAge) = (null, null, 0);
        Waves = new WaveState();
        (BossCalled, BossDefeated, _settled, _toldMissing) = (false, false, false, false);
        (BossesLeft, BossChests, ChestWait, Pirated, Quarantined) = (0, 0, 0, 0, 0);
        (ArenaLeft, ArenaReward, ObjectiveDone, FreezeAll, TravelLeft) = (0, false, 0, 0, 0);
        BuildMap();
        foreach (PlayerState p in Players)
        {
            if (p.Downed)
            {
                Use(p.Index);
                (p.Downed, p.Rescue, p.Hp) = (false, 0, MaxHp * Content.Coop.ReviveHealth);
            }
            // The new map starts its own level scale; the level the player sees keeps counting in TotalLevel.
            p.Level = 1;
            p.Xp = 0;
            p.Land(Content.Survival.ArriveSafety);
        }
        Use(0);
        GridSystem.Run(this);
        Messages.Add("arrived");
    }

    /// <summary>Whether everybody who can still walk is at a place. Those on the autopilot are not waited for; somebody choosing waits for their choice first.</summary>
    public bool GroupAt(Vector2 at, float reach)
    {
        foreach (PlayerState p in Players)
            if (!p.Downed && !p.Away && (p.Choosing || DetMath.Distance(at, p.Position) > reach)) return false;
        return true;
    }
}
