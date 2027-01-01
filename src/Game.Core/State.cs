using System.Numerics;
using Arch.Core;

namespace Game.Core;

public sealed class PowerSlot
{
    public required PowerDef Def;
    /// <summary>How many times it was improved, plus one. The strength is in <see cref="Gains"/>.</summary>
    public int Level = 1;
    /// <summary>What the cards added to each attribute, as a share of level 1; quantity comes whole.</summary>
    public readonly Dictionary<string, float> Gains = [];
    public float Timer = 0.3f;

    public float Of(string attribute) => 1 + Gains.GetValueOrDefault(attribute);
    public float Damage => Def.Damage * Of("damage");
    public float Cooldown => Def.Cooldown / Of("attackSpeed");
    public float Range => Def.Range * Of("range");
    public float Seconds => Def.Seconds * Of("seconds");
    public float Speed => Def.Speed * Of("speed");
    public int More => (int)Gains.GetValueOrDefault("count");
    public void Gain(string attribute, float value) => Gains[attribute] = Gains.GetValueOrDefault(attribute) + value;
    /// <summary>Axe and firewall: whom the turns or echoes of this attack already reached.</summary>
    public Volley Reached = new();
    /// <summary>Axe and firewall: spins or echoes still to come, whether the full one is past, and the time to the next.</summary>
    public int Spins;
    public bool Spun;
    public float Swing;
}

