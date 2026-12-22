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
    public Vector2 Position, Previous, Facing = Vector2.UnitX, RollFrom, RollTo;
    public float Hp, WalkTime, RollTime, RollCooldown, UltCooldown, UltTime, UltTick, TrailStep, Invulnerable, Turbo, Flash;
    public bool FacingLeft;
    /// <summary>For the renderer: body direction (radians, 0 = down the screen) and seconds since the main power fired.</summary>
    public float Yaw, PreviousYaw, AttackAge = 9, UltAge = 9;
    public int Level = 1, Xp, Bits, Kills, ZipsOpened;
    public int Stage;          // 0, then 1 and 2 after evolving
    public int First, Second;  // indexes of the chosen branches
    public int UltRank;
    public Vector2 Slide, UltAt;
    public readonly List<PowerSlot> Powers = [];
    public readonly Dictionary<ProtocolDef, int> Protocols = [];
    public readonly List<ModuleDef> Modules = [];
    public float Shield, ShieldDelay, Overclock, Proxy, Stonks;
}

/// <summary>Short-lived visuals. The simulation records them; only the renderer reads them.</summary>
public enum EffectKind : byte { Arc, Bolt, Beam, Blast, Number, Crit, Warning, Spark, Death }

public struct Effect
{
    public EffectKind Kind;
    public Vector2 From, To;
    public float Size, Life, Duration;
    public int Value;
}

public enum ZoneKind : byte { Glitch, Trail, Vortex, Mine, Rain, Meteor, Singularity }

/// <summary>A ground area: something the player left behind, or a delayed strike of a boss.</summary>
public struct Zone
{
    public Vector2 Position;
    public float Radius, Life, Tick, Damage, Pull;
    public ZoneKind Kind;
}

public readonly record struct Hit(Entity Target, float Damage, bool Freeze, bool Slow, string Source = "");

public enum CardKind : byte { NewPower, PowerUp, Protocol, Heal, Bits, Evolve, Stat, Module, Mine, OpenZip, CallBoss, Leave,
    LeaveWin, Stay, Pirate, Quarantine, Copy, Buy }

public sealed record Card(CardKind Kind, string Title, string Text, int Rarity = -1, string Id = "", float Value = 0);

/// <summary>While one is open the whole run is paused; there is no timeout.</summary>
public sealed record Decision(string Title, Card[] Cards, Structure? Source = null, bool LevelUp = false);

public enum Outcome : byte { Running, Won, Lost }
