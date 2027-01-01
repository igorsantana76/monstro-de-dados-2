using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// Menus, pause, result and the decision cards.
public sealed partial class GameApp
{
    private static readonly Color[] RarityColors =
        [new(150, 160, 200, 255), new(120, 220, 120, 255), new(90, 180, 255, 255), new(200, 130, 255, 255), new(255, 216, 80, 255)];

    /// <summary>The view behind the menus, veiled where there is a lot to read.</summary>
    private void Backdrop(byte dark = 110, int? map = null)
    {
        // Options opened from a run keep it in sight.
        if (MenuOverRun && _sim is { } sim) DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        else DrawVista(map ?? MenuMap);
        Ui.Dress(_theme);
        if (dark > 0) Raylib.DrawRectangle(0, 0, _view.Width, _view.Height, Ui.Panel with { A = dark });
    }

    /// <summary>A box behind words that would otherwise lie on the view.</summary>
    private static void Plate(int x, int y, int w, int h) => Raylib.DrawRectangle(x, y, w, h, Ui.Panel with { A = 190 });

    /// <summary>A heading on its own plate.</summary>
    private void Heading(string text, int middle, int y, Color? color = null)
    {
        int w = GameFont.Width(text);
        Plate(middle - w / 2 - 6, y - 3, w + 12, 15);
        _font.Center(text, middle, y, color ?? Ui.Gold);
    }

    /// <summary>A monster standing at a place of the screen, in front of the backdrop.</summary>
    private void Show(Model3D body, Vector2 feet, float size, string action, float yaw = 0, bool lit = true)
    {
        Matrix4x4 world = Matrix4x4.CreateScale(size * 1.3f * _stage.UnitsPerPixel(ShowDepth)) * Matrix4x4.CreateRotationY(yaw);
        world.Translation = _stage.OnScreen(feet, _stage.FocusDepth - ShowDepth);
        float time = Held;
        _stage.Add(body, world, [new Play(body.Clip(action), time, 1), new Play(body.Clips.GetValueOrDefault("always"), time, 1, true)],
            new Look(lit ? Color.White : new Color(70, 74, 110, 255)));
    }

    /// <summary>Lists take one column, or two in a wide window.</summary>
    private int Columns => _view.Wide ? 2 : 1;
    /// <summary>Ajustes, for who works on the game, is not on a sheet: it needs the whole window.</summary>
    private bool Workshop => _scene is Scene.Tune or Scene.Sets or Scene.Tools;
    private int ColumnWidth => Workshop ? (_view.Width - 8 - 4 * Columns) / Columns : (_sheet.Width - 6 * (Columns - 1)) / Columns;
    private int ColumnX(int column) => Workshop ? 6 + column * (ColumnWidth + 4) : _sheet.Left + column * (ColumnWidth + 6);

    /// <summary>The sheet of a menu with its title and, out of a run, the money.</summary>
    private Sheet Header(string title)
    {
        Backdrop(0);
        return OpenSheet(_content.Text(title), note: MenuOverRun ? "" : $"${_profile.Gold}");
    }

    private bool BackButton()
    {
        if (!FootBack()) return false;
        Play("back");
        _scene = Scene.Title;
        _confirmReset = false;
        return true;
    }

    /// <summary>The way in and out of the full screen, which never turns on by itself. Hidden where the host has none.</summary>
    private void FullscreenButton(int right, int y, int height, bool named, int square = 22)
    {
        if (!_platform.HasFullscreen) return;
        bool on = _platform.Fullscreen;
        string label = named ? _content.Text(on ? "fullscreenLeave" : "fullscreen") : "";
        int width = named ? GameFont.Width(label) + 26 : square, x = right - width;
        if (_ui.Button(x, y, width, height, "")) { PlaySwitch(!on); _platform.Fullscreen = !on; }
        if (named) _font.Draw(label, x + 18, y + (height - 10) / 2, Ui.Bright);
        // Four corners, pointing out to enter and in to leave.
        int left = x + (named ? 5 : (width - 10) / 2), top = y + (height - 10) / 2;
        foreach (int cx in new[] { 0, 1 })
            foreach (int cy in new[] { 0, 1 })
            {
                bool farX = on ? cx == 0 : cx == 1, farY = on ? cy == 0 : cy == 1;
                int px = left + cx * 6, py = top + cy * 6;
                Raylib.DrawRectangle(px, farY ? py + 3 : py, 4, 1, Ui.Bright);
                Raylib.DrawRectangle(farX ? px + 3 : px, py, 1, 4, Ui.Bright);
            }
    }

