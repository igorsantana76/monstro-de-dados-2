namespace Game.Core;

public static class Angles
{
    /// <summary>The shortest signed way from one direction to another, in radians.</summary>
    public static float Difference(float from, float to)
    {
        float d = (to - from) % MathF.Tau;
        return d > MathF.PI ? d - MathF.Tau : d < -MathF.PI ? d + MathF.Tau : d;
    }

    /// <summary>Turns towards a direction by at most <paramref name="step"/> radians.</summary>
    public static float Turn(float from, float to, float step) => from + Math.Clamp(Difference(from, to), -step, step);

    /// <summary>Between two directions, the short way round.</summary>
    public static float Lerp(float from, float to, float amount) => from + Difference(from, to) * amount;
}
