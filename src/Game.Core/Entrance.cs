using System.Numerics;

namespace Game.Core;

/// <summary>A boss on its way: which one, where it will stand, and how many seconds after the call.</summary>
public readonly record struct Coming(int Type, Vector2 At, float Land);

/// <summary>The wait between calling the bosses and their arrival. The players keep the controls, and have a circle to leave.</summary>
public sealed class Entrance(string kind, Vector2 at, float seconds)
{
    /// <summary>One of <see cref="Content.Entrances"/>: how it is drawn and heard.</summary>
    public string Kind { get; } = kind;
    public Vector2 At { get; } = at;
    /// <summary>The wait for the first boss.</summary>
    public float Seconds { get; } = seconds;
    /// <summary>Time since the call. It goes on after the last one has landed.</summary>
    public float Age;
    public int Landed;
    public List<Coming> Bosses { get; } = new(2);
    public bool Waiting => Landed < Bosses.Count;
    public float Last => Bosses[^1].Land;
}
