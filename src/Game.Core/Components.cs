using System.Numerics;

namespace Game.Core;

// Components hold data only.

public struct Position { public Vector2 Value; }

/// <summary>Position at the previous step; the renderer interpolates from it.</summary>
public struct PreviousPosition { public Vector2 Value; }

public struct Velocity { public Vector2 Value; }

/// <summary>Seconds left before the entity is removed.</summary>
public struct Lifetime { public float Seconds; }

public struct Mote { public byte Variant; }

public struct Player { public bool FacingLeft; public float WalkTime; }
