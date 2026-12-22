using Game.Core.Systems;

namespace Game.Core;

/// <summary>Shortcuts for testing, offered by the debug panel only.</summary>
public sealed partial class Simulation
{
    public bool Immortal;

    /// <summary>Fills the experience bar, so the level rises the normal way.</summary>
    public void CheatLevelUp() => Player.Xp = LevelSystem.XpFor(Balance, Player.Level);

    public void CheatBits(int amount) => Player.Bits += amount;

    public void CheatSkipTime(float seconds)
    {
        Time = MathF.Min(Time + seconds, FormatStart);
        TotalTime += seconds;
    }

    public void CheatBoss()
    {
        if (!BossCalled) SpawnSystem.CallBoss(this, Player.Position + new System.Numerics.Vector2(0, -60));
    }

    /// <summary>Every living enemy takes a fatal hit, so drops and experience appear as usual.</summary>
    public void CheatKillAll()
    {
        foreach (ref Arch.Core.Chunk chunk in World.Query(in GridSystem.Enemies))
        {
            System.Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (!enemies[i].Miniboss && Content.Enemies[enemies[i].Type].Behavior != "boss") enemies[i].Hp = 0;
        }
    }
}
