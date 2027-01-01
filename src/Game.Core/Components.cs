using System.Numerics;
using Arch.Core;

namespace Game.Core;

// Components hold data only.

public struct Position { public Vector2 Value; }

/// <summary>Position at the previous step; the renderer interpolates from it.</summary>
public struct PreviousPosition { public Vector2 Value; }

public struct Velocity { public Vector2 Value; }

/// <summary>What a skeleton walks without.</summary>
[Flags]
public enum Lost : byte { None = 0, ArmL = 1, ArmR = 2, Arms = 3, LegL = 4, LegR = 8, Legs = 12, Head = 16 }

/// <summary>The pieces of armour a skeleton wears.</summary>
[Flags]
public enum Worn : byte { None = 0, Helmet = 1, Vest = 2, Pants = 4, Boots = 8 }

/// <summary>The body of one skeleton. Everybody else has the empty one: whole, unarmoured and of the common size.</summary>
public struct Frame
{
    public Lost Lost;
    public Worn Worn;
    /// <summary>Armour from 1 to 3 and size from 1 to 3; 0 is none.</summary>
    public byte Level, Size;
}

/// <summary>The slowness of ivy: it takes hold every <c>sandTick</c> seconds of standing there, and each hold lasts <c>sandSlowSeconds</c>, even outside.</summary>
public struct Mire
{
    public float Wait, Left;

    /// <summary>One step. Returns what is left of the speed.</summary>
    public float Pace(bool inside, WorldConfig world)
    {
        Wait = System.MathF.Max(0, Wait - Simulation.StepSeconds);
        Left = System.MathF.Max(0, Left - Simulation.StepSeconds);
        if (inside && Wait <= 0) (Wait, Left) = (world.SandTick, world.SandSlowSeconds);
        return Left > 0 ? world.SandSpeed : 1;
    }
}

public struct Enemy
{
    public Frame Frame;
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
    public Mire Mire;
    /// <summary>Which of the names of its map a minboss of the hordes carries.</summary>
    public int Nick;
    /// <summary>Seconds still slowed by the blow it gave.</summary>
    public float HitSlow;
    /// <summary>To which side of the way it walks, from -1 to 1, so that the swarm does not form a line.</summary>
    public float Lane;
    /// <summary>Where it is walking, and in how many steps it looks again.</summary>
    public Vector2 Way;
    public int Look;
    /// <summary>Came in a tight block and stays so.</summary>
    public bool Tight;
    public Vector2 Charge;
    /// <summary>Seconds a boss that has just come in still spends roaring: it neither moves, hurts nor attacks.</summary>
    public float Calm;
    /// <summary>Boss: seconds left of the warning of a marked attack, and how many blows of it have fallen.</summary>
    public float Wind;
    public int Volley;
    public int State;
    public bool Elite, Miniboss, FacingLeft, Arena;
    /// <summary>This enemy landed the blow that ended the run; it cannot die and stays in the defeat scene.</summary>
    public bool Killer;
    /// <summary>A miniboss that leaves neither chest nor Bits: only some of those that come together do.</summary>
    public bool Poor;
    /// <summary>Carries the chest of its horde.</summary>
    public bool Bearer;
    /// <summary>Part of a special horde: gives no XP, Fichas, items or power-ups when it falls.</summary>
    public bool NoLoot;
    /// <summary>Levels granted when the chest this enemy carries is picked up.</summary>
    public int RewardLevels;
    /// <summary>How big a weak copy of a miniboss is; 0 is the size of its kind.</summary>
    public float Scale;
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
    /// <summary>The attack it is part of, and which part; whom it goes for; how fast it flies, how long it goes out and its size, already improved.</summary>
    public Volley? Volley;
    public int Shot;
    public Entity Target;
    /// <summary>For an enemy shot: the enemy that fired it, to be shown if it kills the hero.</summary>
    public Entity SourceEnemy;
    public float Speed, Out, Size;
}

public enum PickupKind : byte { Xp, Bits, Heal, Magnet, Bomb, Freeze, Turbo, Overclock, Proxy, Stonks, Chest }

public struct Pickup
{
    public PickupKind Kind;
    /// <summary>How much it is worth. A chest: 0 from a miniboss, 1 from a boss.</summary>
    public int Value;
    public bool Pulled;
    /// <summary>For a chest: levels granted to every player when it is picked up.</summary>
    public int RewardLevels;
}
