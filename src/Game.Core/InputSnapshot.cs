using System.Numerics;

namespace Game.Core;

/// <summary>Everything the simulation may know about the controls for one step.</summary>
/// <param name="Move">Desired direction; length 0 to 1.</param>
public readonly record struct InputSnapshot(Vector2 Move);
