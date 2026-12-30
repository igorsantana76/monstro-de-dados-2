using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Immediate-mode panels and buttons; a button reports a tap released inside it.</summary>
public sealed class Ui(GameFont font)
{
    /// <summary>The colours of the world on the screen, a little transparent so that it shows through.</summary>
    public static Color Panel { get; private set; } = new(22, 26, 54, 232);
    public static Color Border { get; private set; } = new(60, 127, 140, 255);
    public static readonly Color Bright = new(168, 236, 224, 255);
    public static readonly Color Soft = new(150, 160, 200, 255);
    public static readonly Color Gold = new(255, 216, 80, 255);
    /// <summary>Fichas, the money of a run: their own colour, apart from that of Ouro.</summary>
    public static readonly Color Token = new(217, 155, 255, 255);
    /// <summary>A price there is no money for.</summary>
    public static readonly Color Short = new(128, 124, 150, 255);

    /// <summary>Panels and buttons take the colours of a world.</summary>
    public static void Dress(ThemeDef theme) => (Panel, Border) = (Hex(theme.Panel, 232), Hex(theme.Border, 255));

    private static Color Hex(string hex, byte alpha)
    {
        (float r, float g, float b) = ThemeDef.Color(hex);
        return new Color((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), alpha);
    }

    private readonly record struct Area(Rectangle At, string Label, bool Main);
    private readonly List<Area> _areas = [], _free = [];

    // With a controller there is no finger: one of the places is lit, and the buttons act on it.
    private readonly Dictionary<int, Rectangle> _litBy = [];
    private MenuPress _press;
    private bool _lights;
    private int _screen = -1;

    /// <summary>The place that the controller is on.</summary>
    public Rectangle? Lit { get; private set; }
    /// <summary>Where going back and changing the page are on this screen, to show their buttons there.</summary>
    public Rectangle? BackAt { get; private set; }
    public Rectangle? PreviousAt { get; private set; }
    public Rectangle? NextAt { get; private set; }
    /// <summary>The words of the buttons that go back.</summary>
    public string[] BackWords { get; set; } = [];
    /// <summary>Set while drawing what a controller does not walk through, such as the panel of the run.</summary>
    public bool Aside { get; set; }

    public Vector2? Tap { get; private set; }
    /// <summary>A button took the tap of this frame.</summary>
    public bool Took { get; private set; }

    /// <summary>Starts a frame with the tap that its buttons may take.</summary>
    /// <param name="screen">Each screen remembers its lit place.</param>
    /// <param name="lights">A controller is in use and there is something to choose.</param>
    public void Begin(Vector2? tap, int screen = 0, bool lights = false, MenuPress press = default)
    {
        (Tap, Took) = (tap, false);
        (_lights, _press) = (lights, lights ? press : default);
        if (screen != _screen) (_screen, Lit) = (screen, _litBy.TryGetValue(screen, out Rectangle known) ? known : null);
        else if (_press.Step != Vector2.Zero && Lit is { } from) Lit = Step(from, _press.Step) ?? Lit;
        (BackAt, PreviousAt, NextAt) = (null, null, null);
        _areas.Clear();
        _free.Clear();
        Aside = false;
    }

    /// <summary>Forgets the lit place, for a new set of things to choose from.</summary>
    public void Relight() { Lit = null; _litBy.Remove(_screen); }

    /// <summary>The nearest place in a direction. What lies straight ahead is preferred to what is closer but aside.</summary>
    private Rectangle? Step(Rectangle from, Vector2 way)
    {
        Rectangle? best = null;
        float least = float.MaxValue;
        bool flat = way.X != 0;
        foreach (Area area in _free)
        {
            Rectangle to = area.At;
            // How far ahead its near edge is, and how far aside its nearest part.
            float ahead = way.X > 0 ? to.X - (from.X + from.Width) : way.X < 0 ? from.X - (to.X + to.Width) : way.Y > 0 ? to.Y - (from.Y + from.Height) : from.Y - (to.Y + to.Height);
            float centers = Vector2.Dot(Middle(to) - Middle(from), way);
            if (centers < 1 || ahead < -4) continue;
            float aside = flat ? Apart(from.Y, from.Height, to.Y, to.Height) : Apart(from.X, from.Width, to.X, to.Width);
            float drift = flat ? MathF.Abs(Middle(to).Y - Middle(from).Y) : MathF.Abs(Middle(to).X - Middle(from).X);
            float cost = MathF.Max(0, ahead) + aside * 3 + drift * 0.1f;
            if (cost < least) (least, best) = (cost, to);
        }
        return best;
    }

