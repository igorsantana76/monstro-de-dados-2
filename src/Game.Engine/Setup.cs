using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The first questions on a phone: controls and camera, for each way of holding it, answered by touching pictures.
public sealed partial class GameApp
{
    private const float Lean = 0.72f; // how much of the picture is shown, around the hero
    private static readonly string[] SetupPictures = ["tall_top", "tall_chase", "wide_top", "wide_chase"];
    private static readonly Color Skin = new(238, 190, 150, 255), SkinDark = new(120, 72, 56, 255);

    private readonly record struct Answer(string Label, bool Recommended, bool Above, bool OneHand, bool Right, Action Take);

    private readonly Texture2D[] _setupViews = new Texture2D[SetupPictures.Length];
    private int _setupStep; // 0 is the offer of the recommended way; then one question each
    private Scene _setupNext = Scene.Title;
    private Hold _upright = new(), _sideways = new();

    /// <summary>Whether these questions were never answered on this phone. A computer has nothing to answer.</summary>
    private bool SetupDue => _platform.Touch && _profile.SetupSeen < Profile.SetupVersion;

    /// <summary>Asks how the person wants to play, and goes on to a screen after it.</summary>
    private void OpenSetup(Scene next)
    {
        (_scene, _setupNext, _setupStep) = (Scene.Setup, next, 0);
        (_upright, _sideways) = (Recommended(false), Recommended(true));
    }

    /// <summary>What the game suggests: the same values that someone who never chose gets.</summary>
    private Hold Recommended(bool wide)
    {
        Controls c = _content.Controls;
        return new Hold
        {
            Controls = (wide ? c.WideOneHand : c.TallOneHand) != 0 ? ControlsChoice.OneHand : ControlsChoice.Stick,
            Camera = (wide ? c.WideAbove : c.TallAbove) != 0 ? CameraChoice.Above : CameraChoice.Behind,
            StickSide = (wide ? c.WideStickRight : c.TallStickRight) != 0 ? 2 : 1,
        };
    }

    private void FinishSetup()
    {
        // The side on a phone on its side is not asked, so a choice made in the options stays.
        if (_profile.Sideways.StickSide != 0) _sideways.StickSide = _profile.Sideways.StickSide;
        (_profile.Upright, _profile.Sideways, _profile.SetupSeen) = (_upright, _sideways, Profile.SetupVersion);
        Persist();
        ResetChase();
        ResetThumb();
        Play("start");
        _scene = _setupNext;
    }

    private void DrawSetup()
    {
        Backdrop();
        if (_setupStep == 0) { DrawSetupOffer(); return; }
        bool wide = _setupStep > 2, camera = _setupStep is 2 or 3;
        Hold hold = wide ? _sideways : _upright, best = Recommended(wide);
        bool above = hold.Camera == CameraChoice.Above, oneHand = hold.Controls == ControlsChoice.OneHand, right = hold.StickSide == 2;
        Answer Camera(bool from) => new(from ? "viewAbove" : "viewBehind", best.Camera == CameraChoice.Above == from, from, oneHand, right,
            () => hold.Camera = from ? CameraChoice.Above : CameraChoice.Behind);
        Answer Stick(string label, int side) => new(label, best.Controls == ControlsChoice.Stick && (wide || best.StickSide == side), above, false, side == 2, () =>
        {
            hold.Controls = ControlsChoice.Stick;
            if (!wide) hold.StickSide = side;
        });
        var hand = new Answer("oneHand", best.Controls == ControlsChoice.OneHand, above, true, right, () => hold.Controls = ControlsChoice.OneHand);
        Answer[] answers = camera ? [Camera(true), Camera(false)] : wide ? [hand, Stick("joystick", right ? 2 : 1)] : [hand, Stick("joyLeft", 1), Stick("joyRight", 2)];

        int middle = _view.Width / 2, bottom = _view.Height - 30;
        Heading($"{_content.Text(wide ? "setupWide" : "setupTall")}  {_setupStep}/4", middle, 10);
        Heading(_content.Text(camera ? "setupCamera" : "setupControls"), middle, 28, Ui.Bright);

        // Pictures of a phone on its side go one over the other on a phone held upright; everything else goes side by side.
        bool stacked = wide && !_view.Wide;
        int n = answers.Length, top = 48, room = bottom - 6 - top;
        int width = stacked ? _view.Width - 24 : Math.Min(150, (_view.Width - 16 - (n - 1) * 5) / n);
        List<string>[] labels = [.. answers.Select(a => GameFont.Wrap(_content.Text(a.Label), width - 6))];
        int words = labels.Max(l => l.Count) * 11 + 5;
        int tallest = stacked ? (room - (n - 1) * 6) / n : room;
        (int W, int H) picture = Fit(width - 8, tallest - words - 8, wide);
        int height = picture.H + words + 8, across = stacked ? width : n * width + (n - 1) * 5;
        int x = middle - across / 2, y = top + Math.Max(0, (room - (stacked ? n * height + (n - 1) * 6 : height)) / 3);
        Answer? taken = null;
        for (int i = 0; i < n; i++)
        {
            Answer a = answers[i];
            Ui.Box(x, y, width, height, Ui.Panel, a.Recommended ? Ui.Gold : Ui.Border);
            if (a.Recommended) Ui.Box(x + 1, y + 1, width - 2, height - 2, Color.Blank, Ui.Gold);
            Phone(x + (width - picture.W) / 2, y + 5, picture.W, picture.H, wide, a);
            int line = y + picture.H + 9;
            foreach (string word in labels[i]) { _font.Center(word, x + width / 2, line, a.Recommended ? Ui.Gold : Ui.Bright); line += 11; }
            if (_ui.Hit(x, y, width, height)) taken = a;
            if (stacked) y += height + 6; else x += width + 5;
        }
        if (_ui.Button(_view.Width - 8 - 100, bottom, 100, 24, _content.Text("recommended"), Ui.Gold)) taken = answers.First(a => a.Recommended);
        if (_ui.Button(8, bottom, 52, 24, _content.Text("back"))) { Play("back"); _setupStep--; return; }
        if (taken is not { } chosen) return;
        chosen.Take();
        if (_setupStep == 4) FinishSetup();
        else { Play("select"); _setupStep++; }
    }

