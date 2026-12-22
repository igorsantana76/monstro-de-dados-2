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

    private const float MenuFov = 26;

    /// <summary>A quiet corner of the forest behind the menus, darkened where text needs contrast.</summary>
    private void Backdrop(byte dark = 151, bool dim = false, int map = 0)
    {
        _theme = _content.Themes.First(t => t.Id == _content.Maps[map].Id);
        float time = (float)_now;
        // The same size on the screen whatever the window; a wider one shows more of the place.
        float wide = _view.Width / 180f;
        int reach = (int)MathF.Ceiling(9 * wide);
        // A low window keeps the camera as far as a tall one does, through a narrower lens, or the bodies would lean over it.
        const float far = 720;
        float lens = _view.Wide ? 2 * MathF.Atan(_view.Height * 150 / 180f / 2 / far) * 180 / MathF.PI : MenuFov;
        _stage.Camera(new Vector3(0, -74, _view.Wide ? -66 : 0), 150 * wide, 20, MathF.Sin(time * 0.16f) * 5, lens);
        if (_view.Wide) _stage.Fog = false; // the bodies stand far in front of the point looked at
        WorldModels world = _worlds[map];
        Look look = new(dim ? new Color(60, 64, 104, 255) : Color.White, 0, 0, 1, false);
        for (int z = -9; z < 27; z++)
            for (int x = -reach; x <= reach; x++)
            {
                if (Math.Abs(x) > (8 - z / 6) * wide) continue; // nearer rows are narrower on the screen
                float roll = Chance(x, z, 1);
                var center = new Vector2(x * 16, z * 16);
                if (z < -2 && (z < -5 || roll < 0.55f) || z < 8 && Math.Abs(x) > 5 * wide && roll < 0.7f)
                    _stage.Add(world.Walls[roll < 0.3f ? 3 + (x & 1) : (x & 3) % 3], At(center), 0, time + roll * 9, look);
                else Flat(world.Floors[(int)(roll * 5)], center, (int)(roll * 40) % 4 * MathF.PI / 2, look);
            }
        DrawMotes(Vector2.Zero, time);
        if (dark > 0) Raylib.DrawRectangle(0, 0, _view.Width, _view.Height, new Color((byte)8, (byte)10, (byte)28, dark));
    }

    /// <summary>A monster standing at a place of the screen, in front of the backdrop.</summary>
    /// <param name="near">Brings the body closer without changing its size on the screen: low places need it, or the floor and the walls hide the body.</param>
    private void Show(Model3D body, Vector2 feet, float size, string action, float yaw = 0, bool lit = true, float near = 1)
    {
        float depth = _stage.FocusDepth - 60;
        Matrix4x4 world = Matrix4x4.CreateScale(size * near) * Matrix4x4.CreateRotationY(yaw);
        world.Translation = _stage.OnScreen(feet, _stage.FocusDepth - depth * near);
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
        _font.Center(_content.Text(title), _view.Width / 2, 14, Ui.Gold);
        _font.Draw($"{_content.Text("chips")} {_profile.Chips}", 8, 28, Ui.Bright);
    }

    private bool BackButton()
    {
        if (!_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) return false;
        Play("tap");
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
        if (_ui.Button(x, y, width, height, "")) { Play("tap"); _platform.Fullscreen = !on; }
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

    private void DrawTitle()
    {
        Backdrop(0);
        FullscreenButton(_view.Width - 10, 5, 20, true);
        // Wide: the monsters on the left and the buttons in a column on the right.
        bool wide = _view.Wide;
        int h = _view.Height, side = wide ? Math.Clamp(_view.Width * 2 / 5, 136, 170) : 0, left = _view.Width - side, mid = left / 2;
        int head = wide ? 8 : 30, sign = Math.Min(left - 20, 240);
        Ui.Box(mid - sign / 2, head, sign, 40, Ui.Panel, Ui.Border);
        _font.Center(_content.Text("title"), mid, head + 8, Ui.Gold);
        _font.Center(_content.Text("subtitle"), mid, head + 22, Ui.Soft);
        int shown = Math.Min(_monsters.Length, 5);
        for (int i = 0; i < shown; i++)
        {
            float turnOut = i - (shown - 1) / 2f;
            Model3D body = _monsters[i][0];
            // Each one takes a turn at jumping for joy.
            bool turn = (int)(Held / 1.6f) % shown == i;
            float away = MathF.Abs(turnOut), front = wide ? h - 34 : Math.Max(122, h - 218) - 16, apart = wide ? Math.Min(42, (left - 20) / 5f) : 31;
            Vector3 place = _stage.OnFloor(new(mid + turnOut * apart, front - (front - (wide ? 90 : 124)) * 0.3f * away));
            _stage.Add(body, Matrix4x4.CreateScale(1.5f) * Matrix4x4.CreateRotationY(-turnOut * 0.15f) * Matrix4x4.CreateTranslation(place),
                [new Play(body.Clip(turn ? "win" : "idle"), Held % 1.6f + (turn ? 0 : i * 0.4f), 1), new Play(body.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
            _stage.Lamp(place + new Vector3(0, 24, 18), 50, Auras[i], 0.5f);
        }
        int y = wide ? Math.Max(30, (h - 170) / 2 + 12) : Math.Max(122, h - 218), x = wide ? left : 30, w = wide ? side - 10 : _view.Width - 60, half = (w - 4) / 2;
        if (_ui.Button(x, y, w, 28, _content.Text("play"), Ui.Gold)) { Play("tap"); _scene = Scene.Select; }
        if (_ui.Button(x, y + 32, w, 24, _content.Text("online"), Ui.Bright)) { Play("tap"); _scene = Scene.Online; }
        y += 28;
        if (_ui.Button(x, y + 32, half, 24, _content.Text("shop"))) { Play("tap"); _scene = Scene.Shop; }
        if (_ui.Button(x + 4 + half, y + 32, half, 24, _content.Text("missions"))) { Play("tap"); _page = 0; _scene = Scene.Missions; }
        if (_ui.Button(x, y + 60, w, 24, _content.Text("options"))) { Play("tap"); _scene = Scene.Options; }
        if (_ui.Button(x, y + 90, w, 26, _content.Text("tune"), Ui.Bright)) { Play("tap"); OpenTune(Scene.Title); }
        _font.Center($"{_content.Text("chips")} {_profile.Chips}", x + w / 2, y + (wide ? 121 : 124), Ui.Soft);
    }

    private void DrawSelect()
    {
        Backdrop(0, true);
        // Wide: the chosen monster on the left, everything to read and touch on the right.
        bool wide = _view.Wide;
        int from = wide ? _view.Width - Math.Max(170, _view.Width / 2) : 0, w = _view.Width - from, mid = from + w / 2;
        _font.Center(_content.Text("choose"), mid, 8, Ui.Gold);
        _monster = Math.Min(_monster, _content.Monsters.Length - 1);
        int cell = (w - 8) / _content.Monsters.Length;
        for (int i = 0; i < _content.Monsters.Length; i++)
        {
            bool open = _profile.MonsterOpen(_content, _content.Monsters[i]);
            int x = from + 4 + i * cell;
            // An open frame, so the body behind it shows.
            Raylib.DrawRectangleLines(x, 22, cell - 2, 36, i == _monster ? Ui.Gold : Ui.Border);
            Show(_monsters[i][0], new(x + cell / 2f - 1, 53), 0.95f, i == _monster ? "walk" : "idle", 0.3f, open, wide ? 0.2f : 1);
            if (_ui.Hit(x, 22, cell - 2, 36)) { Play("tap"); _monster = i; }
        }
        int floor = wide ? _view.Height - 44 : Math.Max(150, _view.Height - 172);
        Vector3 pedestal = _stage.OnFloor(new(wide ? from / 2 + 4 : mid, floor));
        float big = MathF.Min(3, (floor - (wide ? 50 : 70)) / 32f);
        Model3D star = _monsters[_monster][0];
        _stage.Add(star, Matrix4x4.CreateScale(big) * Matrix4x4.CreateRotationY(MathF.Sin((float)_now * 0.7f) * 0.7f) * Matrix4x4.CreateTranslation(pedestal),
            [new Play(star.Clip("idle"), Held, 1), new Play(star.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
        pedestal.Y = 0.6f;
        _stage.Disc(pedestal, 30, Auras[_monster], 0.5f);
        _stage.Ring(pedestal, 33, Auras[_monster], 1.6f, (float)_now * 0.6f);
        _stage.Lamp(pedestal + new Vector3(-24, 40, 40), 130, Auras[_monster], 0.7f);

        MonsterDef chosen = _content.Monsters[_monster];
        bool available = _profile.MonsterOpen(_content, chosen);
        UltDef? ult = _content.Ults.FirstOrDefault(u => u.Id == chosen.Id);
        int y = wide ? 64 : floor + 16, lines = wide ? 4 : 3;
        _font.Center(chosen.Name, mid, y, available ? Ui.Gold : Ui.Soft);
        y += 14;
        string about = available ? chosen.Text
            : _content.Text("unlockMonster") + " " + _content.Missions.FirstOrDefault(x => x.Id == chosen.Unlock)?.Name;
        foreach (string line in GameFont.Wrap(about, w - 16).Take(lines)) { _font.Draw(line, from + 8, y, Ui.Bright); y += 10; }
        y += 3;
        if (ult is not null)
            foreach (string line in GameFont.Wrap($"{_content.Text("ultName")}: {ult.Name}. {ult.Text}", w - 16).Take(lines)) { _font.Draw(line, from + 8, y, Ui.Gold); y += 10; }

        if (_ui.Button(from + (wide ? 8 : 64), _view.Height - 28, w - (wide ? 16 : 72), 24, _content.Text("map") + " >>", available ? Ui.Gold : null) && available)
        {
            Play("tap");
            _scene = Scene.MapSelect;
        }
        BackButton();
    }

    private void DrawMapSelect()
    {
        // Wide: maps on the left, difficulty and start on the right.
        bool wide = _view.Wide;
        int w = wide ? _view.Width / 2 : _view.Width, from = wide ? w : 0;
        _font.Center(_content.Text("choose_map"), _view.Width / 2, 6, Ui.Gold);
        _map = Math.Clamp(_map, 0, _content.Maps.Length - 1);
        if (!_profile.MapOpen(_content, _map)) _map = 0;
        Backdrop(0, false, _map);
        int y = 18;
        for (int i = 0; i < _content.Maps.Length; i++, y += 36)
        {
            MapDef map = _content.Maps[i];
            bool open = _profile.MapOpen(_content, i);
            Ui.Box(6, y, w - 12, 34, Ui.Panel, i == _map ? Ui.Gold : Ui.Border);
            _font.Draw(map.Name, 10, y + 4, open ? Ui.Bright : Ui.Soft);
            // One mark per difficulty beaten.
            for (int d = 0; d < 3; d++)
                Ui.Box(w - 40 + d * 10, y + (wide ? 6 : 20), 8, 8, _profile.IsCleared(map.Id, d) ? Ui.Gold : Ui.Panel, Ui.Border);
            _font.Draw(open ? map.ObjectiveName : _content.Text("locked"), 10, y + 20, Ui.Soft);
            if (_ui.Hit(6, y, w - 12, 34))
            {
                Play("tap");
                if (open) _map = i;
            }
        }

        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        if (wide) y = 16;
        int third = (w - 16) / 3;
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            if (_ui.Button(from + 6 + d * (third + 2), y + 2, third, 22, open ? _content.Difficulties[d].Name : "-", d == _difficulty ? Ui.Gold : null) && open)
                _difficulty = d;
        }
        y += 28;
        DifficultyDef chosen = _content.Difficulties[_difficulty];
        var about = GameFont.Wrap(chosen.Text, w - 12);
        if (chosen.Objective != 0) about.AddRange(GameFont.Wrap($"{_content.Text("objective")}: {_content.Maps[_map].ObjectiveName}", w - 12));
        else if (_content.Maps.Length > _map + 1 && !_profile.MapOpen(_content, _map + 1)) about.AddRange(GameFont.Wrap(_content.Text("unlockDiff"), w - 12));
        Raylib.DrawRectangle(from + 4, y - 3, w - 8, Math.Min(4, about.Count) * 10 + 6, new Color((byte)8, (byte)10, (byte)28, (byte)173));
        foreach (string line in about.Take(4)) { _font.Draw(line, from + 6, y, Ui.Soft); y += 10; }

        y = _view.Height - 80;
        if (_ui.Button(from + 8, y, w - 16, 22, $"{_content.Text("seed")} {_seed}"))
        {
            Play("tap");
            if (_platform.HasText)
                _platform.Ask(_content.Text("typeSeed"), _seed.ToString(), typed => { if (ulong.TryParse(typed.Trim(), out ulong s)) _seed = s % 1_000_000; });
            else _seed = (_seed * 7919 + (ulong)(_now * 1000) + 1) % 1_000_000;
        }
        y += 25;
        if (_ui.Button(from + 8, y, w / 2 - 12, 22, _content.Text("manual"), _idle ? null : Ui.Gold)) _idle = false;
        if (_ui.Button(from + w / 2 + 4, y, w / 2 - 12, 22, _content.Text("idle"), _idle ? Ui.Gold : null)) _idle = true;
        if (_ui.Button(from + (wide ? 8 : 64), _view.Height - 28, w - (wide ? 16 : 72), 24, _content.Text("play"), Ui.Gold)) { Play("tap"); StartRun(); }
        if (_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) { Play("tap"); _scene = Scene.Select; }
    }

    private void DrawShop()
    {
        Header("shop");
        int columns = Columns, each = ColumnWidth, rows = (_content.Shop.Length + columns - 1) / columns, i = 0;
        int row = Math.Clamp((_view.Height - 72) / rows, 26, 36);
        foreach (ShopDef item in _content.Shop)
        {
            int owned = _profile.Owned(item.Id);
            bool full = owned >= item.Costs.Length;
            bool affordable = !full && _profile.Chips >= item.Costs[owned];
            int x = ColumnX(i % columns), y = 40 + i / columns * row;
            i++;
            Ui.Box(x, y, each, row - 2, Ui.Panel, affordable ? Ui.Gold : Ui.Border);
            _font.Draw($"{item.Name} {owned}/{item.Costs.Length}", x + 4, y + 2, Ui.Bright);
            _font.Draw(full ? _content.Text("max") : $"{item.Costs[owned]} {_content.Text("chips")}", x + 4, y + 13, affordable ? Ui.Gold : Ui.Soft);
            if (row >= 34) _font.Draw(item.Text, x + 4, y + 23, Ui.Soft);
            if (_ui.Hit(x, y, each, row - 2) && _profile.Buy(item))
            {
                Play("level");
                Persist();
            }
        }
        BackButton();
    }

    private void DrawMissions()
    {
        Header("missions");
        int each = ColumnWidth;
        List<string> Lines(MissionDef m) => GameFont.Wrap(m.Name, each - 8);
        foreach ((MissionDef mission, int x, int y) in Paged(_content.Missions, m => Lines(m).Count * 10 + 13, 40, _view.Height - 30))
        {
            bool done = _profile.Missions.Contains(mission.Id);
            var lines = Lines(mission);
            Ui.Box(x, y, each, lines.Count * 10 + 13, Ui.Panel, done ? Ui.Gold : Ui.Border);
            int line = y + 2;
            foreach (string text in lines) { _font.Draw(text, x + 4, line, Ui.Bright); line += 10; }
            _font.Draw(done ? _content.Text("done") : $"+{mission.Reward} {_content.Text("chips")}", x + 4, line, done ? Ui.Gold : Ui.Soft);
        }
        BackButton();
    }

    private void DrawOptions()
    {
        Header("options");
        int w = _view.Wide ? (_view.Width - 28) / 2 : _view.Width - 24, next = 0;
        // One column, or two in a wide window.
        bool Option(string label, Color? border = null)
        {
            int i = next++;
            return _view.Wide ? _ui.Button(12 + i % 2 * (w + 4), 42 + i / 2 * 21, w, 20, label, border) : _ui.Button(12, 44 + i * 22 + (i == 10 ? 6 : 0), w, 20, label, border);
        }
        string State(bool on) => _content.Text(on ? "on" : "off");
        if (Option($"{_content.Text("sound")}: {State(!_profile.Muted)}")) { _profile.Muted = !_profile.Muted; Persist(); Play("tap"); }
        if (Option($"{_content.Text("music")}: {State(!_profile.NoMusic)}")) { _profile.NoMusic = !_profile.NoMusic; Persist(); }
        if (Option($"{_content.Text("numbers")}: {State(!_profile.HideNumbers)}")) { _profile.HideNumbers = !_profile.HideNumbers; Persist(); }
        if (Option($"{_content.Text("shake")}: {State(!_profile.NoShake)}")) { _profile.NoShake = !_profile.NoShake; Persist(); }
        if (Option($"{_content.Text("stick")}: {_content.Text(_profile.FixedStick ? "stickFixed" : "stickFree")}")) { _profile.FixedStick = !_profile.FixedStick; Persist(); }
        if (Option($"{_content.Text("view")}: {_content.Text(ChaseView ? "viewChase" : "viewTop")}")) { Play("tap"); SwitchView(); }
        if (Option($"{_content.Text("debug")}: {State(_debug)}")) { _debug = !_debug; _profile.Debug = _debug; Persist(); }
        if (Option(_content.Text("graphics"), Ui.Bright)) { OpenGraphics(); return; }
        string full = !_platform.HasFullscreen ? _content.Text("missing") : State(_platform.Fullscreen);
        if (Option($"{_content.Text("fullscreen")}: {full}") && _platform.HasFullscreen)
        {
            _platform.Fullscreen = !_platform.Fullscreen;
            Play("tap");
            Persist();
        }
        if (Option(_content.Text("save"), Ui.Bright)) { Play("tap"); OpenSave(); return; }
        if (Option(_content.Text(_confirmReset ? "resetConfirm" : "reset"), _confirmReset ? Color.Red : null))
        {
            if (!_confirmReset) _confirmReset = true;
            else
            {
                _confirmReset = false;
                var fresh = new Profile();
                (_profile.Chips, _profile.Kills, _profile.Cleared, _profile.Bought, _profile.Missions) =
                    (fresh.Chips, fresh.Kills, fresh.Cleared, fresh.Bought, fresh.Missions);
                Persist();
            }
        }
        BackButton();
    }

    private void DrawCards(Simulation sim, Decision decision)
    {
        if (decision != _shownDecision)
        {
            _shownDecision = decision;
            _decisionOpened = _now;
            Play("level");
        }
        // Tall: stacked. Wide: side by side.
        bool wide = _view.Wide;
        int count = Math.Max(1, decision.Cards.Length), full = Math.Min(_view.Width - 16, wide ? count * 150 : int.MaxValue), left = (_view.Width - full) / 2;
        int width = wide ? (full - (count - 1) * 6) / count : full;
        var cards = new List<(Card Card, List<string> Title, List<string> Text, int Height)>();
        foreach (Card card in decision.Cards)
        {
            var title = GameFont.Wrap(card.Title, width - 12);
            var text = card.Text.Length == 0 ? [] : GameFont.Wrap(card.Text, width - 12);
            int extra = card.Rarity >= 0 || card.Kind is CardKind.NewPower ? 1 : 0;
            cards.Add((card, title, text, Math.Max(30, 10 + (title.Count + text.Count + extra) * 10)));
        }
        bool tools = decision.LevelUp && (sim.Rules.CanReroll || sim.Rules.CanSkip || sim.Rules.CanBan);
        int tallest = cards.Count == 0 ? 0 : cards.Max(c => c.Height);
        int total = (wide ? tallest + 6 : cards.Sum(c => c.Height + 6)) + (tools ? 26 : 0);
        // Stacked in the lower part of the screen, within reach of one thumb.
        int y = wide ? Math.Max(56, (_view.Height - total) / 2 + 20) : Math.Max(52, _view.Height - total - 30);
        Ui.Box(left, y - 22, full, 18, Ui.Panel, Ui.Gold);
        _font.Center((_banning ? _content.Text("banPick") : decision.Title)
            + (InCoop ? $"  {Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.DecisionSeconds - sim.Player.DecisionAge))}s" : ""), _view.Width / 2, y - 19, Ui.Gold);
        // A short guard so a thumb already on the screen does not pick by accident.
        bool armed = _now - _decisionOpened > 0.35;
        for (int i = 0; i < cards.Count; i++)
        {
            (Card card, List<string> title, List<string> text, int height) = cards[i];
            Color color = card.Rarity >= 0 ? RarityColors[card.Rarity] : card.Kind == CardKind.NewPower ? Ui.Gold : Ui.Border;
            int x = wide ? left + i * (width + 6) : left;
            if (wide) height = tallest;
            Ui.Box(x, y, width, height, Ui.Panel, color);
            int line = y + 5;
            foreach (string t in title) { _font.Draw(t, x + 6, line, Ui.Bright); line += 10; }
            foreach (string t in text) { _font.Draw(t, x + 6, line, Ui.Soft); line += 10; }
            if (card.Kind is CardKind.NewPower) _font.Draw(_content.Text("new"), x + 6, line, Ui.Gold);
            else if (card.Rarity >= 0) _font.Draw(_content.Text("r" + card.Rarity), x + 6, line, color);
            if (armed && _ui.Hit(x, y, width, height))
            {
                Play("tap");
                if (_banning) { _banning = false; Do(sim, CommandKind.Ban, i); }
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
        if (sim.Rules.CanReroll && _ui.Button(left, y, third + 12, 22, $"R ${sim.RerollCost}") && armed) Do(sim, CommandKind.Reroll);
        if (sim.Rules.CanSkip && _ui.Button(left + third + 14, y, third - 12, 22, _content.Text("skip")) && armed) Do(sim, CommandKind.Skip);
        if (sim.Rules.CanBan && _ui.Button(left + 2 * third + 4, y, third, 22, _content.Text("ban"), _banning ? Color.Red : null) && armed) _banning = !_banning;
    }

    private void DrawPause()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        bool wide = _view.Wide;
        int mid = _view.Width / 2, y = wide ? 18 : 30, second = wide ? mid + 4 : 16;
        Ui.Box(8, y - 8, _view.Width - 16, _view.Height - y - 8, Ui.Panel, Ui.Border);
        _font.Center(_content.Text(InCoop ? "pauseCoop" : "pause"), mid, y, Ui.Gold);
        y += wide ? 6 : 18;
        int first = y;
        foreach (PowerSlot slot in sim.Player.Powers)
            _font.Draw($"{slot.Def.Name} {_content.Text("level")}{slot.Level}", 16, y += 11, Ui.Bright);
        y += 6;
        foreach ((ProtocolDef p, int level) in sim.Player.Protocols)
            _font.Draw($"{p.Name} {_content.Text("level")}{level}", 16, y += 11, Ui.Soft);
        y = wide ? first : y + 6;
        foreach (IGrouping<string, ModuleDef> group in sim.Player.Modules.GroupBy(m => m.Name))
            if (y < _view.Height - (wide ? 58 : 166)) _font.Draw($"{group.Key} x{group.Count()}", second, y += 11, Ui.Soft);

        // Tall: one button over the other. Wide: a row of three.
        int bottom = _view.Height - (wide ? 48 : 146), third = (_view.Width - 40) / 3;
        (int X, int Y, int W) Place(int i) => wide ? (16 + i * (third + 4), bottom, third) : (24, bottom + new[] { 0, 54, 88 }[i], _view.Width - 48);
        (int X, int Y, int W) style = Place(0), resume = Place(wide ? 2 : 1), quit = Place(wide ? 1 : 2);
        if (sim.Idle && _ui.Button(style.X, style.Y, style.W, 24, _content.Text("style" + sim.Autopilot.Style)))
            Do(sim, CommandKind.Style, (sim.Autopilot.Style + 1) % 3);
        // A wide window has room for it only beside the title.
        if (wide ? _ui.Button(_view.Width - 92, 13, 76, 18, _content.Text("graphics")) : _ui.Button(24, bottom + 27, _view.Width - 48, 24, _content.Text("graphics"))) OpenGraphics();
        if (_ui.Button(resume.X, resume.Y, resume.W, wide ? 24 : 28, _content.Text("resume"), Ui.Gold)) { _scene = Scene.Play; _clock.Reset(); }
        if (_ui.Button(quit.X, quit.Y, quit.W, 24, _content.Text("quit")))
        {
            _earned = _profile.Finish(sim, _content);
            Persist();
            _scene = Scene.Result;
            _coopDone = true;
            if (InCoop) _coop!.Leave();
        }
    }

    private void DrawResult()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        Backdrop(0, true);
        bool won = sim.Victorious, wide = _view.Wide;
        // Tall: monster, numbers and damage one under the other. Wide: the monster on the left, the rest on the right.
        int w = _view.Width, h = _view.Height, from = wide ? Math.Max(116, w / 3) : 8, mid = wide ? from / 2 : w / 2, top = 16;
        int panel = wide ? 12 : 87, y = panel + 3;
        Ui.Box(from, panel, w - from - 8, wide ? h - 48 : h - 157, Ui.Panel, won ? Ui.Gold : Ui.Border);
        _font.Center(_content.Text(won ? "win" : "lose"), mid, top, won ? Ui.Gold : Ui.Bright);
        foreach (string part in wide ? new[] { sim.Area.Name, sim.Difficulty.Name } : [$"{sim.Area.Name} - {sim.Difficulty.Name}"]) _font.Center(part, mid, top += 12, Ui.Soft);
        Show(_monsters[KindOf(sim)][FormOf(sim)], new(mid, wide ? h - 50 : 85), wide ? 1.9f : 1.15f, won ? "win" : "lose", MathF.Sin((float)_now) * 0.4f, near: wide ? 0.2f : 1);
        string goal = sim.ObjectiveRequired ? $"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}" : "";
        Fact(0, 0, $"{_content.Text("time")} {Clock(sim.TotalTime)}", Ui.Bright);
        Fact(1, 12, $"{_content.Text("kills")} {sim.Player.Kills}", Ui.Bright);
        Fact(2, 24, $"{_content.Text("levelLabel")} {sim.Player.Level}", Ui.Bright);
        Fact(4, 36, goal, sim.ObjectiveMet ? Ui.Gold : Ui.Soft);
        Fact(3, 48, $"{_content.Text("seed")} {sim.Seed}", Ui.Soft);
        Fact(5, 62, $"+{_earned} {_content.Text("chips")}", Ui.Gold);
        int start = wide ? from + 8 : 16, line = y + (wide ? 44 : 78), last = wide ? h - 40 : h - 80;

        // One under the other, or in two columns.
        void Fact(int cell, int under, string text, Color color)
        {
            int half = (w - from - 8) / 2;
            _font.Center(text, wide ? from + half * (cell % 2) + half / 2 : mid, y + (wide ? 2 + cell / 2 * 12 : under), color);
        }

        if (sim.Coop) DrawTeamResult(sim, start, line);
        else _font.Center(_content.Text("damageBy"), (start + w - 16) / 2, line, Ui.Soft);
        if (!sim.Coop) foreach ((string id, float damage) in sim.DamageBy.OrderByDescending(d => d.Value).Take(Math.Max(0, (last - line) / 10 - 1)))
        {
            string name = id == "ult" ? sim.Ult.Name : _content.Powers.FirstOrDefault(p => p.Id == id)?.Name ?? id;
            _font.Draw($"{name} {(int)damage}", start, line += 10, Ui.Bright);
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
        else if (_ui.Button(next.X, next.Y, next.W, next.H, _content.Text("again"), Ui.Gold)) StartRun();
        if (_ui.Button(menu.X, menu.Y, menu.W, 24, _content.Text("menu"))) { LeaveRoom(); _scene = Scene.Title; }
    }

    private static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
