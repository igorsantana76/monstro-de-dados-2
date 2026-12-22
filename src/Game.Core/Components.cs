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
    public float Freeze, Slow, Flash, Timer, OrbitCooldown, Age;
    public Vector2 Charge;
    public int State;
    public bool Elite, Miniboss, FacingLeft, Arena;
}

public enum ProjectileKind : byte { Homing, EnemyShot }

public struct Projectile
{
    public ProjectileKind Kind;
    public float Damage, Life;
}

public enum PickupKind : byte { Xp, Bits, Heal, Magnet, Bomb, Freeze, Turbo, Overclock, Proxy, Stonks }

public struct Pickup
{
    public PickupKind Kind;
    public int Value;
    public bool Pulled;
}
