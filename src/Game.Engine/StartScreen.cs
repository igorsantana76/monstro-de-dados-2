using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The first screen: one of the monsters, another each time it opens, close and in focus, in front of the newest world, under the name of the game.
// What a new, changed or removed monster or map asks of it: docs/START_SCREEN.md.
public sealed partial class GameApp
{
    /// <summary>How many times wider than tall the name is; tools/SpriteGen says it when it draws it.</summary>
    private const float LogoShape = 1.764f;
    private const float LogoFall = 0.45f, GleamEvery = 6;
    private const string LogoPath = "assets/sprites/logo.png";
    private Texture2D _logo;
    private Shader _logoShader;
    private double _titleSince = -1;
    private int _star = -1; // the monster shown, chosen when the screen opens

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
    private void DrawLogo(StartDef start, float x, float y, float width)
    {
        if (_titleSince < 0) _titleSince = _now;
        float since = (float)(_now - _titleSince), left = 1 - Math.Clamp(since / LogoFall, 0, 1), size = 1 + left * left * 1.6f;
        float flash = since < LogoFall ? 0 : 0.9f * MathF.Exp((LogoFall - since) * 6), gleam = since % GleamEvery / 1.1f * 1.7f - 0.2f;
        float w = width * size, h = width / LogoShape * size;
        void Tone(string name, string hex) { (float r, float g, float b) = ThemeDef.Color(hex); SetLogo(name, new Vector3(r, g, b), ShaderUniformDataType.Vec3); }
        Tone("uTop", start.LogoTop);
        Tone("uBottom", start.LogoBottom);
        Tone("uSide", start.LogoSide);
        SetLogo("uShine", new Vector2(gleam, flash), ShaderUniformDataType.Vec2);
        Raylib.BeginShaderMode(_logoShader);
        Raylib.DrawTexturePro(_logo, new Rectangle(0, 0, _logo.Width, _logo.Height),
            new Rectangle(x + (width - w) / 2, y + (width / LogoShape - h) / 2, w, h), Vector2.Zero, 0, Color.White with { A = (byte)(255 * (1 - left * left)) });
        Raylib.EndShaderMode();
    }

    private void SetLogo<T>(string name, T value, ShaderUniformDataType type) where T : unmanaged =>
        Raylib.SetShaderValue(_logoShader, Raylib.GetShaderLocation(_logoShader, name), value, type);

    /// <summary>The monster of the turn, large, from the thighs up, with the light opening behind it.</summary>
    private void DrawStar(StartDef start, float middle, float head, float feet, float floor)
    {
        Graphics g = _content.Graphics;
        Dressed hero = Dress(_star, 0, WornBy(_star));
        Model3D body = hero.Body;
        float unit = _stage.UnitsPerPixel(ShowDepth), size = (feet - head) * g.StartSize * unit / hero.Height, time = Held;
        var at = new Vector2(middle, feet);
        Matrix4x4 world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(-0.3f);
        world.Translation = _stage.OnScreen(at, _stage.FocusDepth - ShowDepth);
        Add(hero, world, [new Play(body.Clips["stance"], time, 1), new Play(body.Clips.GetValueOrDefault("always"), time, 1, true)], Look.Plain);
        // One lamp of its own colour from below on the dark side, and one of the light behind it on the other.
        float side = start.LightAngle < 180 ? -1 : 1, tall = hero.Height * size;
        Vector3 chest = world.Translation + new Vector3(0, tall * 0.55f, 0);
        _stage.Lamp(chest + new Vector3(side * tall * 0.75f, -tall * 0.35f, tall * 0.35f), tall * 1.15f, Shade(start.Lamp), 1.1f);
        _stage.Lamp(chest + new Vector3(-side * tall * 0.7f, tall * 0.5f, -tall * 0.3f), tall * 1.1f, Shade(start.Rays), 1.1f);
        _theme = _theme with { Sun = start.Light, SunAngle = start.LightAngle, SunHeight = start.LightHeight, AmbientPower = _theme.AmbientPower * 1.2f };
        _stage.Spot = new Spotlight(new(middle, head + (feet - head) * 0.38f), ShowDepth + tall * 1.2f, _quality.Glow != 0 ? g.StartBlur : 0, g.StartDim, g.StartRays, Shade(start.Rays), floor, Array.IndexOf(StartDef.Powers, start.Power), start.World);
    }

    /// <summary>All of them take turns, those still locked too. The turn is saved, so opening the game again also brings another.</summary>
    private void ChooseStar()
    {
        int count = _content.Monsters.Length;
        _star = Math.Max(0, _profile.NextStar) % count;
        _profile.NextStar = (_star + 1) % count;
        Persist();
    }