/// <summary>One hero of the run: everything that belongs to a single player.</summary>
public sealed class PlayerState
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public required MonsterDef Monster;
    public required RunRules Rules { get; init; }
    /// <summary>What the hero wears: only for the screen, the rules never look at it.</summary>
    public Outfit Outfit { get; init; } = Outfit.None;
    /// <summary>The build that takes the cards by itself; none when the player chooses them.</summary>
    public BuildDef? Build { get; init; }
    /// <summary>The weapons that the build looks for first, by their ids.</summary>
    public string[] Weapons { get; init; } = [];
    /// <summary>The improvements that a custom build looks for first.</summary>
    public string[] Improvements { get; init; } = [];
    /// <summary>The last things the build took, for the screen.</summary>
    public readonly List<AutoPick> Picks = [];
    public Stats Stats = new();
    /// <summary>The quantity that cards, modules and towers gave, already within its ceiling. Evolutions come on top. Follows from the stats.</summary>
    public int Quantity;
    /// <summary>What towers and cards added.</summary>
    public readonly Stats Bonus = new();
    /// <summary>The part of <see cref="Bonus"/> that came as plain attributes, from towers and people of the map. Only the pause reads it.</summary>
    public readonly Stats Gained = new();
    public readonly HashSet<string> Banned = [];
    public readonly Dictionary<string, float> DamageBy = [];
    public readonly FlowField Field = new();
    public readonly Autopilot Autopilot = new();
    public int Rerolls, PendingLevels;
    public bool Revived, Idle;
    private Decision? _decision;
    public Decision? Decision { get => _decision; set { _decision = value; DecisionAge = 0; DecisionVoted = false; DecisionVote = -1; if (value is not null) DecisionSerial++; } }
    /// <summary>Counts the decisions opened so far, to tell one from the next.</summary>
    public int DecisionSerial { get; private set; }
    /// <summary>Co-op: seconds the open decision has been waiting.</summary>
    public float DecisionAge;
    /// <summary>Frozen while a decision waits for this player.</summary>
    public bool Choosing => _decision is not null;
    /// <summary>A group decision: this player already voted, and the decision stays open until everybody has.</summary>
    public bool DecisionVoted;
    public int DecisionVote = -1;
    /// <summary>Co-op: seconds of protection left after a decision closed.</summary>
    public float DecisionSafety;
    /// <summary>Co-op: fallen and waiting for help; how far the help has come, in seconds.</summary>
    public bool Downed;
    public float Rescue;
    /// <summary>Co-op: the person's connection dropped, so the autopilot plays.</summary>
    public bool Away;
    /// <summary>Has seen enough of the scene of the beaten map.</summary>
    public bool Cheered;
    /// <summary>Inside the quarantine arena, unable to leave.</summary>
    public bool Trapped;

    /// <summary>Copies what <see cref="Systems.PlayerSystem.Walk"/> changes, to try out inputs that are not confirmed yet.</summary>
    public void CopyMotion(PlayerState from)
    {
        (Position, Previous, Facing, RollFrom, RollTo, Slide) = (from.Position, from.Previous, from.Facing, from.RollFrom, from.RollTo, from.Slide);
        (WalkTime, RollTime, RollCooldown, Invulnerable, Turbo, DecisionSafety) = (from.WalkTime, from.RollTime, from.RollCooldown, from.Invulnerable, from.Turbo, from.DecisionSafety);
        (Yaw, PreviousYaw, FacingLeft, Trapped) = (from.Yaw, from.PreviousYaw, from.FacingLeft, from.Trapped);
        (LeapFrom, LeapTo, LeapTime, LeapSeconds) = (from.LeapFrom, from.LeapTo, from.LeapTime, from.LeapSeconds);
        Shove = from.Shove;
        (Knock, KnockLeft) = (from.Knock, from.KnockLeft);
        Mire = from.Mire;
        Stats = from.Stats;
    }

    /// <summary>Arrives on another map: what was under way on the old one is over, and what was won stays.</summary>
    public void Land(float safety)
    {
        (RollTime, RollCooldown, UltTime, UltTick, WalkTime) = (0, 0, 0, 0, 0);
        (LeapTime, Leaps, LeapsWon, LeapPrey, LeapStruck) = (0, 0, 0, Entity.Null, false);
        (Mire, ShockWait) = (default, 0);
        (Slide, Shove, Trapped, Invulnerable) = (Vector2.Zero, Vector2.Zero, false, safety);
        (Knock, KnockLeft) = (Vector2.Zero, 0);
        Autopilot.Forget();
    }

    public Mire Mire;
    /// <summary>Seconds until live floor can shock again.</summary>
    public float ShockWait;
    /// <summary>What is left of a push that is not a blow, in pixels.</summary>
    public Vector2 Shove;
    /// <summary>What is left of being thrown back by a blow: how far, and in how long.</summary>
    public Vector2 Knock;
    public float KnockLeft;
    public Vector2 Position, Previous, Facing = Vector2.UnitX, RollFrom, RollTo;
    public float Hp, WalkTime, RollTime, RollCooldown, UltCooldown, UltTime, UltTick, TrailStep, Invulnerable, Turbo, Flash;
    public bool FacingLeft;
    /// <summary>Body direction (radians, 0 = down the screen), which holds back the walk while it turns, and for the renderer seconds since the main power fired.</summary>
    public float Yaw, PreviousYaw, AttackAge = 9, UltAge = 9;
    /// <summary>Level inside this map: what asks for XP and makes the level-up cards; back to 1 when the map changes.</summary>
    public int Level = 1;
    /// <summary>The level the player sees: never goes back when a map changes, and drives passives, ults and evolutions.</summary>
    public int TotalLevel = 1;
    public int Xp, Bits, Kills, ZipsOpened;
    /// <summary>What the hero has lost to blows, and what lifesteal gave back. Kept for the lab and the results, never for the rules.</summary>
    public float DamageTaken, LifestealHealed;
    public int Stage;          // 0, then 1 and 2 after evolving
    public int First, Second;  // indexes of the chosen branches
    public int UltRank;
    public Vector2 Slide, UltAt;
    public readonly List<PowerSlot> Powers = [];
    public readonly Dictionary<ProtocolDef, int> Protocols = [];
    public readonly List<ModuleDef> Modules = [];
    /// <summary>How many copies of each item are carried; refilled by RecomputeStats without allocating.</summary>
    public readonly Dictionary<string, int> ModuleCounts = new(StringComparer.Ordinal);
    /// <summary>Damage conditional items give per condition ("elite"), refilled by RecomputeStats.</summary>
    public readonly Dictionary<string, float> ConditionalBonuses = new(StringComparer.Ordinal);
    /// <summary>What the shady seller sold, the Zips still free, and the wait of the magnet.</summary>
    public readonly HashSet<string> Deals = [];
    public int FreeZips;
    public float MagnetWait;
    /// <summary>The special still has to happen again, for nothing.</summary>
    public bool UltAgain;
    /// <summary>Modules that a copier made more of: they can no longer be given up.</summary>
    public readonly HashSet<string> Copied = [];
    public float Shield, ShieldDelay, Overclock, Proxy, Stonks;
    /// <summary>Pose: seconds until it can block again, how many were struck in this run and seconds since the last one.</summary>
    public float PoseCooldown, PoseAge = 9;
    public int Poses;
    /// <summary>The coin: seconds until the next toss and the side in charge.</summary>
    public float CoinTime;
    public CoinSide Coin;
    /// <summary>Leaps of the axe's special: the one under way, those still owed and those won by killing.</summary>
    public Vector2 LeapFrom, LeapTo;
    public float LeapTime, LeapSeconds;
    public int Leaps, LeapsWon;
    /// <summary>Whom the leaps of this cast already struck, and whom the special under way reached.</summary>
    public Volley UltReached = new();
    public Entity LeapPrey;
    public bool LeapStruck;
}

/// <summary>None until the first toss.</summary>
public enum CoinSide : byte { None, Human, Machine }

/// <summary>Short-lived visuals. The simulation records them; only the renderer reads them.</summary>
public enum EffectKind : byte { Arc, Bolt, Beam, Blast, Number, Crit, Warning, Spark, Death, Cleave, Pose, Chop }

public struct Effect
{
    public EffectKind Kind;
    public Vector2 From, To;
    public float Size, Life, Duration;
    public int Value;
    /// <summary>The body of a skeleton that fell.</summary>
    public Frame Frame;
    /// <summary>Index of the player it came from.</summary>
    public int Owner;
}

public enum ZoneKind : byte { Glitch, Trail, Vortex, Mine, Rain, Meteor, Singularity }

