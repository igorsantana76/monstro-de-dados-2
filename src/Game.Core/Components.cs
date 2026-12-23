using System.Numerics;
using Arch.Core;

namespace Game.Core;

// Components hold data only.

public struct Position { public Vector2 Value; }

/// <summary>Position at the previous step; the renderer interpolates from it.</summary>
public struct PreviousPosition { public Vector2 Value; }

public struct Velocity { public Vector2 Value; }

public struct Enemy
{
    public int Type;
    public float Hp, MaxHp, Damage, Speed, Radius;
    public float Freeze, Slow, Flash, Timer, OrbitCooldown, Age, PierceCooldown, Poison, PoisonTick, PoisonDamage, PoisonSpread;
    public int Stolen;
    /// <summary>Open wounds of an axe: how many, for how long, and what each takes per second. Apart from the infection, so both can act.</summary>
    public int Cuts, CutOwner;
    public float CutTime, CutTick, CutDamage, Stun;
    /// <summary>Index of the player whose infection this is.</summary>
    public int PoisonOwner;
    public bool Revived, Guardian;
    public Vector2 Charge;
    public int State;
    public bool Elite, Miniboss, FacingLeft, Arena;
    /// <summary>For the renderer: which way the body faces (radians, 0 = down the screen), now and one step ago.</summary>
    public float Yaw, PreviousYaw;
    /// <summary>For the renderer: the state being shown, the one before it and for how long, so clips can blend.</summary>
    public int ShownState, FormerState;
    public float StateAge;
    /// <summary>For the renderer: how far the walking animation has come; it stands still while frozen.</summary>
    public float Stride;
    public bool Still;
    /// <summary>For drawing only: the animation frame on show and the stride it was taken at.</summary>
    public int PoseTick;
    public float PoseStride;
}

public enum ProjectileKind : byte { Homing, EnemyShot, Boomerang, Saw, Bolt }

public struct Projectile
{
    public ProjectileKind Kind;
    public float Damage, Life, Age;
    /// <summary>Index of the player who fired it.</summary>
    public int Owner;
    /// <summary>The power that fired it, for the damage report.</summary>
    public PowerDef? Source;
}

public enum PickupKind : byte { Xp, Bits, Heal, Magnet, Bomb, Freeze, Turbo, Overclock, Proxy, Stonks, Chest }

public struct Pickup
{
    public PickupKind Kind;
    /// <summary>How much it is worth. A chest: 0 from a miniboss, 1 from a boss.</summary>
    public int Value;
    public bool Pulled;
}
