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
    /// <summary>One focus context (a screen, or one seat's card panel) shown this frame.</summary>
    public readonly record struct Focus(Rectangle At, Rectangle? Back, Rectangle? Previous, Rectangle? Next, bool Main);

    private sealed class Section(int screen)
    {
        public readonly int Screen = screen;
        public readonly List<Area> Areas = [], Free = [];
        public Rectangle? Lit, BackAt, PreviousAt, NextAt;
        public MenuPress Press;
        public bool Lights, Took, Aside;
        public Vector2? Tap, BackTap;
        public int View;
    }

    private readonly Dictionary<int, Section> _sections = [];
    private readonly Stack<Section> _stack = [];
    private readonly List<Focus> _focused = [];
    private readonly List<Section> _shown = []; // the contexts of this frame, in every view
    private int _view;
    private Section _cur = new(0), _main = new(0);

    /// <summary>The place that the last used controller is on in the main context.</summary>
    public Rectangle? Lit => _cur.Lit;
    /// <summary>Where going back and changing the page are on this screen, to show their buttons there.</summary>
    public Rectangle? BackAt => _cur.BackAt;
    public Rectangle? PreviousAt => _cur.PreviousAt;
    public Rectangle? NextAt => _cur.NextAt;
    /// <summary>Every focus context that was lit this frame, for drawing borders around all of them.</summary>
    public IReadOnlyList<Focus> Focused => _focused;
    /// <summary>The words of the buttons that go back.</summary>
    public string[] BackWords { get; set; } = [];
    /// <summary>Set while drawing what a controller does not walk through, such as the panel of the run.</summary>
    public bool Aside { get => _cur.Aside; set => _cur.Aside = value; }

    /// <summary>While something is open over a screen, what lies below is drawn but answers nobody.</summary>
    public bool Covered { get; set; }

    /// <summary>Where the mouse is on the panel, when one is in use.</summary>
    public Vector2? Pointer { get; set; }
    /// <summary>Whether the mouse is over this place.</summary>
    public bool Pointed(Rectangle at) => !Covered && Pointer is { } p && Raylib.CheckCollisionPointRec(p, at);
    /// <summary>Whether a controller, or the keys, are on this place.</summary>
    public bool IsLit(Rectangle at) => !Covered && _cur.Lights && _cur.Lit is { } lit && lit.Equals(at);

    public Vector2? Tap => _cur.Tap;
    /// <summary>A button took the tap of this frame.</summary>
    public bool Took => _cur.Took;

    private Section Enter(int screen, Vector2? tap, bool lights, MenuPress press)
    {
        if (!_sections.TryGetValue(screen, out Section? section)) _sections[screen] = section = new Section(screen);
        section.Press = lights ? press : default;
        section.Lights = lights;
        // The highlight walks over what the last frame offered to touch.
        if (section.Press.Step != Vector2.Zero && section.Lit is { } from) section.Lit = Step(section.Free, from, section.Press.Step) ?? section.Lit;
        (section.Tap, section.BackTap, section.Took, section.Aside, section.View) = (tap, null, false, false, _view);
        _shown.Add(section);
        (section.BackAt, section.PreviousAt, section.NextAt) = (null, null, null);
        section.Areas.Clear();
        section.Free.Clear();
        return section;
    }

    /// <summary>Starts a frame with the tap that its buttons may take.</summary>
    /// <param name="screen">Each screen remembers its lit place.</param>
    /// <param name="lights">A controller is in use and there is something to choose.</param>
    /// <param name="backTap">A tap of somebody who does not own this screen: it only reaches the buttons that go back.</param>
    public void Begin(Vector2? tap, int screen = 0, bool lights = false, MenuPress press = default, Vector2? backTap = null)
    {
        _shown.Clear();
        _view = 0;
        Covered = false;
        Restart(screen, tap, lights, press);
        _main.BackTap = backTap;
    }

    /// <summary>Starts one of the views of a split screen, with the tap in its own pixels. Its lit places are not those of the other view.</summary>
    public void BeginView(int view, Vector2? tap)
    {
        _view = view;
        Restart(9000 + view, tap, false, default);
    }

    private void Restart(int screen, Vector2? tap, bool lights, MenuPress press)
    {
        _focused.Clear();
        _stack.Clear();
        _main = Enter(screen, tap, lights, press);
        _cur = _main;
    }

    /// <summary>Starts another independent focus context in the same frame, like one local seat's compact card panel.</summary>
    public void Push(int screen, Vector2? tap, bool lights, MenuPress press)
    {
        _stack.Push(_cur);
        _cur = Enter(screen, tap, lights, press);
    }

    /// <summary>Ends the extra context started by <see cref="Push"/> and keeps its highlight for drawing.</summary>
    public void Pop()
    {
        Finish(_cur);
        _cur = _stack.Count > 0 ? _stack.Pop() : _main;
    }

    /// <summary>Forgets the lit place, for a new set of things to choose from.</summary>
    public void Relight() { _cur.Lit = null; }

    /// <summary>The nearest place in a direction. What lies straight ahead is preferred to what is closer but aside.</summary>
    private static Rectangle? Step(List<Area> free, Rectangle from, Vector2 way)
    {
        Rectangle? best = null;
        float least = float.MaxValue;
        bool flat = way.X != 0;
        foreach (Area area in free)
        {
            Rectangle to = area.At;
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

    private void Finish(Section section)
    {
        if (!section.Lights || section.Free.Count == 0) return;
        if (section.Lit is not { } lit || !section.Free.Exists(a => a.At.Equals(lit)))
        {
            Area best = default;
            float most = 0;
            if (section.Lit is { } old)
                foreach (Area a in section.Free)
                {
                    float shared = MathF.Max(0, MathF.Min(a.At.X + a.At.Width, old.X + old.Width) - MathF.Max(a.At.X, old.X)) * MathF.Max(0, MathF.Min(a.At.Y + a.At.Height, old.Y + old.Height) - MathF.Max(a.At.Y, old.Y));
                    if (shared > most) (most, best) = (shared, a);
                }
            if (most == 0)
            {
                int main = section.Free.FindIndex(a => a.Main);
                if (main < 0) main = Math.Max(0, section.Free.FindIndex(a => !BackWords.Contains(a.Label)));
                best = section.Free[main];
            }
            section.Lit = best.At;
        }
        _focused.Add(new Focus(section.Lit.Value, section.BackAt, section.PreviousAt, section.NextAt, ReferenceEquals(section, _main)));
    }

    /// <summary>Ends the main frame context: keeps the light on something that is there. True when there is a lit place.</summary>
    public bool End()
    {
        Finish(_main);
        _cur = _main;
        return _main.Lit is not null && _main.Lights && _main.Free.Count > 0;
    }

    /// <summary>A tap anywhere that no button took.</summary>
    public bool TakeTap()
    {
        if (_cur.Tap is null && (!_cur.Press.Confirm || _cur.Took)) return false;
        (_cur.Tap, _cur.Took) = (null, true);
        return true;
    }

    /// <summary>Whether this place is on a button of the last frame.</summary>
    public bool Over(Vector2 at) => Over(at, 0);
    /// <summary>The same in one view of a split screen, in the pixels of that view.</summary>
    public bool Over(Vector2 at, int view) => _shown.Exists(s => s.View == view && s.Areas.Exists(a => Raylib.CheckCollisionPointRec(at, a.At)));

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
        _cur.Areas.Add(area);
        Probe?.Touch.Add((area.At, label));
        if (Covered) return false;
        if (!_cur.Aside) _cur.Free.Add(area);
        if (_cur.Lights && !_cur.Aside && Pressed(area)) { _cur.Took = true; return true; }
        if (_cur.BackTap is { } b && BackWords.Contains(label) && Raylib.CheckCollisionPointRec(b, area.At)) { (_cur.BackTap, _cur.Took) = (null, true); return true; }
        if (_cur.Tap is not { } t || t.X < x || t.Y < y || t.X >= x + w || t.Y >= y + h) return false;
        (_cur.Tap, _cur.Took) = (null, true); // one tap, one button
        return true;
    }

    /// <summary>A row of choices on top of the screen: the shoulder buttons walk through it from anywhere. Returns how far to go, and their marks sit over its two ends.</summary>
    public int Tabs(Rectangle first, Rectangle last)
    {
        if (Covered) return 0;
        (_cur.PreviousAt, _cur.NextAt) = (_cur.PreviousAt ?? first, _cur.NextAt ?? last);
        if (!_cur.Lights || _cur.Took || _cur.Press.Page == 0) return 0;
        _cur.Took = true;
        return _cur.Press.Page;
    }

    /// <summary>Whether a button of the controller is for this place.</summary>
    private bool Pressed(Area area)
    {
        if (_cur.BackAt is null && BackWords.Contains(area.Label)) _cur.BackAt = area.At;
        else if (area.Label is "<<") _cur.PreviousAt ??= area.At;
        else if (area.Label is ">>") _cur.NextAt ??= area.At;
        if (_cur.Took) return false;
        return _cur.Press.Confirm && _cur.Lit is { } lit && lit.Equals(area.At)
            || _cur.Press.Back && _cur.BackAt is { } back && back.Equals(area.At)
            || _cur.Press.Page < 0 && area.Label == "<<" || _cur.Press.Page > 0 && area.Label == ">>";
    }

    public bool Button(int x, int y, int w, int h, string label, Color? border = null)
    {
        Box(x, y, w, h, Panel, border ?? Border);
        int cut = label.IndexOf(": ", StringComparison.Ordinal);
        // What is being chosen on the left and what it is now on the right, as the rows of a table, with the same margin on both sides.
        if (cut > 0 && GameFont.Width(label) + 16 <= w)
        {
            string value = label[(cut + 2)..];
            font.StartAt(label.AsSpan(0, cut), x + 7, y + h / 2f, w, Bright);
            font.StartAt(value, x + w - 7 - font.InkWidth(value), y + h / 2f, w, Gold);
        }
        else font.CenterIn(label, x, y, w, h, Bright, 2);
        return Hit(x, y, w, h, label, border is { } own && own.Equals(Gold));
    }
}