/// <summary>A ground area: something the player left behind, or a delayed strike of a boss.</summary>
public struct Zone
{
    public Vector2 Position;
    public float Radius, Life, Tick, Damage, Pull;
    public int Owner;
    public ZoneKind Kind;
    /// <summary>The attack it is part of, and which part.</summary>
    public Volley? Volley;
    public int Shot;
    /// <summary>Strikes of a map event: what they do to enemies, and the fragments they leave.</summary>
    public float EnemyDamage;
    public int Gifts;
    public bool Weather;
    /// <summary>For a boss strike: the enemy that called it down.</summary>
    public Entity Source;
}

/// <summary>Square: turned as its owner looks. Plus: four arms from the middle. Spear: a lane that something thrown runs along.</summary>
public enum AreaKind : byte { Cone, Circle, Halo, Lane, Square, Plus, Spear }

/// <summary>What a blow is made of. Only its colours change.</summary>
public enum Element : byte { None, Fire, Water, Earth, Air }

/// <summary>Ground marked by a boss before it strikes. What is drawn is exactly what hurts.</summary>
public struct Area
{
    public AreaKind Kind;
    public Element Element;
    public Vector2 Position;
    /// <summary>Where a cone or a lane points, in the same measure as <see cref="Enemy.Yaw"/>.</summary>
    public float Yaw;
    /// <summary>How far it goes; the safe middle of a halo; half of a cone in radians, or half the width of a lane or an arm. Of a square, the reach is half a side.</summary>
    public float Reach, Inner, Half;
    /// <summary>Seconds until the blow, and how long the warning is. Without damage it only shows where the boss will run.</summary>
    public float Life, Warning, Damage;
    public bool Struck;
    public Entity Boss;

    public readonly bool Covers(Vector2 at)
    {
        Vector2 to = at - Position;
        float far = DetMath.Length(to);
        var way = new Vector2(DetMath.Sin(Yaw), DetMath.Cos(Yaw));
        return Kind switch
        {
            AreaKind.Cone => far < Reach && Vector2.Dot(to, way) >= far * DetMath.Cos(Half),
            AreaKind.Halo => far < Reach && far > Inner,
            AreaKind.Square => MathF.Abs(Vector2.Dot(to, way)) < Reach && MathF.Abs(to.X * way.Y - to.Y * way.X) < Reach,
            AreaKind.Plus => MathF.Abs(Vector2.Dot(to, way)) is var ahead && MathF.Abs(to.X * way.Y - to.Y * way.X) is var beside
                && MathF.Max(ahead, beside) < Reach && MathF.Min(ahead, beside) < Half,
            AreaKind.Lane or AreaKind.Spear => Vector2.Dot(to, way) is >= 0 and var along && along < Reach && MathF.Abs(to.X * way.Y - to.Y * way.X) < Half,
            _ => far < Reach,
        };
    }
}

public readonly record struct Hit(Entity Target, float Damage, bool Freeze, bool Slow, string Source = "", int Owner = 0);

public enum CardKind : byte { NewPower, PowerUp, Protocol, Heal, Bits, Evolve, Stat, Module, Mine, OpenZip, CallBoss, Leave,
    LeaveWin, Stay, Pirate, Quarantine, Copy, Buy, Npc, Deal, Curse }

public sealed record Card(CardKind Kind, string Title, string Text, int Rarity = -1, string Id = "", float Value = 0)
{
    /// <summary>What it improves, each attribute with how much. Empty when the kind of card says it all.</summary>
    public (string Stat, float Value)[] Gains { get; init; } = [];
    /// <summary>What is lost or gets worse with it, told apart in red.</summary>
    public string Cost { get; init; } = "";
    /// <summary>In Fichas. Without enough of them the card can be read, not taken.</summary>
    public int Price { get; init; }
    /// <summary>How often it shows up in a level-up compared with the other cards; 1 is the normal weight.</summary>
    public float Weight { get; init; } = 1;
}

/// <summary>While one is open the whole run is paused; there is no timeout.</summary>
/// <param name="Chest">What came out of a chest: it opens with the chest scene.</param>
/// <param name="PickOne">A chest now shows options and takes only the chosen one; old chests took everything.</param>
public sealed record Decision(string Title, Card[] Cards, Structure? Source = null, bool LevelUp = false, bool Chest = false, bool PickOne = false, bool Group = false)
{
    /// <summary>The best rarity among what was drawn by chance, from 0 to 4; -1 when nothing was, as in a shop or a question.</summary>
    public int Luck(Cards rules)
    {
        int best = LevelUp || Chest ? 0 : -1;
        foreach (Card card in Cards)
            best = Math.Max(best, card.Kind switch
            {
                CardKind.NewPower => rules.NewPowerRarity,
                CardKind.Evolve => rules.EvolutionRarity,
                CardKind.PowerUp or CardKind.Protocol or CardKind.Stat or CardKind.Module => card.Rarity,
                _ => -1,
            });
        return best;
    }
}

public enum Outcome : byte { Running, Won, Lost }
