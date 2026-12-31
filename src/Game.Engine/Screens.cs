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
    private int ColumnWidth => (_view.Width - 8 - 4 * Columns) / Columns;
    private int ColumnX(int column) => 6 + column * (ColumnWidth + 4);

    private void Header(string title)
    {
        Backdrop();
        Heading(_content.Text(title), _view.Width / 2, 14);
        if (!MenuOverRun) _font.Draw($"{_content.Text("gold")} ${_profile.Gold}", 8, 28, Ui.Gold);
    }

    private bool BackButton()
    {
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return false;
        Play("back");
        _scene = Scene.Title;
        _confirmReset = false;
        return true;
    }

    /// <summary>The way in and out of the full screen, which never turns on by itself. Hidden where the host has none.</summary>
    private void FullscreenButton(int right, int y, int height, bool named)
    {
        if (!_platform.HasFullscreen) return;
        bool on = _platform.Fullscreen;
        string label = named ? _content.Text(on ? "fullscreenLeave" : "fullscreen") : "";
        int width = named ? GameFont.Width(label) + 26 : 22, x = right - width;
        if (_ui.Button(x, y, width, height, "")) { PlaySwitch(!on); _platform.Fullscreen = !on; }
        if (named) _font.Draw(label, x + 18, y + (height - 10) / 2, Ui.Bright);
        // Four corners, pointing out to enter and in to leave.
        int left = x + (named ? 5 : 6), top = y + (height - 10) / 2;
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
        // Wide: the chosen monster on the left, everything to read and touch on the right.
        bool wide = _view.Wide;
        int from = wide ? _view.Width - Math.Max(170, _view.Width / 2) : 0, w = _view.Width - from, mid = from + w / 2;
        Heading(_content.Text("choose"), mid, 7);
        _monster = Math.Min(_monster, _content.Monsters.Length - 1);
        int cell = (w - 8) / _content.Monsters.Length;
        int turn = _ui.Tabs(new Rectangle(from + 4, 22, cell - 2, 36), new Rectangle(from + 4 + (_content.Monsters.Length - 1) * cell, 22, cell - 2, 36));
        if (turn != 0) { _monster = (_monster + turn + _content.Monsters.Length) % _content.Monsters.Length; PlayChoice(_monster); }
        for (int i = 0; i < _content.Monsters.Length; i++)
        {
            bool open = _profile.MonsterOpen(_content, _content.Monsters[i]);
            int x = from + 4 + i * cell;
            // An open frame, so the body behind it shows.
            Raylib.DrawRectangle(x, 22, cell - 2, 36, Ui.Panel with { A = 60 });
            Raylib.DrawRectangleLines(x, 22, cell - 2, 36, i == _monster ? Ui.Gold : Ui.Border);
            Show(_monsters[i][0], new(x + cell / 2f - 1, 53), MathF.Min(0.95f, 23 / _monsters[i][0].Height), i == _monster ? "walk" : "idle", 0.3f, open);
            if (_ui.Hit(x, 22, cell - 2, 36)) { PlayChoice(i); _monster = i; }
        }
        int floor = wide ? _view.Height - 44 : Math.Max(150, _view.Height - 172);
        Vector3 pedestal = _stage.OnFloor(new(wide ? from / 2 + 4 : mid, floor));
        float unit = _stage.UnitsPerPixel(_stage.Depth(pedestal)), big = MathF.Min(3, (floor - (wide ? 50 : 70)) / 32f) * 1.3f * unit;
        Model3D star = _monsters[_monster][0];
        _stage.Add(star, Matrix4x4.CreateScale(big) * Matrix4x4.CreateRotationY(MathF.Sin((float)_now * 0.7f) * 0.7f) * Matrix4x4.CreateTranslation(pedestal),
            [new Play(star.Clip("idle"), Held, 1), new Play(star.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
        pedestal.Y = 0.6f;
        unit *= 1.2f;
        _stage.Disc(pedestal, 30 * unit, Auras[_monster % Auras.Length], 0.5f);
        _stage.Ring(pedestal, 33 * unit, Auras[_monster % Auras.Length], 1.6f * unit, (float)_now * 0.6f);
        _stage.Lamp(pedestal + new Vector3(-24, 40, 40) * unit, 130 * unit, Auras[_monster % Auras.Length], 0.5f);

        MonsterDef chosen = _content.Monsters[_monster];
        bool available = _profile.MonsterOpen(_content, chosen);
        UltDef? ult = _content.Ults.FirstOrDefault(u => u.Id == chosen.Id);
        int y = wide ? 64 : floor + 16, lines = 5;
        Plate(from + 4, y - 4, w - 8, _view.Height - 32 - y);
        // The face and the weapon on the left, then the special attack under them.
        int text = from + 12 + SlotSize, room = w - 20 - SlotSize, start = y;
        IconSlot($"body_{chosen.Id}_0", from + 7, y - 1, available ? Ui.Gold : null, available ? null : Dim);
        IconSlot("power_" + chosen.Power, from + 7, y + SlotSize, null, available ? null : Dim);
        _font.Draw(chosen.Name, text, y, available ? Ui.Gold : Ui.Soft);
        y += 12;
        string about = available ? chosen.Text
            : _content.Text("unlockMonster") + " " + _content.Missions.FirstOrDefault(x => x.Id == chosen.Unlock)?.Name;
        foreach (string line in GameFont.Wrap(about, room).Take(lines)) { _font.Draw(line, text, y, Ui.Bright); y += 10; }
        y = Math.Max(y + 3, start + 2 * SlotSize + 3);
        if (ult is not null)
        {
            IconSlot("ult_" + ult.Id, from + 7, y - 1, null, available ? null : Dim);
            foreach (string line in GameFont.Wrap($"{_content.Text("ultName")}: {ult.Name}. {ult.Text}", room).Take(4)) { _font.Draw(line, text, y, Ui.Gold); y += 10; }
        }

        if (_ui.Button(from + (wide ? 8 : 64), _view.Height - 28, w - (wide ? 16 : 72), 24, _content.Text("map") + " >>", available ? Ui.Gold : null))
        {
            Play(available ? "tap" : "deny");
            if (available) _scene = Scene.MapSelect;
        }
        BackButton();
    }

    private void DrawMapSelect()
    {
        if (_buildPage) { Backdrop(60, _map); DrawBuildPage(null, 0); return; }
        // Wide: maps on the left, difficulty and start on the right.
        bool wide = _view.Wide;
        int w = wide ? _view.Width / 2 : _view.Width, from = wide ? w : 0;
        _map = Math.Clamp(_map, 0, _content.Maps.Length - 1);
        if (!_profile.MapOpen(_content, _map)) _map = 0;
        Backdrop(0, _map);
        Heading(_content.Text("choose_map"), wide ? w / 2 : _view.Width / 2, 5);
        int y = 18;
        for (int i = 0; i < _content.Maps.Length; i++, y += 36)
        {
            MapDef map = _content.Maps[i];
            bool open = _profile.MapOpen(_content, i);
            Ui.Box(6, y, w - 12, 34, Ui.Panel, i == _map ? Ui.Gold : Ui.Border);
            Icon("map_" + map.Id, 9, y + 5, open ? null : Dim);
            _font.Draw(map.Name, 36, y + 4, open ? Ui.Bright : Ui.Soft);
            // One mark per difficulty beaten.
            for (int d = 0; d < 3; d++)
                Ui.Box(wide ? w - 14 : w - 40 + d * 10, y + (wide ? 4 + d * 9 : 5), wide ? 6 : 8, 8, _profile.IsCleared(map.Id, d) ? Ui.Gold : Ui.Panel, Ui.Border);
            _font.Draw(open ? map.ObjectiveName : _content.Text("locked"), 36, y + 20, Ui.Soft);
            if (_ui.Hit(6, y, w - 12, 34))
            {
                if (open) { PlayChoice(i); _map = i; }
                else Play("deny");
            }
        }

        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        if (wide) y = 16;
        int third = (w - 16) / 3;
        if (_ui.Tabs(new Rectangle(from + 6, y + 2, third, 40), new Rectangle(from + 6 + 2 * (third + 2), y + 2, third, 40)) is var turn && turn != 0)
        {
            int next = _difficulty;
            do next = (next + turn + 3) % 3; while (!_profile.DifficultyOpen(_content, _map, next));
            if (next == _difficulty) Play("deny"); else PlayChoice(next * 2);
            _difficulty = next;
        }
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            int x = from + 6 + d * (third + 2);
            string name = open ? _content.Difficulties[d].Name : "-";
            Ui.Box(x, y + 2, third, 40, Ui.Panel, d == _difficulty ? Ui.Gold : Ui.Border);
            Icon("difficulty_" + _content.Difficulties[d].Id, x + (third - IconSize) / 2, y + 4, open ? null : Dim);
            _font.Center(name, x + third / 2, y + 30, open ? Ui.Bright : Ui.Soft);
            if (!_ui.Hit(x, y + 2, third, 40, name)) continue;
            if (open) { PlayChoice(d * 2); _difficulty = d; }
            else Play("deny");
        }
        y += 48;
        DifficultyDef chosen = _content.Difficulties[_difficulty];
        int shift = chosen.Objective != 0 ? SlotSize + 4 : 0;
        // What to do comes first, for who never played.
        var about = GameFont.Wrap($"{_content.Text("objective")}: {GoalBefore(_map, _difficulty)}", w - 12 - shift);
        int goalLines = about.Count;
        about.AddRange(GameFont.Wrap(chosen.Text, w - 12 - shift));
        if (chosen.Objective != 0) about.AddRange(GameFont.Wrap($"{_content.Text("alsoNeeds")}: {_content.Maps[_map].ObjectiveName}", w - 12 - shift));
        else if (_content.Maps.Length > _map + 1 && !_profile.MapOpen(_content, _map + 1)) about.AddRange(GameFont.Wrap(_content.Text("unlockDiff"), w - 12));
        Raylib.DrawRectangle(from + 4, y - 3, w - 8, Math.Max(shift, Math.Min(5, about.Count) * 10 + 6), Ui.Panel with { A = 190 });
        if (shift > 0) IconSlot("objective_" + _content.Maps[_map].Objective, from + 6, y - 1, Ui.Gold);
        for (int i = 0; i < Math.Min(5, about.Count); i++, y += 10) _font.Draw(about[i], from + 6 + shift, y, i < goalLines ? Ui.Gold : Ui.Soft);

        y = _view.Height - 55;
        DrawSoloBuild(from + 8, _platform.DevTools ? y - 25 : y, w - 16);
        // Choosing the map's seed is for testing; the game everybody plays draws one for each run (asked for by Igor).
        if (_platform.DevTools && _ui.Button(from + 8, y, w - 16, 22, $"{_content.Text("seed")} {_seed}"))
        {
            Play("tap");
            if (_platform.HasText || _input.Device == Device.Pad)
                AskText(_content.Text("typeSeed"), _seed.ToString(), typed => { if (ulong.TryParse(typed.Trim(), out ulong s)) _seed = s % 1_000_000; });
            else NewSeed();
        }
        if (_ui.Button(from + (wide ? 8 : 64), _view.Height - 28, w - (wide ? 16 : 72), 24, _content.Text("play"), Ui.Gold)) { Play("start"); StartRun(); }
        if (_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) { Play("back"); _scene = Scene.Select; }
    }

    private bool _shopOpened;

    private void DrawShop()
    {
        // Each visit starts from the middle of the list.
        if (_shopOpened) { _shopOpened = false; _ui.Relight(); }
        Header("shop");
        int columns = Columns, each = ColumnWidth, rows = (_content.Shop.Length + columns - 1) / columns, i = 0;
        int row = Math.Clamp((_view.Height - 72) / rows, 26, 36);
        foreach (ShopDef item in _content.Shop)
        {
            int owned = _profile.Owned(item.Id);
            bool full = owned >= item.Costs.Length, locked = !full && !_profile.CanSell(item);
            bool affordable = !full && !locked && _profile.Gold >= item.Costs[owned];
            int x = ColumnX(i % columns), y = 40 + i / columns * row;
            i++;
            Ui.Box(x, y, each, row - 2, Ui.Panel, affordable ? Ui.Gold : Ui.Border);
            Icon("shop_" + item.Id, x + 3, y + (row - 2 - IconSize) / 2, affordable || owned > 0 ? null : Dim);
            _font.Draw(item.Name, x + 31, y + 2, Ui.Bright);
            if (locked)
            {
                // What is missing, in one short line where the rows are low.
                (string map, int difficulty) = item.Need;
                string Say(string key) => _content.Text(key, Array.FindIndex(_content.Maps, m => m.Id == map) + 1).Replace("{1}", _content.Difficulties[difficulty - 1].Name);
                int at = y + 13;
                foreach (string line in row >= 34 ? GameFont.Wrap(Say("shopNeeds"), each - 34).Take(2) : [Say("shopNeedsShort")])
                {
                    _font.Draw(line, x + 31, at, Ui.Soft);
                    at += 10;
                }
            }
            else _font.Draw($"{owned}/{item.Costs.Length}  {(full ? _content.Text("max") : $"${item.Costs[owned]}")}", x + 31, y + 13, affordable || full ? Ui.Gold : Ui.Short);
            if (!locked && row >= 34 && GameFont.Width(item.Text) <= each - 34) _font.Draw(item.Text, x + 31, y + 23, Ui.Soft);
            if (!_ui.Hit(x, y, each, row - 2, main: i - 1 == (_content.Shop.Length - 1) / 2)) continue;
            bool bought = _profile.Buy(item);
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
        foreach ((MissionDef mission, int x, int y) in Paged(_content.Missions, Height, 40, _view.Height - 30))
        {
            bool done = _profile.Missions.Contains(mission.Id);
            var lines = Lines(mission);
            int height = Height(mission);
            Ui.Box(x, y, each, height, Ui.Panel, done ? Ui.Gold : Ui.Border);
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
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        // One column, or two in a wide window.
        (int X, int Y) Next()
        {
            int i = next++;
            return _view.Wide ? (12 + i % 2 * (w + 4), 42 + i / 2 * 21) : (12, 44 + i * 22 + (i == (_platform.DevTools ? 9 : 8) ? 6 : 0));
        }
        bool Option(string label, Color? border = null)
        {
            (int x, int y) = Next();
            return _ui.Button(x, y, w, 20, label, border);
        }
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
            (int x, int y) = Next();
            const int step = 34;
            bool less = _ui.Button(x, y, step, 20, "-", percent > 0 ? Ui.Bright : null), more = _ui.Button(x + w - step, y, step, 20, "+", percent < 100 ? Ui.Bright : null);
            Ui.Box(x + step + 2, y, w - 2 * step - 4, 20, Ui.Panel, Ui.Border);
            Raylib.DrawRectangle(x + step + 3, y + 1, (w - 2 * step - 6) * percent / 100, 18, Ui.Border with { A = 110 });
            _font.Center($"{label}: {percent}%", x + w / 2, y + 6, percent > 0 ? Ui.Bright : Ui.Soft);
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
        if (Option(_content.Text("gameplay"), Ui.Bright)) { Play("tap"); OpenControls(); return; }
        if (Option(_content.Text("graphics"), Ui.Bright)) { OpenGraphics(); return; }
        if (MenuOverRun)
        {
            if (_ui.Button(64, _view.Height - 28, _view.Width - 72, 24, _content.Text("resume"), Ui.Gold)) { Play("back"); _scene = Scene.Play; _clock.Reset(); return; }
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
                (_profile.Gold, _profile.Kills, _profile.Cleared, _profile.Bought, _profile.Missions) =
                    (fresh.Gold, fresh.Kills, fresh.Cleared, fresh.Bought, fresh.Missions);
                Persist();
            }
        }
        BackButton();
    }

    /// <summary>What only someone working on the game needs, out of the way of everyone else.</summary>
    private void DrawOthers()
    {
        Header("others");
        int w = Math.Min(_view.Width - 24, 300), x = (_view.Width - w) / 2, y = 48;
        void Help(string id)
        {
            var lines = GameFont.Wrap(_content.Text(id), w - 8);
            Plate(x, y - 2, w, lines.Count * 10 + 4);
            foreach (string line in lines) { _font.Draw(line, x + 4, y, Ui.Soft); y += 10; }
            y += 10;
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
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return;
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
        FitSmall();
        Backdrop(0, sim.MapIndex);
        bool won = sim.Victorious || sim.Outcome == Outcome.Won, wide = _view.Wide;
        int w = _view.Width, h = _view.Height, menuY = h - 30;
        int? nextStep = !InCoop ? NextStep(sim.MapIndex) : null;
        bool showNext = nextStep is not null;
        string nextText = showNext ? _content.Text("nextStep", _content.Difficulties[1].Name).Replace("{1}", _content.Maps[nextStep!.Value + 1].Name) : "";
        int nextWidth = wide ? w / 2 - 10 : w - 28, nextHeight = showNext ? Math.Max(28, GameFont.Wrap(nextText, nextWidth - 12).Count * 10 + 8) : 28;
        int nextY = wide ? h - 6 - nextHeight : menuY - 6 - nextHeight;
        int panelBottom = wide ? h - 38 : InCoop ? h - 68 : showNext ? nextY - 6 : h - 38;

        string titleText = !won && _ending != "" ? _ending : _content.Text(won ? "win" : "lose");
        Color titleColor = won ? Ui.Gold : _ending != "" ? Danger : Ui.Bright;
        string place = $"{sim.Area.Name} - {sim.Difficulty.Name}";

        // A header box on its own, with the title and where it happened, fitted by the pixel measures.
        (int X, int Y, int W, int H) Header(int x, int y, int width)
        {
            int inner = width - 12;
            var titles = GameFont.Wrap(titleText, inner);
            var places = SmallWrap(place, inner);
            int height = 3 + titles.Count * 10 + 2 + places.Count * 8 + 3;
            Ui.Box(x, y, width, height, Ui.Panel with { A = 225 }, won ? Ui.Gold : Ui.Border);
            int ty = y + 3;
            foreach (string line in titles) { _font.Center(line, x + width / 2f, ty, titleColor); ty += 10; }
            ty += 2;
            foreach (string line in places)
            {
                _smallFont.Draw(line, x + (width - SmallWidth(line)) / 2f, ty, Ui.Soft);
                ty += 8;
            }
            return (x, y, width, height);
        }

        int panelX, panelY, panelW;
        if (wide)
        {
            int from = Math.Max(116, w / 3);
            var head = Header(4, 8, from - 8);
            Show(_monsters[KindOf(sim)][FormOf(sim)], new(from / 2f, h - 50), 1.9f, won ? "win" : "lose", MathF.Sin((float)_now) * 0.4f);
            (panelX, panelY, panelW) = (from, 10, w - from - 8);
        }
        else
        {
            var head = Header(8, 6, w - 16);
            int panelTop = (int)MathF.Max(86, head.Y + head.H + 48);
            Show(_monsters[KindOf(sim)][FormOf(sim)], new Vector2(w / 2f, panelTop - 2), 1.15f, won ? "win" : "lose", MathF.Sin((float)_now) * 0.4f);
            (panelX, panelY, panelW) = (8, panelTop, w - 16);
        }
        int innerX = panelX + 6, innerW = panelW - 12, top = panelY + 6, maxBottom = panelBottom - 6;
        int cellH = 15, gap = 2;
        string goal = sim.ObjectiveRequired ? $"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}" : "";
        if (sim.Beaten.Count > 0 && sim.Difficulty.NextMap != 0) goal = $"{_content.Text("mapsBeaten")} {sim.Beaten.Count}";
        string[] facts =
        [
            $"{_content.Text("time")} {Clock(sim.TotalTime)}", $"{_content.Text("kills")} {sim.Player.Kills}",
            $"{_content.Text("levelLabel")} {sim.Player.TotalLevel}", $"{_content.Text("seed")} {sim.Seed}",
        ];
        int cellW = (innerW - gap) / 2;
        const int rowH = 15, rowGap = 1;
        int y = top + 2 * (cellH + gap) + (goal != "" ? cellH + gap : 0) + 2;
        bool goldFits = y + 24 <= maxBottom;
        if (goldFits) y += 24 + 4;
        string listTitle = sim.Coop ? _content.Text("team") : _content.Text("damageBy");
        int listCount = sim.Coop ? sim.Players.Length : sim.DamageBy.Count;
        int rows = 0;
        if (listCount > 0)
        {
            int room = Math.Max(0, (maxBottom - (y + 9) + 1) / (rowH + rowGap));
            rows = Math.Min(listCount, room);
            if (rows > 0) y += 9 + rows * rowH + (rows - 1) * rowGap;
        }
        // The panel shrinks to fit what it holds; the buttons below stay put.
        int panelEnd = Math.Min(panelBottom, y + 6), panelH = Math.Max(0, panelEnd - panelY);
        if (panelH > 8) Ui.Box(panelX, panelY, panelW, panelH, Ui.Panel with { A = 225 }, won ? Ui.Gold : Ui.Border);
        y = top;

        // Everything inside the panel as boxed rows, like the pause page.
        for (int i = 0; i < facts.Length; i++)
        {
            int cx = innerX + i % 2 * (cellW + gap), cy = y + i / 2 * (cellH + gap);
            Cell(cx, cy, cellW, cellH, facts[i], Ui.Bright);
        }
        y += 2 * (cellH + gap);
        if (goal != "")
        {
            Cell(innerX, y, innerW, cellH, goal, sim.ObjectiveMet || sim.Beaten.Count > 0 ? Ui.Gold : Ui.Soft);
            y += cellH + gap;
        }
        y += 2;
        // Ouro ganho e de onde veio, num quadro próprio.
        if (goldFits)
        {
            Ui.Box(innerX, y, innerW, 24, Ui.Panel with { A = 185 }, Ui.Gold with { A = 170 });
            string earned = $"+{_earned} {_content.Text("gold")}";
            _font.Center(GameFont.Clip($"${earned}", innerW - 8), innerX + innerW / 2f, y + 2, Ui.Gold);
            string from = _content.Text("goldFrom", _runGold).Replace("{1}", (_earned - _runGold).ToString());
            from = SmallClip(from, innerW - 8);
            _smallFont.Draw(from, innerX + (innerW - SmallWidth(from)) / 2f, y + 13, Ui.Soft);
            y += 24 + 4;
        }

        // Dano por poder ou a equipe, em linhas de 15 pixels.
        if (rows > 0)
        {
            _smallFont.Draw(listTitle, innerX + (innerW - SmallWidth(listTitle)) / 2f, y, Ui.Soft);
            y += 9;
            if (sim.Coop)
            {
                foreach (PlayerState p in sim.Players)
                {
                    if (rows-- <= 0) break;
                    Ui.Box(innerX, y, innerW, rowH, Ui.Panel with { A = 175 }, Ui.Border with { A = 135 });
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
                    Ui.Box(innerX, y, innerW, rowH, Ui.Panel with { A = 175 }, Ui.Border with { A = 135 });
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
            Ui.Box(bx, by, bw, bh, Ui.Panel with { A = 175 }, Ui.Border with { A = 135 });
            string shown = SmallClip(text, bw - 6);
            _smallFont.Draw(shown, bx + (bw - SmallWidth(shown)) / 2f, by + 3, color);
        }

        // Tall: the way on above the way out. Wide: side by side.
        (int X, int Y, int W, int H) next = wide ? (w / 2 + 2, h - 30, w / 2 - 10, 24) : (InCoop ? 14 : 30, h - 62, w - (InCoop ? 28 : 60), 28);
        (int X, int Y, int W) menu = wide ? (8, h - 30, w / 2 - 10) : (30, h - 30, w - 60);
        if (InCoop)
        {
            // The host takes the group back to the room; the guests follow.
            bool open = _coop!.Stage != CoopStage.Closed && !_coop.Solo, back = open && _coop.CanReturn;
            if (open && _ui.Button(next.X, next.Y, next.W, next.H, _content.Text(back ? "backToRoom" : _coop.IsHost ? "waitReady" : "waitHost"), back ? Ui.Gold : null) && back)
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
        else if (showNext) NextStepCard(nextStep!.Value, wide ? next.X : 14, nextY, wide ? next.W : w - 28);
        else menu = wide ? (w / 4, h - 30, w / 2) : menu;
        if (_ui.Button(menu.X, menu.Y, menu.W, 24, _content.Text("menu"), InCoop ? null : Ui.Gold)) { LeaveRoom(); _scene = Scene.Title; }
    }

    /// <summary>A map beaten only on the easiest difficulty, whose next one opens the next map (asked for by Igor); null when there is none.</summary>
    private int? NextStep(int map) =>
        map + 1 < _content.Maps.Length && _profile.IsCleared(_content.Maps[map].Id, 0) && !_profile.IsCleared(_content.Maps[map].Id, 1) && !_profile.IsCleared(_content.Maps[map].Id, 2) ? map : null;

    /// <summary>Says how the next map opens, and goes there with the difficulty already marked.</summary>
    private void NextStepCard(int map, int x, int y, int width)
    {
        var lines = GameFont.Wrap(_content.Text("nextStep", _content.Difficulties[1].Name).Replace("{1}", _content.Maps[map + 1].Name), width - 12);
        int height = Math.Max(28, lines.Count * 10 + 8);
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