    private void DrawSelect()
    {
        Backdrop(0);
        // Wide: the chosen monster on the left, everything to read and touch on the right. Tall: one under the other.
        Sheet s = Measure();
        bool wide = _view.Wide;
        int count = _content.Monsters.Length, from = wide ? s.Left + s.Width * 2 / 5 + 12 : s.Left, w = s.Right - from, step = (w + 2) / count, cell = step - 2;
        const int cellH = 34;
        _monster = Math.Min(_monster, count - 1);
        int factsH = Math.Clamp(s.Height - cellH - 74, 92, 116), window = wide ? s.Top : s.Top + cellH + 4;
        var stand = new Rectangle(s.Left, window, wide ? from - 12 - s.Left : s.Width, (wide ? s.Bottom : s.Bottom - factsH) - window);
        Span<Rectangle> open = stackalloc Rectangle[count + 1];
        for (int i = 0; i < count; i++) open[i] = new Rectangle(from + i * step, s.Top, cell, cellH);
        open[count] = stand;
        OpenSheet(_content.Text("choose"), windows: open);

        int turn = _ui.Tabs(open[0], open[count - 1]);
        if (turn != 0) { _monster = (_monster + turn + count) % count; PlayChoice(_monster); }
        for (int i = 0; i < count; i++)
        {
            bool own = _profile.MonsterOpen(_content, _content.Monsters[i]);
            int x = from + i * step;
            Raylib.DrawRectangle(x, s.Top, cell, cellH, SlotFill with { A = (byte)(i == _monster ? 40 : 110) });
            Raylib.DrawRectangleLines(x, s.Top, cell, cellH, i == _monster ? Ui.Gold : Dim);
            ShowHero(i, new(x + cell / 2f, s.Top + cellH - 5), MathF.Min(0.95f, 23 / _monsters[i][0].Height), i == _monster ? "walk" : "idle", 0.3f, own);
            if (!own)
            {
                Padlock(x + cell / 2f, s.Top + 4);
            }
            if (_ui.Hit(x, s.Top, cell, cellH)) { PlayChoice(i); _monster = i; }
        }
        Raylib.DrawRectangleLinesEx(stand, 1, PauseLine);
        int floor = (int)(stand.Y + stand.Height) - (wide ? 22 : 16);
        Vector3 pedestal = _stage.OnFloor(new(stand.X + stand.Width / 2, floor));
        float unit = _stage.UnitsPerPixel(_stage.Depth(pedestal)), big = MathF.Min(3, MathF.Min(stand.Height - 30, stand.Width) / 34f) * 1.3f * unit;
        Dressed hero = Dress(_monster, 0, WornBy(_monster));
        Model3D star = hero.Body;
        Add(hero, Matrix4x4.CreateScale(big) * Matrix4x4.CreateRotationY(MathF.Sin((float)_now * 0.7f) * 0.7f) * Matrix4x4.CreateTranslation(pedestal),
            [new Play(star.Clip("idle"), Held, 1), new Play(star.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
        pedestal.Y = 0.6f;
        unit *= MathF.Min(1.2f, stand.Width / 80);
        _stage.Disc(pedestal, 30 * unit, Auras[_monster % Auras.Length], 0.5f);
        _stage.Ring(pedestal, 33 * unit, Auras[_monster % Auras.Length], 1.6f * unit, (float)_now * 0.6f);
        _stage.Lamp(pedestal + new Vector3(-24, 40, 40) * unit, 130 * unit, Auras[_monster % Auras.Length], 0.5f);

        MonsterDef chosen = _content.Monsters[_monster];
        bool available = _profile.MonsterOpen(_content, chosen);
        int y = wide ? s.Top + cellH + 5 : s.Bottom - factsH + 5;
        _font.Draw(chosen.Name, from, y, available ? Ui.Gold : Ui.Soft);
        string about = available ? chosen.Text
            : _content.Text("heroShut", chosen.Name).Replace("{1}", $"{Math.Max(1, _profile.NextCost(_content) - _profile.ComicXp.GetValueOrDefault(chosen.Id))}");
        y = Explain(about, from, y + 12, w, Ui.Bright, y + 12 + 4 * SmallLine);
        PowerDef? power = _content.Powers.FirstOrDefault(p => p.Id == chosen.Power);
        UltDef? ult = _content.Ults.FirstOrDefault(u => u.Id == chosen.Id);
        // Each thing it carries: the icon, what kind it is, its name and what it does.
        void Carries(string icon, string kind, string name, string text, Color color)
        {
            if (y + SlotSize + 3 > s.Bottom) return;
            Divide(from, y + 1, w);
            y += 4;
            IconSlot(icon, from, y, available ? color : Dim, available ? null : Dim);
            int x = from + SlotSize + 5, room = s.Right - x;
            _smallFont.Draw(SmallClip($"{kind}: {name}", room), x, y, available ? color : Ui.Soft);
            Explain(text, x, y + SmallLine, room, Ui.Bright, Math.Min(s.Bottom + 1, y + SlotSize + 1));
            y += SlotSize + 1;
        }
        if (power is not null) Carries("power_" + chosen.Power, _content.Text("kindPower"), power.Name, power.Text, Ui.Gold);
        if (!string.IsNullOrEmpty(chosen.Passive.Name)) Carries("stat_" + chosen.Passive.Stat, _content.Text("kindPassive"), chosen.Passive.Name, chosen.Passive.Text, Ui.Bright);
        if (ult is not null) Carries("ult_" + ult.Id, _content.Text("ultName"), ult.Name, ult.Text, Ui.Bright);

        if (!available)
        {
            // How far it is, and the way to get there.
            int xp = _profile.ComicXp.GetValueOrDefault(chosen.Id);
            XpBar((int)stand.X + 5, (int)(stand.Y + stand.Height) - 16, (int)stand.Width - 10, 11, xp, xp, _profile.NextCost(_content));
            if (FootGo(_content.Text("seeComic"), Ui.Bright)) { OpenComic(chosen.Id, Scene.Select); return; }
        }
        else
        {
            // What it wears is changed from here too.
            string looks = _content.Text("looks");
            int looksW = GameFont.Width(looks) + 14;
            if (_ui.Button((int)(stand.X + stand.Width) - looksW - 3, (int)stand.Y + 3, looksW, 18, looks)) { OpenCollection(Scene.Select, null); (_collectionTab, _dressing) = (1, chosen.Id); return; }
            if (FootGo(_content.Text("map") + " >>", Ui.Gold)) { Play("tap"); _scene = Scene.MapSelect; }
        }
        BackButton();
    }

    private void DrawMapSelect()
    {
        if (_buildPage) { Backdrop(0, _map); DrawBuildPage(null, 0); return; }
        _map = Math.Clamp(_map, 0, _content.Maps.Length - 1);
        if (!_profile.MapOpen(_content, _map)) _map = 0;
        Backdrop(0, _map);
        // Wide: maps on the left, difficulty and what to do on the right.
        Sheet s = OpenSheet(_content.Text("choose_map"));
        bool wide = _view.Wide;
        int w = wide ? (s.Width - 12) / 2 : s.Width, from = wide ? s.Right - w : s.Left, y = s.Top;
        int pitch = wide ? Math.Clamp(s.Height / _content.Maps.Length, 32, 38) : 34, high = pitch - 3;
        if (wide) Divide(s.Middle, s.Top, s.Height, upright: true);
        for (int i = 0; i < _content.Maps.Length; i++, y += pitch)
        {
            MapDef map = _content.Maps[i];
            bool open = _profile.MapOpen(_content, i);
            Ui.Box(s.Left, y, w, high, i == _map ? Ui.Panel : SlotFill with { A = 120 }, i == _map ? Ui.Gold : open ? Ui.Border : Dim);
            Icon("map_" + map.Id, s.Left + 4, y + (high - IconSize) / 2, open ? null : Dim);
            _font.Draw(map.Name, s.Left + 33, y + high / 2 - 11, open ? Ui.Bright : Ui.Soft);
            _smallFont.Draw(open ? map.ObjectiveName : _content.Text("locked"), s.Left + 33, y + high / 2 + 3, Ui.Soft);
            // One mark per difficulty beaten.
            for (int d = 0; d < 3; d++) Ui.Box(s.Left + w - 28 + d * 8, y + high / 2 + 3, 6, 6, _profile.IsCleared(map.Id, d) ? Ui.Gold : SlotFill, _profile.IsCleared(map.Id, d) ? Ui.Gold : Dim);
            if (_ui.Hit(s.Left, y, w, high))
            {
                if (open) { PlayChoice(i); _map = i; }
                else Play("deny");
            }
        }

        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        if (wide) y = s.Top; else { Divide(s.Left, y, s.Width); y += 4; }
        const int tab = 40;
        int third = (w - 4) / 3;
        if (_ui.Tabs(new Rectangle(from, y, third, tab), new Rectangle(from + w - third, y, third, tab)) is var turn && turn != 0)
        {
            int next = _difficulty;
            do next = (next + turn + 3) % 3; while (!_profile.DifficultyOpen(_content, _map, next));
            if (next == _difficulty) Play("deny"); else PlayChoice(next * 2);
            _difficulty = next;
        }
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            int x = d == 2 ? from + w - third : from + d * (third + 2);
            string name = open ? _content.Difficulties[d].Name : "-";
            Ui.Box(x, y, third, tab, d == _difficulty ? Ui.Panel : SlotFill with { A = 120 }, d == _difficulty ? Ui.Gold : open ? Ui.Border : Dim);
            Icon("difficulty_" + _content.Difficulties[d].Id, x + (third - IconSize) / 2, y + 2, open ? null : Dim);
            _font.CenterWithin(name, x + third / 2, y + 28, third - 4, open ? Ui.Bright : Ui.Soft);
            if (!_ui.Hit(x, y, third, tab, name)) continue;
            if (open) { PlayChoice(d * 2); _difficulty = d; }
            else Play("deny");
        }
        y += tab + 4;

        // Alone, the build has the middle of the foot lying down, and a row of its own standing up.
        int low = s.Bottom - (wide ? 0 : 23), build = s.Left + FootBackWidth + 4;
        if (wide) DrawSoloBuild(build, s.Foot, s.Right - FootThird - 4 - build, FootHeight);
        else DrawSoloBuild(s.Left, low + 2, s.Width, 20);
        // Choosing the map's seed is for testing; the game everybody plays draws one for each run (asked for by Igor).
        if (_platform.DevTools)
        {
            low -= wide ? 16 : 20;
            if (_ui.Button(from, low, w, wide ? 16 : 18, $"{_content.Text("seed")} {_seed}"))
            {
                Play("tap");
                if (_platform.HasText || _input.Device == Device.Pad)
                    AskText(_content.Text("typeSeed"), _seed.ToString(), typed => { if (ulong.TryParse(typed.Trim(), out ulong s)) _seed = s % 1_000_000; });
                else NewSeed();
            }
            low -= 2;
        }

        DifficultyDef chosen = _content.Difficulties[_difficulty];
        int shift = chosen.Objective != 0 ? SlotSize + 5 : 0, start = y;
        if (shift > 0) IconSlot("objective_" + _content.Maps[_map].Objective, from, y, Ui.Gold);
        // What to do comes first, for who never played.
        _smallFont.Draw(_content.Text("objective"), from + shift, y, Ui.Soft);
        y = Explain(GoalBefore(_map, _difficulty), from + shift, y + SmallLine, w - shift, Ui.Gold, low);
        if (chosen.Objective != 0) y = Explain($"{_content.Text("alsoNeeds")}: {_content.Maps[_map].ObjectiveName}", from + shift, y, w - shift, Ui.Gold, low);
        y = Math.Max(y, start + (shift > 0 ? SlotSize : 0)) + 2;
        if (y + SmallLine <= low) Divide(from, y, w);
        y = Explain(chosen.Text, from, y + 3, w, Ui.Bright, low);
        if (chosen.Objective == 0 && _content.Maps.Length > _map + 1 && !_profile.MapOpen(_content, _map + 1)) Explain(_content.Text("unlockDiff"), from, y, w, Ui.Soft, low);

        if (FootGo(_content.Text("play"), Ui.Gold, whole: false)) { Play("start"); StartRun(); }
        if (FootBack()) { Play("back"); _scene = Scene.Select; }
    }

    private bool _shopOpened;

    /// <summary>How many powers or improvements a run of this person may carry.</summary>
    private int SlotsOwned(string shopId)
    {
        RunRules rules = _profile.Rules(_content);
        return shopId == "slot_power" ? _content.Balance.PowerSlots + rules.ExtraPowerSlots : _content.Balance.ProtocolSlots + rules.ExtraProtocolSlots;
    }

    private void DrawShop()
    {
        // Each visit starts from the middle of the list.
        if (_shopOpened) { _shopOpened = false; _ui.Relight(); }
        Header("shop");
        int columns = Columns, each = ColumnWidth, rows = (_content.Shop.Length + columns - 1) / columns, i = 0;
        Sheet s = _sheet;
        int row = Math.Clamp(s.Height / rows, 26, _view.Wide ? 38 : 40);
        foreach (ShopDef item in _content.Shop)
        {
            int owned = _profile.Owned(item.Id);
            bool full = owned >= item.Costs.Length, locked = !full && !_profile.CanSell(item, _content);
            bool affordable = !full && !locked && _profile.Gold >= item.Costs[owned];
            int x = ColumnX(i % columns), y = s.Top + i / columns * row;
            i++;
            Ui.Box(x, y, each, row - 2, affordable ? Ui.Panel : SlotFill with { A = 120 }, affordable ? Ui.Gold : Dim);
            Icon("shop_" + item.Id, x + 3, y + (row - 2 - IconSize) / 2, affordable || owned > 0 ? null : Dim);
            _font.Draw(item.Name, x + 31, y + 2, Ui.Bright);
            if (locked)
            {
                string reason;
                if (item.Id is "slot_power" or "slot_protocol")
                    reason = _content.Text("slotNeedsPanels", Comics.SlotPanels(_content, item.Id)).Replace("{1}", $"{SlotsOwned(item.Id)}");
                else
                {
                    // What is missing, in one short line where the rows are low.
                    (string map, int difficulty) = item.Need;
                    string Say(string key) => _content.Text(key, Array.FindIndex(_content.Maps, m => m.Id == map) + 1).Replace("{1}", _content.Difficulties[difficulty - 1].Name);
                    reason = Say(row >= 30 ? "shopNeeds" : "shopNeedsShort");
                }
                int at = y + 13;
                foreach (string line in SmallWrap(reason, each - 34).Take(2))
                {
                    _smallFont.Draw(line, x + 31, at, Ui.Soft);
                    at += (int)SmallLine;
                }
            }
            else _font.Draw($"{(item.Id is "slot_power" or "slot_protocol" ? _content.Text("slotCount", SlotsOwned(item.Id)) : $"{owned}/{item.Costs.Length}")}  {(full ? _content.Text("max") : $"${item.Costs[owned]}")}", x + 31, y + 13, affordable || full ? Ui.Gold : Ui.Short);
            if (!locked && row >= 32) _smallFont.Draw(SmallClip(item.Text, each - 34), x + 31, y + 23, Ui.Soft);
            if (!_ui.Hit(x, y, each, row - 2, main: i - 1 == (_content.Shop.Length - 1) / 2)) continue;
            bool bought = _profile.Buy(item, _content);
            Play(bought ? "buy" : "deny");
            if (bought) Persist();
        }
        BackButton();
    }

    private void DrawMissions()
    {
        Header("missions");
        int each = ColumnWidth;
        List<string> Lines(MissionDef m) => GameFont.Wrap(m.Name, each - 36);
        int Height(MissionDef m) => Math.Max(SlotSize, Lines(m).Count * 10 + 13);
        foreach ((MissionDef mission, int x, int y) in Paged(_content.Missions, Height, _sheet.Top, _sheet.Bottom))
        {
            bool done = _profile.Missions.Contains(mission.Id);
            var lines = Lines(mission);
            int height = Height(mission);
            Ui.Box(x, y, each, height, done ? Ui.Panel : SlotFill with { A = 120 }, done ? Ui.Gold : Dim);
            Icon("mission_" + mission.Id, x + 3, y + (height - IconSize) / 2, done ? null : new Color(190, 196, 215, 255));
            int line = y + 2;
            foreach (string text in lines) { _font.Draw(text, x + 31, line, Ui.Bright); line += 10; }
            _font.Draw(done ? _content.Text("done") : $"$+{mission.Reward}", x + 31, line, Ui.Gold);
        }
        BackButton();
    }

    private bool _optionsOverRun;

    /// <summary>One of the option screens, opened from a run that waits behind it.</summary>
    private bool MenuOverRun => _optionsOverRun && _scene is (Scene.Options or Scene.Controls or Scene.Keys or Scene.Graphics or Scene.Advanced or Scene.Lens);

    private void OpenOptions(bool overRun) => (_scene, _optionsOverRun) = (Scene.Options, overRun);

    private bool _filled;

    /// <summary>The full screen that the person wants from the start. Browsers only give it in answer to a touch.</summary>
    private void FillAtFirstTouch()
    {
        if (_filled || _input.Tap is null) return;
        _filled = true;
        if (_profile.FullByDefault && _platform.HasFullscreen && !_platform.Fullscreen) _platform.Fullscreen = true;
    }

    private void DrawOptions()
    {
        Header("options");
        // The seed of the run being played, very faint in the top corner (asked for by Igor).
        if (MenuOverRun && _sim is { } run)
        {
            string seed = $"{_content.Text("seed")} {run.Seed}";
            _font.Draw(seed, _view.Width - GameFont.Width(seed) - 4, 2, Ui.Bright with { A = (byte)(255 * Math.Clamp(_content.Graphics.SeedOpacity, 0, 1)) });
        }
        bool hands = MenuOverRun && ByTouch && !LaidDown(HeldWide);
        int quick = MenuOverRun ? hands ? 2 : 1 : 0, first = 5 + quick, second = MenuOverRun ? 2 : _platform.DevTools ? 5 : 4;
        FitRows(_view.Wide ? Math.Max(first, second) : first + second, _view.Wide ? 1 : 2);
        bool Option(string label, Color? border = null) => OptionRow(label, border);
        RowGroup(_content.Text("optionsRun"));
        string State(bool on) => _content.Text(on ? "on" : "off");
        // During a run, what one may want to change in the middle of it comes first (asked for by Igor).
        if (MenuOverRun)
        {
            if (Option($"{_content.Text("view")}: {_content.Text(ViewName(HeldWide))}", Ui.Bright)) { Play("select"); NextView(HeldWide); }
            if (ByTouch && !LaidDown(HeldWide) && Option($"{_content.Text("controls")}: {_content.Text(OneHanded ? "oneHand" : "joystick")}", Ui.Bright))
            {
                Play("select");
                HoldOf(HeldWide).Controls = OneHanded ? ControlsChoice.Stick : ControlsChoice.OneHand;
                _input.Clear();
                ResetChase();
                ResetThumb();
                Persist();
            }
        }
        // Less and more, with the value between them. The effects answer with one of theirs, at the new volume.
        int? Volume(string label, int percent)
        {
            (int x, int y, int w, int h) = NextRow();
            int step = _view.Wide ? 24 : 30;
            bool less = _ui.Button(x, y, step, h, "-", percent > 0 ? Ui.Bright : null), more = _ui.Button(x + w - step, y, step, h, "+", percent < 100 ? Ui.Bright : null);
            Ui.Box(x + step + 2, y, w - 2 * step - 4, h, SlotFill with { A = 120 }, Ui.Border);
            Raylib.DrawRectangle(x + step + 3, y + 1, (w - 2 * step - 6) * percent / 100, h - 2, Ui.Border with { A = 110 });
            _font.CenterIn($"{label}: {percent}%", x + step + 2, y, w - 2 * step - 4, h, percent > 0 ? Ui.Bright : Ui.Soft);
            return less || more ? Math.Clamp(percent + (more ? 1 : -1) * Profile.VolumeStep, 0, 100) : null;
        }
        if (Volume(_content.Text("sound"), _profile.SoundVolume) is { } sounds)
        {
            (_profile.SoundVolume, _audio.SoundLevel) = (sounds, sounds / 100f);
            Persist();
            Play("coin");
            _tapHeard = true;
        }
        if (Volume(_content.Text("music"), _profile.MusicVolume) is { } music)
        {
            (_profile.MusicVolume, _audio.MusicLevel) = (music, music / 100f);
            Persist();
        }
        if (Option($"{_content.Text("numbers")}: {State(!_profile.HideNumbers)}")) { _profile.HideNumbers = !_profile.HideNumbers; PlaySwitch(!_profile.HideNumbers); Persist(); }
        if (Option($"{_content.Text("shake")}: {State(!_profile.NoShake)}")) { _profile.NoShake = !_profile.NoShake; PlaySwitch(!_profile.NoShake); Persist(); }
        if (Option($"{_content.Text("strongEntrance")}: {State(!_profile.SoftEntrance)}")) { _profile.SoftEntrance = !_profile.SoftEntrance; PlaySwitch(!_profile.SoftEntrance); Persist(); }
        RowGroup(_content.Text("optionsMore"), Ui.Bright);
        if (Option(_content.Text("gameplay"), Ui.Bright)) { Play("tap"); OpenControls(); return; }
        if (Option(_content.Text("graphics"), Ui.Bright)) { OpenGraphics(); return; }
        if (MenuOverRun)
        {
            if (FootGo(_content.Text("resume"), Ui.Gold)) { Play("back"); _scene = Scene.Play; _clock.Reset(); return; }
            if (BackButton()) _scene = Scene.Pause;
            return;
        }
        if (Option(_content.Text("save"), Ui.Bright)) { Play("tap"); OpenSave(); return; }
        if (_platform.DevTools && Option(_content.Text("others"), Ui.Bright)) { Play("tap"); _scene = Scene.Others; return; }
        if (Option(_content.Text(_confirmReset ? "resetConfirm" : "reset"), _confirmReset ? Color.Red : null))
        {
            if (!_confirmReset) _confirmReset = true;
            else
            {
                _confirmReset = false;
                var fresh = new Profile();
                (_profile.Comic, _profile.Panels, _profile.ComicXp, _profile.SpareXp, _profile.FirstMiniboss, _profile.FirstWin, _profile.Worn) = ("", [], [], 0, false, false, []);
                (_profile.Opened, _profile.Gold, _profile.GoldEarned, _profile.AccountXp, _profile.AccountVersion, _profile.LegacyUnlocked, _profile.Kills, _profile.Cleared, _profile.Bought, _profile.Missions) =
                    (fresh.Opened, fresh.Gold, fresh.GoldEarned, fresh.AccountXp, fresh.AccountVersion, fresh.LegacyUnlocked, fresh.Kills, fresh.Cleared, fresh.Bought, fresh.Missions);
                _beginLater = false;
                Persist();
            }
        }
        BackButton();
    }

    /// <summary>What only someone working on the game needs, out of the way of everyone else.</summary>
    private void DrawOthers()
    {
        Sheet s = Header("others");
        int w = s.Width, x = s.Left, y = s.Top;
        void Help(string id)
        {
            y = Explain(_content.Text(id), x, y, w) + 4;
            Divide(x, y - 2, w);
            y += 2;
        }
        // The letters of the whole game, each with its own look in the name.
        if (_ui.Button(x, y, w, 22, $"{_content.Text("font")}: {_content.Text("font" + _profile.Font)}", Ui.Gold))
        {
            _profile.Font = (LetterFont)(((int)_profile.Font + 1) % Enum.GetValues<LetterFont>().Length);
            GlyphSheet.Choose(_profile.Font);
            Play("tap");
            Persist();
            return; // what is already laid out has the old measures
        }
        y += 26;
        if (_ui.Button(x, y, w, 22, $"{_content.Text("debug")}: {_content.Text(_debug ? "on" : "off")}"))
        {
            _debug = _profile.TestTools = !_debug;
            PlaySwitch(_debug);
            Persist();
        }
        y += 26;
        Help("debugHelp");
        // Its name takes two lines on a phone.
        var name = GameFont.Wrap(_content.Text("tuneLong"), w - 8);
        int height = name.Count * 11 + 13;
        bool open = _ui.Button(x, y, w, height, "", Ui.Bright);
        for (int i = 0; i < name.Count; i++) _font.Center(name[i], x + w / 2, y + 7 + i * 11, Ui.Bright);
        y += height + 4;
        Help("tuneHelp");
        if (open) { Play("tap"); OpenTune(Scene.Others); return; }
        if (!FootBack()) return;
        Play("back");
        _scene = Scene.Options;
    }

    private void DrawCards(Simulation sim, Decision decision, int local)
    {
        RevealState reveal = RevealOf(local);
        if (decision != reveal.Shown) OpenReveal(sim, decision, local);
        if (RevealingAt(local))
        {
            DrawReveal(sim, decision, local);
            return;
        }
        if (decision.Chest && !decision.PickOne) { DrawChest(sim, decision, local); return; }
        // Tall: stacked. Wide: side by side.
        bool wide = _view.Wide;
        int count = Math.Max(1, decision.Cards.Length), full = Math.Min(_view.Width - 16, wide ? count * 150 : int.MaxValue), left = (_view.Width - full) / 2;
        int width = wide ? (full - (count - 1) * 6) / count : full;
        int beside = wide ? 0 : SlotSize + 2, above = wide ? SlotSize + 2 : 0;
        string? speaker = SpeakerOf(sim, decision);
        int bar = speaker is null ? 18 : SlotSize + 2;
        if (decision != reveal.LitDecision) { reveal.LitDecision = decision; _banningLocal[local] = false; _ui.Relight(); }
        // A controller starts on the offer in the middle, and on the first of the two when they are even.
        int center = (Math.Max(1, decision.Cards.Count(c => c.Kind != CardKind.Leave)) - 1) / 2;
        var cards = new List<(Card Card, List<string> Title, List<string> Text, List<string> Cost, int Height)>();
        foreach (Card card in decision.Cards)
        {
            if (card.Kind == CardKind.Copy)
            {
                // What is won and what is given up, side by side, each with its icon.
                int half = width / 2 - 10;
                var won = GameFont.Wrap(card.Title, half);
                var gone = GameFont.Wrap(card.Cost, half);
                cards.Add((card, won, [], gone, 8 + 2 + SwapHead(half) * 10 + SlotSize + 3 + Math.Max(won.Count, gone.Count) * 10 + 12));
                continue;
            }
            // Tall: the icon beside the words. Wide cards are narrow, so it goes above them.
            var title = GameFont.Wrap(card.Title, width - 12 - beside);
            var text = card.Text.Length == 0 ? [] : GameFont.Wrap(card.Text, width - 12 - beside);
            var cost = card.Cost.Length == 0 ? [] : GameFont.Wrap(card.Cost, width - 12 - beside);
            int extra = (card.Rarity >= 0 || card.Kind is CardKind.NewPower ? 1 : 0) + (card.Price > 0 ? 1 : 0);
            cards.Add((card, title, text, cost, Math.Max(SlotSize + 8, 8 + above + (title.Count + text.Count + cost.Count + extra) * 10)));
        }
        bool tools = decision.LevelUp && (sim.Rules.CanReroll || sim.Rules.CanSkip || sim.Rules.CanBan);
        int tallest = cards.Count == 0 ? 0 : cards.Max(c => c.Height);
        int total = (wide ? tallest + 6 : cards.Sum(c => c.Height + 6)) + (tools ? 26 : 0);
        // Stacked in the lower part of the screen, within reach of one thumb; tall cards move up to stay on it.
        int top = 4 + bar, use = wide ? tallest + (tools ? 32 : 0) : total, y = wide ? Math.Max(38 + bar, (_view.Height - total) / 2 + 20) : Math.Max(34 + bar, _view.Height - total - 30);
        y = Math.Max(top, Math.Min(y, _view.Height - use));
        Ui.Box(left, y - 4 - bar, full, bar, Ui.Panel, Ui.Gold);
        if (speaker is not null) Icon(speaker, left + 4, y - 1 - bar);
        string head = (InCoop ? $"{sim.Player.Index + 1} " : "") + (_banningLocal[local] ? _content.Text("banPick") : decision.Title)
            + (InCoop ? $"  {Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.DecisionSeconds - sim.Player.DecisionAge))}s" : "");
        // Beside whoever speaks there is less room, and a long name takes two lines.
        List<string> heads = speaker is null ? [head] : GameFont.Wrap(head, full - SlotSize - 12);
        for (int i = 0; i < heads.Count; i++)
            _font.Center(heads[i], _view.Width / 2 + (speaker is null ? 0 : 13), y - 4 - bar / 2 - 1 - heads.Count * 5 + i * 10, Ui.Gold);
        // A short guard so a thumb already on the screen does not pick by accident.
        bool armed = _now - _decisionOpenedAt[local] > 0.35;
        for (int i = 0; i < cards.Count; i++)
        {
            (Card card, List<string> title, List<string> text, List<string> cost, int height) = cards[i];
            Color color = card.Rarity >= 0 ? RarityColors[card.Rarity] : card.Kind == CardKind.NewPower ? Ui.Gold : Ui.Border;
            int x = wide ? left + i * (width + 6) : left;
            if (wide) height = tallest;
            Ui.Box(x, y, width, height, Ui.Panel, color);
            bool pays = sim.Player.Bits >= card.Price;
            if (card.Kind == CardKind.Copy) DrawSwap(card, title, cost, x, y, width, height, color, pays);
            else
            {
                IconSlot(IconOf(sim, card), wide ? x + (width - SlotSize) / 2 : x + 4, wide ? y + 4 : y + (height - SlotSize) / 2, color);
                int line = y + 4 + above, words = x + 6 + beside;
                foreach (string t in title) { _font.Draw(t, words, line, Ui.Bright); line += 10; }
                foreach (string t in text) { _font.Draw(t, words, line, card.Kind == CardKind.Npc ? Won : Ui.Soft); line += 10; }
                foreach (string t in cost) { _font.Draw(t, words, line, Lost); line += 10; }
                if (card.Kind is CardKind.NewPower) { _font.Draw(_content.Text("new"), words, line, Ui.Gold); line += 10; }
                else if (card.Rarity >= 0) { _font.Draw(_content.Text("r" + card.Rarity) + LevelOf(sim, card), words, line, color); line += 10; }
                if (card.Price > 0) DrawPrice(card, words, line, pays);
            }
            // The guard holds the choice back, but the light of a controller is already in its place.
            if (_ui.Hit(x, y, width, height, main: i == center) && armed)
            {
                if (!pays && !_banningLocal[local]) { Play("deny"); return; }
                Play(_banningLocal[local] ? "tap" : "pick");
                if (_banningLocal[local]) { _banningLocal[local] = false; Do(sim, CommandKind.Ban, i); }
                else
                {
                    Do(sim, CommandKind.Choose, i);
                }
                return;
            }
            if (!wide) y += height + 6;
        }
        if (!tools) return;
        if (wide) y += tallest + 6;
        int third = (full - 4) / 3;
        if (sim.Rules.CanReroll)
        {
            bool tapped = _ui.Button(left, y, third + 12, 22, "");
            string cost = $"¢{sim.RerollCost}";
            int from = left + (third + 12 - 16 - GameFont.Width(cost)) / 2;
            Icon("shop_reroll", from, y + 5, half: true);
            _font.Draw(cost, from + 16, y + 6, sim.Player.Bits >= sim.RerollCost ? Ui.Token : Ui.Short);
            if (tapped && armed) Do(sim, CommandKind.Reroll);
        }
        if (sim.Rules.CanSkip && _ui.Button(left + third + 14, y, third - 12, 22, _content.Text("skip")) && armed) Do(sim, CommandKind.Skip);
        if (sim.Rules.CanBan && _ui.Button(left + 2 * third + 4, y, third, 22, _content.Text("ban"), _banningLocal[local] ? Color.Red : null) && armed) _banningLocal[local] = !_banningLocal[local];
    }

    private static readonly Color Won = new(150, 240, 150, 255), Lost = new(255, 110, 120, 255);

    /// <summary>What it costs, grey when there is no money for it.</summary>
    private void DrawPrice(Card card, int x, int y, bool pays)
    {
        string buy = _content.Text("buy") + " ";
        _font.Draw(buy, x, y, pays ? Ui.Bright : Ui.Short);
        _font.Draw($"¢{card.Price}", x + GameFont.Width(buy), y, pays ? Ui.Token : Ui.Short);
    }

    /// <summary>Lines that the two titles of a copier take.</summary>
    private int SwapHead(int width) => Math.Max(GameFont.Wrap(_content.Text("copyWin"), width).Count, GameFont.Wrap(_content.Text("copyLose"), width).Count);

    /// <summary>The offer of a copier: what is won on the left, what is given up on the right.</summary>
    private void DrawSwap(Card card, List<string> won, List<string> gone, int x, int y, int width, int height, Color color, bool pays)
    {
        string[] ids = card.Id.Split('|');
        for (int side = 0; side < 2; side++)
        {
            int middle = x + width / 4 + side * width / 2, line = y + 5;
            int row = line;
            foreach (string t in GameFont.Wrap(_content.Text(side == 0 ? "copyWin" : "copyLose"), width / 2 - 10)) { _font.Center(t, middle, row, side == 0 ? Won : Lost); row += 10; }
            IconSlot("module_" + ids[side], middle - SlotSize / 2, line += SwapHead(width / 2 - 10) * 10 + 2, side == 0 ? color : Lost);
            line += SlotSize + 3;
            foreach (string t in side == 0 ? won : gone) { _font.Center(t, middle, line, Ui.Bright); line += 10; }
        }
        DrawPrice(card, x + (width - GameFont.Width($"{_content.Text("buy")} ¢{card.Price}")) / 2, y + height - 14, pays);
    }

    /// <summary>How far the weapon or tome of a card has come, in a word.</summary>
    private string LevelOf(Simulation sim, Card card)
    {
        int level = card.Kind switch
        {
            CardKind.PowerUp => sim.Player.Powers.FirstOrDefault(s => s.Def.Id == card.Id)?.Level ?? 0,
            CardKind.Protocol => sim.Player.Protocols.FirstOrDefault(o => o.Key.Id == card.Id.Split('|')[0]).Value,
            _ => 0,
        };
        return level > 0 ? $" · {_content.Text("level")} {level + 1}" : "";
    }

    private void DrawResult()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        CountXp(sim);
        Backdrop(0, sim.MapIndex);
        Sheet s = Measure();
        bool won = sim.Victorious || sim.Outcome == Outcome.Won, wide = _view.Wide;
        int? nextStep = !InCoop ? NextStep(sim.MapIndex) : null;
        bool showNext = nextStep is not null;
        string titleText = !won && _ending != "" ? _ending : _content.Text(won ? "win" : "lose");
        string goal = sim.ObjectiveRequired ? $"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}" : "";
        if (sim.Beaten.Count > 0 && sim.Difficulty.NextMap != 0) goal = $"{_content.Text("mapsBeaten")} {sim.Beaten.Count}";
        bool opened = _xpOpened.Count > 0, choose = !InCoop && !Counting && _profile.NeedsComic(_content);
        const int cellH = 15, gap = 2, rowH = 15, rowGap = 1;
        // Wide: a window on the left. Tall: over what happened, in the room that the rest leaves. In it, the panels that the run opened, or the hero.
        int stand = wide ? opened ? s.Width * (_xpOpened.Count > 1 ? 56 : 42) / 100 : s.Width * 3 / 10 : s.Width, innerX = wide ? s.Left + stand + 10 : s.Left, innerW = s.Right - innerX;
        bool canSwitch = !InCoop && !_profile.AllComicsDone(_content) && !choose;
        int extraH = canSwitch ? FootHeight + 4 : 0, nextHeight = showNext ? NextStepHeight(nextStep!.Value, innerW) : 0, low = s.Bottom - extraH, nextY = low - nextHeight, maxBottom = (showNext ? nextY - 4 : low) - (choose ? 42 : 0);
        int facts1 = cellH + gap + 2 + (goal != "" ? cellH + gap : 0), fixedH = facts1 + EarnedHeight + 4;
        int standH = wide ? s.Height : opened ? Math.Clamp(maxBottom - s.Top - 4 - fixedH, 60, 190) : Math.Clamp(maxBottom - s.Top - 4 - fixedH - 2 * SectionGap - 3 * rowH, 44, 110);
        var window = new Rectangle(s.Left, s.Top + 8, stand, standH - 8);
        int saidH = opened ? 10 : 0;
        Rectangle[] cells = opened ? OpenedCells(new Rectangle(window.X, window.Y + saidH, window.Width, window.Height - saidH)) : [];
        OpenSheet(titleText, won ? Ui.Gold : _ending != "" ? Danger : Ui.Bright, alpha: opened ? (byte)246 : (byte)232, windows: opened ? [.. cells.Where((_, i) => BodyOf(_xpComic, _xpOpened[_xpOpened.Count - cells.Length + i]) is not null).Select(Inside)] : [window]);
        if (opened)
        {
            _smallFont.Draw(SmallClip(OpenedWords, stand), window.X, window.Y + 1, Ui.Gold);
            DrawOpened(cells);
            if (_scene != Scene.Result) return;
        }
        else
        {
            Raylib.DrawRectangleLinesEx(window, 1, PauseLine);
            ShowHero(KindOf(sim), new(s.Left + stand / 2f, s.Top + standH - 12), MathF.Min(1.9f, (standH - 24) / 46f), won ? "win" : "lose", MathF.Sin((float)_now) * 0.4f, worn: sim.Player.Outfit, form: FormOf(sim));
        }
        string place = SmallClip($"{sim.Area.Name} - {sim.Difficulty.Name} · {_content.Text("seed")} {sim.Seed}", s.Width);
        _smallFont.Draw(place, s.Middle - SmallWidth(place) / 2, s.Top - 1, Ui.Soft);

        // Everything inside the panel as boxed rows, like the pause page. First how the run was, in one line.
        int y = wide ? s.Top + 8 : s.Top + standH + 4;
        string[] facts = [$"{_content.Text("time")} {Clock(sim.TotalTime)}", $"{_content.Text("kills")} {sim.Player.Kills}", $"{_content.Text("levelLabel")} {sim.Player.TotalLevel}"];
        // Each box as wide as its own words ask; where the three do not fit, the clock goes without its name.
        const int air = 10;
        int Wide(string text) => (int)MathF.Ceiling(SmallWidth(text)) + air;
        int Spare() => innerW - 2 * gap - facts.Sum(Wide);
        if (Spare() < 0) facts[0] = Clock(sim.TotalTime);
        for (int i = 0, cx = innerX, spare = Math.Max(0, Spare()); i < facts.Length; i++)
        {
            int cw = i == facts.Length - 1 ? innerX + innerW - cx : Wide(facts[i]) + spare / 3;
            Cell(cx, y, cw, cellH, facts[i], Ui.Bright);
            cx += cw + gap;
        }
        y += cellH + gap;
        if (goal != "" && y + cellH + gap + EarnedHeight + 2 <= maxBottom)
        {
            Cell(innerX, y, innerW, cellH, goal, sim.ObjectiveMet || sim.Beaten.Count > 0 ? Ui.Gold : Ui.Soft);
            y += cellH + gap;
        }
        y += 2;
        // Then the comic: what the run brought it. A touch brings the bar to its end.
        if (y + EarnedHeight <= maxBottom)
        {
            DrawEarned(innerX, y, innerW);
            if (_ui.Hit(innerX, y, innerW, EarnedHeight, _content.Text("comics")))
            {
                if (Counting) PourShown(_xpLeft);
                else if (_xpComic != "") { OpenComic(_xpComic, Scene.Result); return; }
            }
            y += EarnedHeight + 4;
        }
        string listTitle = sim.Coop ? _content.Text("team") : _content.Text("damageBy");
        int rows = Math.Min(sim.Coop ? sim.Players.Length : sim.DamageBy.Count, Math.Max(0, (maxBottom - (y + 9) + 1) / (rowH + rowGap)));

        // Dano por poder ou a equipe, em linhas de 15 pixels.
        if (rows > 0)
        {
            _smallFont.Draw(listTitle, innerX, y, Ui.Soft);
            y += 9;
            if (sim.Coop)
            {
                foreach (PlayerState p in sim.Players)
                {
                    if (rows-- <= 0) break;
                    Ui.Box(innerX, y, innerW, rowH, SlotFill with { A = 120 }, PauseLine);
                    Raylib.DrawRectangle(innerX + 5, y + 5, 5, 5, PlayerColors[p.Index]);
                    string score = $"{p.Kills} {_content.Text("killsShort")}  {(int)p.DamageBy.Values.Sum()}";
                    float scoreW = SmallWidth(score);
                    _smallFont.Draw(score, innerX + innerW - 4 - scoreW, y + 3, Ui.Bright);
                    _smallFont.Draw(SmallClip(Called(p), innerW - 4 - scoreW - 4 - 14), innerX + 14, y + 3, PlayerColors[p.Index % PlayerColors.Length]);
                    y += rowH + rowGap;
                }
            }
            else
            {
                foreach ((string id, float damage) in sim.DamageBy.OrderByDescending(d => d.Value))
                {
                    if (rows-- <= 0) break;
                    string name = id == "ult" ? sim.Ult.Name : _content.Powers.FirstOrDefault(p => p.Id == id)?.Name ?? id;
                    Ui.Box(innerX, y, innerW, rowH, SlotFill with { A = 120 }, PauseLine);
                    Icon(id == "ult" ? "ult_" + sim.Ult.Id : "power_" + id, innerX + 2, y + 1, half: true);
                    string value = $"{(int)damage}";
                    float valueW = SmallWidth(value);
                    _smallFont.Draw(value, innerX + innerW - 4 - valueW, y + 3, Ui.Gold);
                    float nameRoom = innerW - 4 - valueW - 4 - 17;
                    if (nameRoom >= 12) _smallFont.Draw(SmallClip(name, nameRoom), innerX + 17, y + 3, Ui.Bright);
                    y += rowH + rowGap;
                }
            }
        }

        void Cell(int bx, int by, int bw, int bh, string text, Color color)
        {
            Ui.Box(bx, by, bw, bh, SlotFill with { A = 120 }, PauseLine);
            string shown = SmallClip(text, bw - 6);
            _smallFont.Draw(shown, bx + (bw - SmallWidth(shown)) / 2f, by + 3, color);
        }

        if (InCoop)
        {
            // The host takes the group back to the room; the guests follow.
            bool open = _coop!.Stage != CoopStage.Closed && !_coop.Solo, back = open && _coop.CanReturn;
            if (open && FootGo(_content.Text(back ? "backToRoom" : _coop.IsHost ? "waitReady" : "waitHost"), back ? Ui.Gold : null) && back)
            {
                Play("tap");
                _coop.BackToRoom();
                _content = _files.Load();
                _sim = null;
                _coop.DisposeRun();
                _scene = Scene.Room;
                return;
            }
        }
        else if (showNext) NextStepCard(nextStep!.Value, innerX, nextY, innerW);
        if (choose) DrawNextComic(innerX, maxBottom + 2, innerW);
        if (canSwitch)
        {
            // A hero that has just been opened can play at once.
            bool fresh = opened && _xpOpened.Contains(0) && KindOf(_xpComic) != _monster;
            (int left1, int w1) = Part(innerX, innerW, 0, fresh ? 2 : 1, 4);
            (int left2, int w2) = Part(innerX, innerW, 1, 2, 4);
            if (_ui.Button(left1, low + 4, w1, FootHeight, _content.Text("comicTrade")) && DoneCounting()) { OpenComics(Scene.Result); return; }
            if (fresh && _ui.Button(left2, low + 4, w2, FootHeight, _content.Text("playWith", HeroName(_xpComic)), Ui.Gold)) { Play("tap"); _monster = KindOf(_xpComic); _scene = Scene.Select; return; }
        }
        bool alone = !InCoop || _coop!.Stage == CoopStage.Closed || _coop.Solo;
        // The same monster, map and difficulty once more, with what the run has just opened (asked for by Igor).
        if (!InCoop && FootGo(_content.Text("again"), Ui.Gold) && DoneCounting()) { Play("start"); StartRun(); return; }
        if (_ui.Button(s.Left, s.Foot, InCoop && alone ? s.Width : FootBackWidth, FootHeight, _content.Text("menu")) && DoneCounting()) { LeaveRoom(); _scene = Scene.Title; }
    }

    private int NextStepHeight(int map, int width) =>
        Math.Max(24, GameFont.Wrap(_content.Text("nextStep", _content.Difficulties[1].Name).Replace("{1}", _content.Maps[map + 1].Name), width - 12).Count * 10 + 8);

    /// <summary>A map beaten only on the easiest difficulty, whose next one opens the next map (asked for by Igor); null when there is none.</summary>
    private int? NextStep(int map) =>
        map + 1 < _content.Maps.Length && _profile.IsCleared(_content.Maps[map].Id, 0) && !_profile.IsCleared(_content.Maps[map].Id, 1) && !_profile.IsCleared(_content.Maps[map].Id, 2) ? map : null;

    /// <summary>Says how the next map opens, and goes there with the difficulty already marked.</summary>
    private void NextStepCard(int map, int x, int y, int width)
    {
        var lines = GameFont.Wrap(_content.Text("nextStep", _content.Difficulties[1].Name).Replace("{1}", _content.Maps[map + 1].Name), width - 12);
        int height = NextStepHeight(map, width);
        float beat = 0.5f + 0.5f * MathF.Sin((float)_now * 3);
        Ui.Box(x, y, width, height, Mix(Ui.Panel, Ui.Gold, 0.16f + 0.12f * beat) with { A = 240 }, Ui.Gold);
        Raylib.DrawRectangleLinesEx(new Rectangle(x - 1, y - 1, width + 2, height + 2), 1, Ui.Gold with { A = (byte)(90 + 110 * beat) });
        for (int i = 0; i < lines.Count; i++) _font.Center(lines[i], x + width / 2, y + (height - lines.Count * 10) / 2 + 1 + i * 10, Ui.Gold);
        if (!_ui.Hit(x, y, width, height)) return;
        Play("tap");
        LeaveRoom();
        (_map, _difficulty, _scene) = (map, 1, Scene.MapSelect);
    }

    private static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