    private static float Apart(float a, float sizeA, float b, float sizeB) => MathF.Max(0, MathF.Max(a, b) - MathF.Min(a + sizeA, b + sizeB));
    private static Vector2 Middle(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    /// <summary>Ends a frame: keeps the light on something that is there. True when there is a lit place to show.</summary>
    public bool End()
    {
        if (!_lights || _free.Count == 0) return false;
        if (Lit is not { } lit || !_free.Exists(a => a.At.Equals(lit)))
        {
            Area best = default;
            float most = 0;
            if (Lit is { } old)
                foreach (Area a in _free)
                {
                    float shared = MathF.Max(0, MathF.Min(a.At.X + a.At.Width, old.X + old.Width) - MathF.Max(a.At.X, old.X)) * MathF.Max(0, MathF.Min(a.At.Y + a.At.Height, old.Y + old.Height) - MathF.Max(a.At.Y, old.Y));
                    if (shared > most) (most, best) = (shared, a);
                }
            if (most == 0)
            {
                int main = _free.FindIndex(a => a.Main);
                if (main < 0) main = Math.Max(0, _free.FindIndex(a => !BackWords.Contains(a.Label)));
                best = _free[main];
            }
            Lit = best.At;
        }
        _litBy[_screen] = Lit.Value;
        return true;
    }

    /// <summary>A tap anywhere that no button took.</summary>
    public bool TakeTap()
    {
        if (Tap is null && (!_press.Confirm || Took)) return false;
        (Tap, Took) = (null, true);
        return true;
    }

    /// <summary>Whether this place is on a button of the last frame.</summary>
    public bool Over(Vector2 at) => _areas.Exists(a => Raylib.CheckCollisionPointRec(at, a.At));

    public ScreenProbe? Probe { get; set; }

    public static void Box(int x, int y, int w, int h, Color fill, Color border)
    {
        Raylib.DrawRectangle(x, y, w, 1, border);
        Raylib.DrawRectangle(x, y + h - 1, w, 1, border);
        Raylib.DrawRectangle(x, y + 1, 1, h - 2, border);
        Raylib.DrawRectangle(x + w - 1, y + 1, 1, h - 2, border);
        Raylib.DrawRectangle(x + 1, y + 1, w - 2, h - 2, fill);
    }

    public bool Hit(int x, int y, int w, int h, string label = "", bool main = false)
    {
        var area = new Area(new Rectangle(x, y, w, h), label, main);
        _areas.Add(area);
        Probe?.Touch.Add((area.At, label));
        if (!Aside) _free.Add(area);
        if (_lights && !Aside && Pressed(area)) { Took = true; return true; }
        if (Tap is not { } t || t.X < x || t.Y < y || t.X >= x + w || t.Y >= y + h) return false;
        (Tap, Took) = (null, true); // one tap, one button
        return true;
    }

    /// <summary>Whether a button of the controller is for this place.</summary>
    private bool Pressed(Area area)
    {
        if (BackAt is null && BackWords.Contains(area.Label)) BackAt = area.At;
        else if (area.Label is "<<") PreviousAt ??= area.At;
        else if (area.Label is ">>") NextAt ??= area.At;
        if (Took) return false;
        return _press.Confirm && Lit is { } lit && lit.Equals(area.At)
            || _press.Back && BackAt is { } back && back.Equals(area.At)
            || _press.Page < 0 && area.Label == "<<" || _press.Page > 0 && area.Label == ">>";
    }

    public bool Button(int x, int y, int w, int h, string label, Color? border = null)
    {
        Box(x, y, w, h, Panel, border ?? Border);
        font.CenterWithin(label, x + w / 2, y + (h - GameFont.LineHeight) / 2, w - 4, Bright);
        return Hit(x, y, w, h, label, border is { } own && own.Equals(Gold));
    }
}