    /// <summary>The first page: everything as recommended with one touch, or the four questions.</summary>
    private void DrawSetupOffer()
    {
        int middle = _view.Width / 2, w = Math.Min(_view.Width - 24, 230);
        Heading(_content.Text("setupTitle"), middle, 10);
        // Where there is less height, the buttons share a row.
        bool wide = _view.Wide, back = _setupNext == Scene.Controls;
        int first = _view.Height - (wide ? 34 : 86) - (back && !wide ? 24 : 0);
        var about = GameFont.Wrap(_content.Text("setupAbout"), _view.Width - 28);
        int notes = first - about.Count * 14 - 4;
        for (int i = 0; i < about.Count; i++) Heading(about[i], middle, notes + i * 14, Ui.Soft);

        const int top = 32, words = 36;
        int room = notes - 8 - top, gap = 8, whole = Math.Min(_view.Width - 16, 320);
        // The two phones, each in the way it is held, with what is recommended for it.
        (int W, int H) tall = Fit((whole - gap) * 2 / 5 - 8, room - words - 8, false), side = Fit((whole - gap) * 3 / 5 - 8, room - words - 8, true);
        int left = (whole - gap) * 2 / 5, height = Math.Max(tall.H, side.H) + words + 8, start = middle - whole / 2, y = top + Math.Max(0, (room - height) / 3);
        Card(start, left, tall, false);
        Card(start + left + gap, whole - gap - left, side, true);

        int half = wide ? (Math.Min(_view.Width - 16, 320) - 6) / 2 : w, from = wide ? middle - half - 3 : middle - w / 2;
        if (back && wide) { half -= 28; from += 28; }
        if (_ui.Button(from, first, half, 28, _content.Text("setupAll"), Ui.Gold))
        {
            (_upright, _sideways) = (Recommended(false), Recommended(true));
            FinishSetup();
            return;
        }
        if (_ui.Button(wide ? from + half + 6 : from, wide ? first : first + 33, half, wide ? 28 : 24, _content.Text("setupChoose"))) { Play("tap"); _setupStep = 1; }
        if (back && _ui.Button(8, _view.Height - (wide ? 34 : 28), 52, wide ? 28 : 24, _content.Text("back"))) { Play("back"); _scene = _setupNext; }

        void Card(int x, int width, (int W, int H) picture, bool lying)
        {
            Hold best = Recommended(lying);
            bool above = best.Camera == CameraChoice.Above, oneHand = best.Controls == ControlsChoice.OneHand;
            Ui.Box(x, y, width, height, Ui.Panel, Ui.Border);
            Phone(x + (width - picture.W) / 2, y + 5 + (height - words - 8 - picture.H) / 2, picture.W, picture.H, lying, new Answer("", true, above, oneHand, best.StickSide == 2, () => { }));
            int line = y + height - words + 2;
            _font.Center(_content.Text(lying ? "sideways" : "upright"), x + width / 2, line, Ui.Gold);
            _font.Center(_content.Text(above ? "viewAbove" : "viewBehind"), x + width / 2, line + 11, Ui.Bright);
            _font.Center(_content.Text(oneHand ? "oneHand" : "joystick"), x + width / 2, line + 22, Ui.Bright);
        }
    }

