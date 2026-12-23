using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The first screen: the monster last played, close and in focus, in front of the newest world, under the name of the game.
public sealed partial class GameApp
{
    /// <summary>How many times wider than tall the name is; tools/SpriteGen says it when it draws it.</summary>
    private const float LogoShape = 2.3f;
    private const float LogoFall = 0.45f, GleamEvery = 6;
    public static int Element = int.Parse(Environment.GetEnvironmentVariable("ELEMENT") ?? "0");
    // light behind, top, bottom, side, panel, border, sun
    private static readonly string[][] Powers = [
        ["#ffb040", "#fff2a0", "#ff5a10", "#5a0a10", "#3a0c14", "#ff8a30", "#ffd090"],
        ["#70f0ff", "#f0ffff", "#18a8e0", "#062a60", "#06264a", "#48d0e8", "#c8f4ff"],
        ["#c8ff70", "#f4ffb0", "#c88a30", "#38200e", "#2a1c12", "#7ad850", "#ffe8b0"],
        ["#f0f4ff", "#ffffff", "#8a9cf4", "#281a60", "#221a50", "#b4c4ff", "#f4f4ff"],
        ["#ffffff", "#ffffff", "#b8bcd0", "#241c38", "#181428", "#ffffff", "#fff4e0"],
        ["#c0a0ff", "#ffffff", "#ffc040", "#40105c", "#160c30", "#b080ff", "#fff0e0"]];
    private const string LogoPath = "assets/sprites/logo.png";
    private Texture2D _logo;
    private Shader _logoShader;
    private double _titleSince = -1;

    private void LoadLogo()
    {
        _logo = Raylib.LoadTexture(LogoPath);
        if (_logo.Id == 0) throw new InvalidDataException($"cannot load {LogoPath}");
        Raylib.GenTextureMipmaps(ref _logo);
        Raylib.SetTextureFilter(_logo, TextureFilter.Trilinear);
        Raylib.SetTextureWrap(_logo, TextureWrap.Clamp);
        _logoShader = Shaders.Load(null, Shaders.LogoFragment);
    }

    /// <summary>The name of the game, which falls into place once and gleams now and then.</summary>
    private void DrawLogo(float x, float y, float width)
    {
        if (_titleSince < 0) _titleSince = _now;
        float since = (float)(_now - _titleSince), left = 1 - Math.Clamp(since / LogoFall, 0, 1), size = 1 + left * left * 1.6f;
        float flash = since < LogoFall ? 0 : 0.9f * MathF.Exp((LogoFall - since) * 6), gleam = since % GleamEvery / 1.1f * 1.7f - 0.2f;
        float w = width * size, h = width / LogoShape * size;
        void Tone(string name, string hex) { (float r, float g, float b) = ThemeDef.Color(hex); SetLogo(name, new Vector3(r, g, b), ShaderUniformDataType.Vec3); }
        Tone("uTop", _theme.LogoTop);
        Tone("uBottom", _theme.LogoBottom);
        Tone("uSide", _theme.LogoSide);
        SetLogo("uShine", new Vector2(gleam, flash), ShaderUniformDataType.Vec2);
        Raylib.BeginShaderMode(_logoShader);
        Raylib.DrawTexturePro(_logo, new Rectangle(0, 0, _logo.Width, _logo.Height),
            new Rectangle(x + (width - w) / 2, y + (width / LogoShape - h) / 2, w, h), Vector2.Zero, 0, Color.White with { A = (byte)(255 * (1 - left * left)) });
        Raylib.EndShaderMode();
    }

    private void SetLogo<T>(string name, T value, ShaderUniformDataType type) where T : unmanaged =>
        Raylib.SetShaderValue(_logoShader, Raylib.GetShaderLocation(_logoShader, name), value, type);

