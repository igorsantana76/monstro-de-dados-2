using System.Numerics;
using Arch.Core;

namespace Game.Core;

public sealed class PowerSlot
{
    public required PowerDef Def;
    public int Level = 1;
    public float Timer = 0.3f;
}

public sealed class PlayerState
{
    public Vector2 Position, Previous, Facing = Vector2.UnitX, DashDirection;
    public float Hp, WalkTime, DashTime, DashCooldown, Invulnerable, Turbo, Flash;
    public bool FacingLeft;
    public int Level = 1, Xp, Bits, Kills, ZipsOpened;
    public int Stage;          // 0, then 1 and 2 after evolving
    public int First, Second;  // indexes of the chosen branches
    public readonly List<PowerSlot> Powers = [];
    public readonly Dictionary<ProtocolDef, int> Protocols = [];
    public readonly List<ModuleDef> Modules = [];
    public float Shield, ShieldDelay, Overclock, Proxy, Stonks;
}

/// <summary>Short-lived visuals. The simulation records them; only the renderer reads them.</summary>
public enum EffectKind : byte { Arc, Bolt, Beam, Blast, Number, Crit, Warning }

public struct Effect
{
    public EffectKind Kind;
    public Vector2 From, To;
    public float Size, Life, Duration;
    public int Value;
}

/// <summary>A ground area: a glitch zone of the player, or a delayed strike of the boss.</summary>
public struct Zone
{
    public Vector2 Position;
    public float Radius, Life, Tick, Damage;
}

public readonly record struct Hit(Entity Target, float Damage, bool Freeze, bool Slow);

public enum CardKind : byte { NewPower, PowerUp, Protocol, Heal, Bits, Evolve, Stat, Module, Mine, OpenZip, CallBoss, Leave,
    NextSector, LeaveWin, Stay, Pirate, Quarantine, Copy, Buy }

public sealed record Card(CardKind Kind, string Title, string Text, int Rarity = -1, string Id = "", float Value = 0);

/// <summary>While one is open the whole run is paused; there is no timeout.</summary>
public sealed record Decision(string Title, Card[] Cards, Structure? Source = null, bool LevelUp = false);

public enum Outcome : byte { Running, Won, Lost }
