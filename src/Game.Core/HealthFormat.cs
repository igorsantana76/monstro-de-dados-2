using System.Globalization;

namespace Game.Core;

/// <summary>Life numbers for the HUD: below a thousand as they are, then in k and kk with one decimal and a comma.</summary>
public static class HealthFormat
{
    public static string Short(float life)
    {
        if (life <= 0) return "0";
        if (life < 999.5f) return ((int)DetMath.Round(life)).ToString(CultureInfo.InvariantCulture);
        if (life < 999_950f)
        {
            int tenths = (int)DetMath.Round(life / 100f);
            if (tenths < 10_000) return $"{tenths / 10},{tenths % 10}k";
        }
        int tenThousands = (int)DetMath.Round(life / 100_000f);
        return $"{tenThousands / 10},{tenThousands % 10}kk";
    }
}
