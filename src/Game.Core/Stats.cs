namespace Game.Core;

/// <summary>The one list of attributes that passives, protocols, modules, towers and evolutions all change.</summary>
public sealed class Stats
{
    private static readonly string[] Names =
        ["damage", "attackSpeed", "area", "moveSpeed", "maxHp", "regen", "armor", "pickup", "xp", "luck", "crit",
         "count", "freeze", "deathBlast", "fatal", "revive", "corruption", "duration", "projSpeed", "knockback", "shield",
         "lifesteal", "evasion", "thorns", "bits", "chips", "shock", "freeZip", "doubleAttack", "eliteDamage", "maxLevel", "killCooldown"];

    public static ReadOnlySpan<string> All => Names;

    private readonly float[] _values = new float[Names.Length];

    public static bool Exists(string name) => Array.IndexOf(Names, name) >= 0;

    public float this[string name] => _values[Array.IndexOf(Names, name)];

    public void Add(string name, float value) => _values[Array.IndexOf(Names, name)] += value;

    public float Damage => 1 + this["damage"];
    public float AttackSpeed => 1 + this["attackSpeed"];
    public float Area => 1 + this["area"];
    public float MoveSpeed => 1 + this["moveSpeed"];
}
