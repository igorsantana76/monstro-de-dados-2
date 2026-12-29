using Game.Core.Systems;

namespace Game.Core;

/// <summary>Shortcuts for testing, offered by the debug panel only.</summary>
public sealed partial class Simulation
{
    public bool Immortal;

    /// <summary>For previews: no new enemies or minibosses appear.</summary>
    public bool SpawnsPaused;

    /// <summary>Fills the experience bar, so the level rises the normal way.</summary>
    public void CheatLevelUp() => Player.Xp = XpNeeded(Player.Level);

    /// <summary>One more rank of the ult, fully charged.</summary>
    public void CheatUlt()
    {
        Player.UltRank = Math.Min(Player.UltRank + 1, Balance.UltLevels.Length);
        Player.UltCooldown = 0;
    }

    /// <summary>Starts the next event of this map, one after the other.</summary>
    public void CheatEvent()
    {
        EventDef[] here = [.. Content.Events.Where(e => e.Map == Area.Id)];
        if (here.Length > 0) EventSystem.Begin(this, here[(Array.FindIndex(here, e => e.Id == _lastEvent) + 1) % here.Length]);
        _lastEvent = Event?.Id ?? "";
    }

    private string _lastEvent = "";

    /// <summary>Starts the next event of the timeline of this map, one after the other.</summary>
    public void CheatWave()
    {
        WaveDef[] here = [.. Content.Waves.Where(w => w.Map == Area.Id).OrderBy(w => w.At)];
        if (here.Length == 0) return;
        WaveSystem.Begin(this, here[(Array.FindIndex(here, w => w.Id == Waves.Now?.Id) + 1) % here.Length]);
        Commands.Playback(World);
    }

    public void CheatObjective() => ObjectiveDone = ObjectiveTotal;

    public void CheatBits(int amount) => Player.Bits += amount;

    public void CheatSkipTime(float seconds)
    {
        Time = Surviving ? Time + seconds : MathF.Min(Time + seconds, MathF.Max(Time, RunLength + WaitedForBoss));
        Player.UltCooldown = 0;
        TotalTime += seconds;
    }

    public void CheatDie()
    {
        Player.Revived = true; // no spare life for this one
        Player.Hp = -999; // below what healing gives in a step
    }

    /// <param name="now">Without the wait before it comes in.</param>
    public void CheatBoss(bool now = true)
    {
        if (!BossCalled) SpawnSystem.CallBoss(this, Player.Position + new System.Numerics.Vector2(0, -60), now);
    }

    /// <summary>The bosses fall and the objective is met, so what comes after them begins.</summary>
    public void CheatWin()
    {
        if (Victorious) return;
        CheatObjective();
        foreach (Arch.Core.Entity boss in Bosses) if (World.IsAlive(boss)) World.Destroy(boss);
        Bosses.Clear();
        (Entrance, BossCalled, BossDefeated, BossesLeft, BossChests) = (null, true, true, 0, 0);
    }

    /// <summary>Drops a chest beside the hero: one of a boss after each one of a miniboss.</summary>
    public void CheatChest()
    {
        if (_chestOfBoss) { BossChests++; ChestWait = Drops.BossChestWait; }
        Spawning.Chest(this, Player.Position + new System.Numerics.Vector2(0, -40), _chestOfBoss ? 1 : 0);
        _chestOfBoss = !_chestOfBoss;
        Commands.Playback(World);
    }

    private bool _chestOfBoss;

    /// <summary>
    /// For test builds: fills the hero with the chosen number of powers and protocols, each at the chosen level,
    /// and puts the map clock at <paramref name="clockSeconds"/>. Uses the same rules and stats as the cards.
    /// </summary>
    public void CheatPreset(int powers, int powerLevel, int protocols, int protocolLevel, float clockSeconds)
    {
        PlayerState p = Player;
        foreach (PowerDef def in Content.Powers)
        {
            if (p.Powers.Count >= powers) break;
            if (p.Powers.Any(s => s.Def == def)) continue;
            p.Powers.Add(new PowerSlot { Def = def });
        }
        float share = CardRules.UpgradeOne[0];
        foreach (PowerSlot slot in p.Powers)
        {
            string bonus = slot.Def.Upgrades.Keys.FirstOrDefault() ?? "";
            while (slot.Level < powerLevel)
            {
                slot.Level++;
                switch (slot.Level % 3)
                {
                    case 0: slot.Gain("damage", share); break;
                    case 1: slot.Gain("attackSpeed", share); break;
                    default:
                        if (bonus != "") slot.Gain(bonus, share);
                        else slot.Gain("damage", share);
                        break;
                }
            }
        }
        if (protocols > 0)
        {
            p.Protocols.Clear();
            int taken = 0;
            foreach (ProtocolDef def in Content.Protocols)
            {
                if (taken >= protocols) break;
                if (def.Stat == "random") continue;
                p.Protocols[def] = protocolLevel;
                taken++;
            }
        }
        RecomputeStats();
        p.Hp = MaxHp;
        CheatSkipTime(MathF.Max(0, clockSeconds));
    }

    /// <summary>Every living enemy takes a fatal hit, so drops and experience appear as usual.</summary>
    public void CheatKillAll()
    {
        foreach (ref Arch.Core.Chunk chunk in World.Query(in GridSystem.Enemies))
        {
            System.Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (!enemies[i].Miniboss && !enemies[i].Guardian && Content.Enemies[enemies[i].Type].Behavior != "boss")
                    AddHit(chunk.Entity(i), 1e9f, false, false);
        }
    }
}
