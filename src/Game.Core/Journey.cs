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
    private bool _settled;

    /// <summary>Above Normal, a beaten map leads to the next one.</summary>
    public bool HasNextMap => Difficulty.NextMap != 0 && MapIndex + 1 < Content.Maps.Length;

    /// <summary>Sets the clock of a map to its beginning.</summary>
    private void StartClock() => (Time, WaitedForBoss, FormatStart) = (0, 0, RunLength + Balance.BossGraceSeconds);

    /// <summary>At the end of each step: notes the win, waits for the chest, and then goes on.</summary>
    private void GoOn(bool fell)
    {
        if (Formatting || Surviving) Overtime += StepSeconds;
        if (Victorious && !Beaten.Contains(MapIndex)) Beaten.Add(MapIndex);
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
        if (!HasNextMap) { Survive(); return; }
        TravelLeft = MathF.Max(StepSeconds, Content.Survival.TravelSeconds);
        Messages.Add("travel");
    }

    private void Survive()
    {
        Surviving = true;
        StartClock();
        FormatStart = float.MaxValue;
        BossCalled = false;
        Entrance = null;
        Bosses.Clear();
        foreach (Structure s in Map.Structures)
        {
            if (s.Kind != StructureKind.Portal) continue;
            // It is open again, as the way out. Whoever is on it now has to come back.
            (s.Used, s.Charge) = (false, 0);
            foreach (PlayerState p in Players) s.Decline(p);
        }
        Messages.Add("survival");
    }

    /// <summary>The heroes take everything they have; nothing of the old map comes along.</summary>
    private void NextMap()
    {
        Commands.Playback(World);
        World.Destroy(World);
        World = World.Create();
        MapIndex++;
        Hits.Clear();
        Effects.Clear();
        Zones.Clear();
        Strikes.Clear();
        Areas.Clear();
        Bosses.Clear();
        (Entrance, Event, EventAge) = (null, null, 0);
        Waves = new WaveState();
        (BossCalled, BossDefeated, _settled, _toldMissing) = (false, false, false, false);
        (BossesLeft, BossChests, ChestWait, Pirated) = (0, 0, 0, 0);
        (ArenaLeft, ArenaReward, ObjectiveDone, FreezeAll, TravelLeft) = (0, false, 0, 0, 0);
        BuildMap();
        foreach (PlayerState p in Players)
        {
            if (p.Downed)
            {
                Use(p.Index);
                (p.Downed, p.Rescue, p.Hp) = (false, 0, MaxHp * Content.Coop.ReviveHealth);
            }
            p.Land(Content.Survival.ArriveSafety);
        }
        Use(Local);
        GridSystem.Run(this);
        Messages.Add("arrived");
    }

    /// <summary>Whether everybody who can still walk is at a place. Those on the autopilot are not waited for.</summary>
    public bool GroupAt(Vector2 at, float reach)
    {
        foreach (PlayerState p in Players)
            if (!p.Downed && !p.Away && Vector2.Distance(at, p.Position) > reach) return false;
        return true;
    }
}