    /// <summary>The monster last played, large, from the thighs up, with the light opening behind it.</summary>
    private void DrawStar(float middle, float head, float feet, float floor)
    {
        Graphics g = _content.Graphics;
        Model3D body = _monsters[_monster][0];
        float unit = _stage.UnitsPerPixel(ShowDepth), size = (feet - head) * g.StartSize * unit / body.Height, time = Held;
        var at = new Vector2(middle, feet);
        Matrix4x4 world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(-0.3f);
        world.Translation = _stage.OnScreen(at, _stage.FocusDepth - ShowDepth);
        _stage.Add(body, world, [new Play(body.Clip("stance"), time, 1), new Play(body.Clips.GetValueOrDefault("always"), time, 1, true)], Look.Plain);
        // One lamp of its own colour from below on the dark side, and one of the light behind it on the other.
        float side = _theme.StartAngle < 180 ? -1 : 1, tall = body.Height * size;
        Vector3 chest = world.Translation + new Vector3(0, tall * 0.55f, 0);
        _stage.Lamp(chest + new Vector3(side * tall * 0.75f, -tall * 0.35f, tall * 0.35f), tall * 1.15f, Auras[_monster], 1.1f);
        _stage.Lamp(chest + new Vector3(-side * tall * 0.7f, tall * 0.5f, -tall * 0.3f), tall * 1.1f, Shade(_theme.StartRays), 1.1f);
        _theme = _theme with { SunAngle = _theme.StartAngle, SunHeight = _theme.StartHeight, AmbientPower = _theme.AmbientPower * 1.2f };
        _stage.Spot = new Spotlight(new(middle, head + (feet - head) * 0.38f), ShowDepth + tall * 1.2f, g.StartBlur, g.StartDim, g.StartRays, Shade(_theme.StartRays), floor);
    }

    private void DrawTitle()
    {
        DrawVista(MenuMap, low: true);
        if (Element > 0)
        {
            string[] c = Powers[Element - 1];
            _theme = _theme with { StartRays = c[0], LogoTop = c[1], LogoBottom = c[2], LogoSide = c[3], Panel = c[4], Border = c[5], Sun = c[6], Sky = "#b0b0d8", Ground = "#605878" };
        }
        Ui.Dress(_theme);
        // Wide: name and monster on the left, the buttons in a column on the right. Tall: one under the other.
        bool wide = _view.Wide;
        int h = _view.Height, side = wide ? Math.Clamp(_view.Width * 2 / 5, 136, 160) : 0, left = _view.Width - side;
        float name = wide ? Math.Min(left - 12, h * 0.42f * LogoShape) : _view.Width - 8, top = wide ? 5 : 30, under = top + name / LogoShape;
        const int block = 28 + 3 * 26, margin = 12;
        int x = wide ? left : 14, w = wide ? side - 12 : _view.Width - 28, half = (w - 4) / 2, y = h - block - margin;
        DrawStar(left / 2f, under - (wide ? 6 : 2), wide ? h * 1.27f : y + 40, wide ? h * 0.25f : h - y + 20);
        DrawLogo((left - name) / 2, top, name);

        FullscreenButton(_view.Width - (wide ? 12 : 8), 5, 20, true);
        string chips = $"{_content.Text("chips")} {_profile.Chips}";
        int plate = GameFont.Width(chips) + 10, chipsY = wide ? y - 20 : 5;
        Plate(wide ? x + (w - plate) / 2 : 8, chipsY, plate, wide ? 15 : 20);
        _font.Draw(chips, wide ? x + (w - plate) / 2 + 5 : 13, chipsY + (wide ? 2 : 5), Ui.Gold);

        if (_ui.Button(x, y, w, 28, _content.Text("play"), Ui.Gold)) { Play("tap"); _scene = Scene.Select; }
        if (_ui.Button(x, y + 32, w, 22, _content.Text("online"), Ui.Bright)) { Play("tap"); _scene = Scene.Online; }
        if (_ui.Button(x, y + 58, half, 22, _content.Text("shop"))) { Play("tap"); _scene = Scene.Shop; }
        if (_ui.Button(x + 4 + half, y + 58, half, 22, _content.Text("missions"))) { Play("tap"); _page = 0; _scene = Scene.Missions; }
        if (_ui.Button(x, y + 84, half, 22, _content.Text("options"))) { Play("tap"); _scene = Scene.Options; }
        if (_ui.Button(x + 4 + half, y + 84, half, 22, _content.Text("tune"))) { Play("tap"); OpenTune(Scene.Title); }
    }
}