    /// <summary>The largest phone that fits in a space.</summary>
    private static (int W, int H) Fit(int width, int height, bool lying)
    {
        float shape = lying ? 16 / 9f : 9 / 16f;
        float w = MathF.Min(width, height * shape);
        return ((int)w, (int)(w / shape));
    }

    /// <summary>A phone with the game on it and the fingers that play it, moving as they would.</summary>
    private void Phone(int x, int y, int w, int h, bool lying, Answer a)
    {
        int index = (lying ? 2 : 0) + (a.Above ? 0 : 1);
        if (_setupViews[index].Id == 0)
        {
            _setupViews[index] = Raylib.LoadTexture($"assets/setup/{SetupPictures[index]}.png");
            Raylib.SetTextureFilter(_setupViews[index], TextureFilter.Bilinear);
        }
        Texture2D view = _setupViews[index];
        var body = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(body, 0.14f, 6, new Color(16, 18, 32, 255));
        var glass = new Rectangle(x + 2, y + 2, w - 4, h - 4);
        // The hero is a little above the middle when seen from behind.
        float sw = view.Width * Lean, sh = view.Height * Lean;
        Raylib.DrawTexturePro(view, new Rectangle((view.Width - sw) / 2, (view.Height - sh) / 2, sw, sh), glass, Vector2.Zero, 0, Color.White);
        Probe?.Icons.Add((body, "setup_" + SetupPictures[index]));

        // Everything on the glass is measured by its short side.
        float unit = Math.Min(w, h) / 10f, angle = (float)_now * 1.6f;
        Vector2 At(float fx, float fy) => new(glass.X + glass.Width * fx, glass.Y + glass.Height * fy);
        if (a.OneHand)
        {
            Vector2 middle = lying ? At(0.76f, 0.62f) : At(0.6f, 0.72f);
            float swing = MathF.Sin(angle), reach = 2 * unit;
            Vector2 tip = middle + new Vector2(swing * reach, -MathF.Abs(swing) * unit * 0.4f);
            float toward = MathF.Cos(angle) >= 0 ? 1 : -1;
            Raylib.DrawLineEx(middle - new Vector2(reach, 0), middle + new Vector2(reach, 0), unit * 0.45f, new Color(255, 255, 255, 150));
            Vector2 end = middle + new Vector2(toward * (reach + unit), 0);
            Arrow(end, toward, unit);
            Finger(At(1, 1), tip, unit);
            return;
        }
        float cx = lying ? 0.17f : 0.27f, cy = lying ? 0.72f : 0.82f;
        Vector2 stick = At(a.Right ? 1 - cx : cx, cy), knob = stick + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * unit * 0.8f;
        Vector2 roll = At(a.Right ? 0.11f : 0.89f, lying ? 0.82f : 0.88f), ult = At(a.Right ? 0.24f : 0.76f, lying ? 0.6f : 0.79f);
        Raylib.DrawCircleV(stick, unit * 1.9f, new Color(255, 255, 255, 90));
        Raylib.DrawRing(stick, unit * 1.6f, unit * 1.9f, 0, 360, 24, Color.White);
        Raylib.DrawCircleV(roll, unit * 0.9f, Ui.Bright);
        Raylib.DrawCircleV(ult, unit * 0.9f, Ui.Gold);
        Finger(At(a.Right ? 1 : 0, 1), knob, unit);
        // On its side the phone is held with both hands.
        if (lying) Finger(At(a.Right ? 0 : 1, 1), roll, unit);
    }

    private static void Arrow(Vector2 tip, float toward, float unit)
    {
        var back = new Vector2(-toward * unit, 0);
        Vector2 a = tip + back + new Vector2(0, -unit * 0.8f), b = tip + back + new Vector2(0, unit * 0.8f);
        // Corners go counter-clockwise, or the triangle is not drawn.
        if (toward > 0) Raylib.DrawTriangle(tip, a, b, Color.White); else Raylib.DrawTriangle(tip, b, a, Color.White);
    }

    /// <summary>A thumb that comes from a corner of the phone.</summary>
    private static void Finger(Vector2 from, Vector2 tip, float unit)
    {
        // Two passes: a dark one, a little larger, is the ink around it.
        from.X += MathF.Sign(tip.X - from.X) * unit * 0.9f;
        for (int pass = 0; pass < 2; pass++)
        {
            Color color = pass == 0 ? SkinDark : Skin;
            float thick = unit * (pass == 0 ? 1.05f : 0.85f);
            Raylib.DrawLineEx(from, tip, thick * 2, color);
            Raylib.DrawCircleV(tip, thick, color);
            Raylib.DrawCircleV(from, thick, color);
        }
        Raylib.DrawCircleV(tip + new Vector2(0, -unit * 0.15f), unit * 0.45f, new Color(255, 226, 205, 255));
    }
}
