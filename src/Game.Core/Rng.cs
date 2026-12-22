namespace Game.Core;

/// <summary>Seeded PCG32 generator. Ours, so a seed cannot change meaning with a .NET update.</summary>
public sealed class Rng(ulong seed)
{
    private ulong _state = seed * 6364136223846793005UL + 1442695040888963407UL;

    public ulong State => _state;

    public uint NextUInt()
    {
        ulong old = _state;
        _state = old * 6364136223846793005UL + 1442695040888963407UL;
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
    }

    /// <summary>Uniform in [0, 1).</summary>
    public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

    public float Range(float min, float max) => min + (max - min) * NextFloat();

    public int Range(int minInclusive, int maxExclusive) =>
        minInclusive + (int)((ulong)NextUInt() * (uint)(maxExclusive - minInclusive) >> 32);
}
