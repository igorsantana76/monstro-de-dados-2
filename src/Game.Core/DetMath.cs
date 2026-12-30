using System.Numerics;

namespace Game.Core;

/// <summary>
/// The maths of the rules, the same bits on every runtime: only IEEE additions, multiplications, divisions and integer
/// operations, with our own polynomials for the transcendental functions and rounding. Never calls MathF/Math functions
/// that change between .NET, Mono and WebAssembly.
/// </summary>
public static class DetMath
{
    public const float PI = 3.14159265f;
    public const float Tau = 6.2831853f;
    private const double Pi = 3.14159265358979323846264338327950;
    private const double HalfPi = 1.57079632679489661923132169163975;
    private const double QuarterPi = 0.78539816339744830961566084581988;
    private const double TauD = 6.28318530717958647692528676655901;
    private const double Ln2 = 0.69314718055994530941723212145818;
    private const double InvLn2 = 1.44269504088896340735992468100189;

    public static float Sin(float x) { (float sin, _) = SinCos(x); return sin; }
    public static float Cos(float x) { (_, float cos) = SinCos(x); return cos; }

    public static (float Sin, float Cos) SinCos(float x)
    {
        if (!float.IsFinite(x)) return (float.NaN, float.NaN);
        double d = x;
        if (d > 1e6 || d < -1e6) d %= TauD;
        long q = (long)(d * (2 / Pi) + (d >= 0 ? 0.5 : -0.5));
        double r = d - q * 1.5707963267948966 - q * 6.123233995736766e-17;
        double r2 = r * r;
        double s = r * (1 + r2 * (-1.0 / 6 + r2 * (1.0 / 120 + r2 * (-1.0 / 5040 + r2 * (1.0 / 362880 + r2 * (-1.0 / 39916800 + r2 * (1.0 / 6227020800)))))));
        double c = 1 + r2 * (-0.5 + r2 * (1.0 / 24 + r2 * (-1.0 / 720 + r2 * (1.0 / 40320 + r2 * (-1.0 / 3628800 + r2 * (1.0 / 479001600 - r2 / 87178291200))))));
        double sin, cos;
        switch ((int)((q % 4 + 4) % 4))
        {
            case 0: (sin, cos) = (s, c); break;
            case 1: (sin, cos) = (c, -s); break;
            case 2: (sin, cos) = (-s, -c); break;
            default: (sin, cos) = (-c, s); break;
        }
        return ((float)sin, (float)cos);
    }

    public static float Atan2(float y, float x)
    {
        if (float.IsNaN(x) || float.IsNaN(y)) return float.NaN;
        if (x == 0 && y == 0) return 0;
        double ax = x < 0 ? -(double)x : x, ay = y < 0 ? -(double)y : y;
        double a = ay > ax ? HalfPi - Atan(ax / ay) : Atan(ay / ax);
        if (x < 0) a = Pi - a;
        if (y < 0) a = -a;
        return (float)a;
    }

    private static double Atan(double z)
    {
        if (z > 0.4142135623730950) return QuarterPi + Atan((z - 1) / (z + 1));
        if (z < -0.4142135623730950) return -QuarterPi + Atan((z + 1) / (1 - z));
        double z2 = z * z, term = 1, sum = 1;
        for (int n = 1; n <= 12; n++) { term *= -z2; sum += term / (2 * n + 1); }
        return z * sum;
    }

    public static float Sqrt(float x)
    {
        if (x <= 0) return x == 0 ? 0 : float.NaN;
        if (!float.IsFinite(x)) return x;
        uint bits = BitConverter.SingleToUInt32Bits(x);
        double y = BitConverter.UInt32BitsToSingle((bits >> 1) + 0x1FC00000u);
        double xd = x;
        for (int i = 0; i < 6; i++) y = 0.5 * (y + xd / y);
        return (float)y;
    }

    public static float Pow(float x, float y)
    {
        if (y == 0) return 1;
        if (x == 1) return 1;
        if (float.IsNaN(x) || float.IsNaN(y)) return float.NaN;
        if (x == 0) return y > 0 ? 0 : float.PositiveInfinity;
        if (x < 0)
        {
            float whole = Round(y);
            if (whole == y)
            {
                int n = (int)whole, e = n < 0 ? -n : n;
                float value = 1, b = x;
                while (e > 0)
                {
                    if ((e & 1) != 0) value *= b;
                    b *= b;
                    e >>= 1;
                }
                return n < 0 ? 1 / value : value;
            }
            return float.NaN;
        }
        return (float)ExpDouble(y * LogDouble(x));
    }

    public static float Exp(float x) => (float)ExpDouble(x);

    private static double ExpDouble(double x)
    {
        if (x > 88.722839) return float.PositiveInfinity;
        if (x < -103.97208) return 0;
        long k = (long)(x * InvLn2 + (x >= 0 ? 0.5 : -0.5));
        double r = x - k * 0.6931471805599453 - k * 2.3190468138462996e-17;
        double sum = 1, term = 1;
        for (int n = 1; n <= 20; n++) { term = term * r / n; sum += term; }
        double scale = 1;
        if (k > 0) for (long i = 0; i < k; i++) scale *= 2;
        else for (long i = 0; i < -k; i++) scale *= 0.5;
        return sum * scale;
    }

    private static double LogDouble(double x)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        int exp = (int)((bits >> 52) & 0x7FF) - 1023;
        double m = BitConverter.Int64BitsToDouble((bits & 0x000FFFFFFFFFFFFFL) | 0x3FF0000000000000L);
        if (m > 1.4142135623730951) { m *= 0.5; exp++; }
        double z = (m - 1) / (m + 1), z2 = z * z, term = z, sum = 0;
        for (int n = 1; n <= 31; n += 2) { sum += term / n; term *= z2; }
        return 2 * sum + exp * Ln2;
    }

    public static float Floor(float x)
    {
        if (!float.IsFinite(x) || x >= 8388608f || x <= -8388608f) return x;
        int i = (int)x;
        return i > x ? i - 1 : i;
    }

    public static float Ceiling(float x)
    {
        if (!float.IsFinite(x) || x >= 8388608f || x <= -8388608f) return x;
        int i = (int)x;
        return i < x ? i + 1 : i;
    }

    /// <summary>The same banker's rounding as MathF.Round: halves go to the even side.</summary>
    public static float Round(float x)
    {
        if (!float.IsFinite(x) || x >= 8388608f || x <= -8388608f) return x;
        float f = Floor(x), diff = x - f;
        if (diff < 0.5f) return f;
        if (diff > 0.5f) return f + 1;
        long i = (long)f;
        return (i & 1) == 0 ? f : f + 1;
    }

    public static float Length(Vector2 v) => Sqrt(v.X * v.X + v.Y * v.Y);

    public static float Distance(Vector2 a, Vector2 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return Sqrt(dx * dx + dy * dy);
    }

    public static Vector2 Normalize(Vector2 v)
    {
        float val = 1.0f / Sqrt(v.X * v.X + v.Y * v.Y);
        return new Vector2(v.X * val, v.Y * val);
    }

    public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
