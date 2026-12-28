using Arch.Core;

namespace Game.Core;

/// <summary>What one attack of several shots has already struck, so that no enemy takes two of them.</summary>
public sealed class Volley
{
    private readonly Dictionary<Entity, (int Shot, float Until)> _struck = [];
    /// <summary>Who each shot goes for, so that two never go for the same one.</summary>
    private readonly HashSet<Entity> _aimed = [];

    /// <summary>Whether a shot may strike this enemy. From then on, for as long as it holds, only that shot may.</summary>
    public bool Takes(Entity enemy, int shot, float now = 0, float hold = float.PositiveInfinity)
    {
        if (_struck.TryGetValue(enemy, out var by) && by.Shot != shot && now < by.Until) return false;
        _struck[enemy] = (shot, now + hold);
        return true;
    }

    public bool Struck(Entity enemy) => _struck.ContainsKey(enemy);
    public bool Free(Entity enemy) => !_aimed.Contains(enemy) && !_struck.ContainsKey(enemy);
    public void Aim(Entity enemy) => _aimed.Add(enemy);
}