    private void DrawTitle()
    {
        // The first thing of all is who starts; going back from there shows the title, for who brings a save from another device.
        if (_profile.NeedsHero && !_beginLater) { AskHero(); DrawBegin(); return; }
        if (_star < 0 || _star >= _content.Monsters.Length) ChooseStar();
        StartDef start = _content.Starts.First(s => s.Id == _content.Monsters[_star].Id);
        DrawVista(MenuMap, low: true, bare: start.Power != "none");
        _theme = _theme with { Panel = start.Panel, Border = start.Border };
        Ui.Dress(_theme);
        // Wide: name and monster on the left, the buttons in a column on the right. Tall: one under the other.
        bool wide = _view.Wide;
        int h = _view.Height, side = wide ? Math.Clamp(_view.Width * 2 / 5, 136, 160) : 0, left = _view.Width - side;
        float name = wide ? Math.Min(left - 12, h * 0.37f * LogoShape) : _view.Width - 8, top = wide ? 5 : 30, under = top + name / LogoShape;
        bool low = h < 240;
        int block = low ? 24 + 4 * 23 : 28 + 4 * 26;
        const int margin = 18;
        int x = wide ? left - 6 : 14, w = wide ? side - 12 : _view.Width - 28, half = (w - 4) / 2, y = h - block - margin;
        DrawStar(start, left / 2f, under - (wide ? 6 : 2), wide ? h * 1.27f : y + 40, wide ? h * 0.25f : h - y + 20);
        DrawLogo(start, (left - name) / 2, top, name);

        FullscreenButton(_view.Width - (wide ? 12 : 8), 5, 20, true);
        // The buttons are on a sheet like that of the pause, with the money on top.
        FitSmall();
        int chipsY = y - 24;
        Ui.Box(x - 6, chipsY - 6, w + 12, h - 12 - (chipsY - 6), Ui.Panel, Ui.Border);
        // The comic that gets the XP on top: how far it is and what comes next. A touch opens it.
        string coins = $"${_profile.Gold}", active = _profile.Comic;
        bool choose = _profile.NeedsComic(_content), all = _profile.AllComicsDone(_content);
        string line = all ? _content.Text("comicsAll") : choose ? _content.Text("comicChoose") : active == "" ? _content.Text("comics")
            : $"{ComicName(active)}: {_content.Text("panelsOf", _profile.PanelsOf(active)).Replace("{1}", $"{Comics.Of(_content, active).Panels.Length}")}";
        _smallFont.Draw(SmallClip(line, w - SmallWidth(coins) - 4), x, chipsY - 2, Ui.Gold);
        _smallFont.Draw(coins, x + w - SmallWidth(coins), chipsY - 2, Ui.Gold);
        if (all || choose || active == "") _smallFont.Draw(SmallClip(choose ? _content.Text("comicsSpare", _profile.SpareXp) : _content.Text("seeComics"), w), x, chipsY + 9, Ui.Soft);
        else
        {
            int have = _profile.ComicXp.GetValueOrDefault(active);
            XpBar(x, chipsY + 7, w - 20, 11, have, have, _profile.NextCost(_content));
            Icon(Told(Comics.Panel(_content, active, _profile.PanelsOf(active))[0]).Icon, x + w - 17, chipsY + 5, size: 16);
        }
        if (_ui.Hit(x, chipsY - 3, w, 24, line)) { if (active != "" && !choose && !all) OpenComic(active, Scene.Title); else OpenComics(Scene.Title); return; }

        // Every row below the first is as high as a finger asks, or lower where the window is.
        int tall = low ? 19 : 22, row = tall + 4, first = low ? 24 : 28, under1 = y + first + 4;
        if (_ui.Button(x, y, w, first, _content.Text("play"), Ui.Gold)) { Play("tap"); if (!AskHero()) _scene = Scene.Select; }
        if (_ui.Button(x, under1, w, tall, _content.Text("online"), Ui.Bright)) { Play("tap"); if (!AskHero()) _scene = Scene.Online; }
        if (_ui.Button(x, under1 + row, half, tall, _content.Text("comics"))) OpenComics(Scene.Title);
        if (_ui.Button(x + 4 + half, under1 + row, half, tall, _content.Text("collection"))) OpenCollection(Scene.Title);
        if (_ui.Button(x, under1 + 2 * row, half, tall, _content.Text("shop"))) { Play("tap"); (_scene, _shopOpened) = (Scene.Shop, true); }
        if (_ui.Button(x + 4 + half, under1 + 2 * row, half, tall, _content.Text("missions"))) { Play("tap"); _page = 0; _scene = Scene.Missions; }
        // The newest map that still waits to be beaten on the second difficulty.
        if (Enumerable.Range(0, _content.Maps.Length).Reverse().Select(NextStep).FirstOrDefault(m => m is not null) is { } step)
        {
            // On its side the sheet reaches the button of the full screen: the card goes under the monster.
            if (wide) NextStepCard(step, 12, h - 12 - NextStepHeight(step, left - 24), left - 24);
            else NextStepCard(step, x - 6, chipsY - 40, w + 12);
        }
        bool closes = _platform.CanQuit;
        if (closes && _ui.Button(x + 4 + half, under1 + 3 * row, half, tall, _content.Text("quitGame"))) { Play("back"); Persist(); _platform.Quit(); }
        if (_ui.Button(x, under1 + 3 * row, closes ? half : w, tall, _content.Text("options"))) { Play("tap"); OpenOptions(overRun: false); }
    }
}
