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
        _stage.Camera(new Vector3(0, -74, 0), 150, 20, MathF.Sin(time * 0.16f) * 5, MenuFov);
        WorldModels world = _worlds[map];
        Look look = new(dim ? new Color(60, 64, 104, 255) : Color.White, 0, 0, 1, false);
        for (int z = -9; z < 27; z++)
            for (int x = -9; x <= 9; x++)
            {
                if (Math.Abs(x) > 8 - z / 6) continue; // nearer rows are narrower on the screen
                float roll = Chance(x, z, 1);
                var center = new Vector2(x * 16, z * 16);
                if (z < -2 && (z < -5 || roll < 0.55f) || z < 8 && Math.Abs(x) > 5 && roll < 0.7f)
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
        int mid = _view.Width / 2, h = _view.Height;
        Ui.Box(10, 30, _view.Width - 20, 40, Ui.Panel, Ui.Border);
        _font.Center(_content.Text("title"), mid, 38, Ui.Gold);
        _font.Center(_content.Text("subtitle"), mid, 52, Ui.Soft);
        int shown = Math.Min(_monsters.Length, 5);
        for (int i = 0; i < shown; i++)
        {
            float side = i - (shown - 1) / 2f;
            Model3D body = _monsters[i][0];
            // Each one takes a turn at jumping for joy.
            bool turn = (int)(Held / 1.6f) % shown == i;
            float away = MathF.Abs(side), front = Math.Max(122, h - 218) - 16;
            Vector3 place = _stage.OnFloor(new(mid + side * 31, front - (front - 124) * 0.3f * away));
            _stage.Add(body, Matrix4x4.CreateScale(1.5f) * Matrix4x4.CreateRotationY(-side * 0.15f) * Matrix4x4.CreateTranslation(place),
                [new Play(body.Clip(turn ? "win" : "idle"), Held % 1.6f + (turn ? 0 : i * 0.4f), 1), new Play(body.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
            _stage.Lamp(place + new Vector3(0, 24, 18), 50, Auras[i], 0.5f);
        }
        int y = Math.Max(122, h - 218), w = _view.Width - 60, half = (w - 4) / 2;
        if (_ui.Button(30, y, w, 28, _content.Text("play"), Ui.Gold)) { Play("tap"); _scene = Scene.Select; }
        if (_ui.Button(30, y + 32, w, 24, _content.Text("online"), Ui.Bright)) { Play("tap"); _scene = Scene.Online; }
        y += 28;
        if (_ui.Button(30, y + 32, half, 24, _content.Text("shop"))) { Play("tap"); _scene = Scene.Shop; }
        if (_ui.Button(34 + half, y + 32, half, 24, _content.Text("missions"))) { Play("tap"); _scene = Scene.Missions; }
        if (_ui.Button(30, y + 60, w, 24, _content.Text("options"))) { Play("tap"); _scene = Scene.Options; }
        if (_ui.Button(30, y + 90, w, 26, _content.Text("tune"), Ui.Bright)) { Play("tap"); OpenTune(Scene.Title); }
        _font.Center($"{_content.Text("chips")} {_profile.Chips}", mid, y + 124, Ui.Soft);
    }

    private void DrawSelect()
    {
        Backdrop(0, true);
        int mid = _view.Width / 2;
        _font.Center(_content.Text("choose"), mid, 8, Ui.Gold);
        _monster = Math.Min(_monster, _content.Monsters.Length - 1);
        int cell = (_view.Width - 8) / _content.Monsters.Length;
        for (int i = 0; i < _content.Monsters.Length; i++)
        {
            bool open = _profile.MonsterOpen(_content, _content.Monsters[i]);
            int x = 4 + i * cell;
            // An open frame, so the body behind it shows.
            Raylib.DrawRectangleLines(x, 22, cell - 2, 36, i == _monster ? Ui.Gold : Ui.Border);
            Show(_monsters[i][0], new(x + cell / 2f - 1, 53), 0.95f, i == _monster ? "walk" : "idle", 0.3f, open);
            if (_ui.Hit(x, 22, cell - 2, 36)) { Play("tap"); _monster = i; }
        }
        int floor = Math.Max(150, _view.Height - 172);
        Vector3 pedestal = _stage.OnFloor(new(mid, floor));
        float big = MathF.Min(3, (floor - 70) / 32f);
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
        int y = floor + 16;
        _font.Center(chosen.Name, mid, y, available ? Ui.Gold : Ui.Soft);
        y += 14;
        string about = available ? chosen.Text
            : _content.Text("unlockMonster") + " " + _content.Missions.FirstOrDefault(x => x.Id == chosen.Unlock)?.Name;
        foreach (string line in GameFont.Wrap(about, _view.Width - 16).Take(3)) { _font.Draw(line, 8, y, Ui.Bright); y += 10; }
        y += 3;
        if (ult is not null)
            foreach (string line in GameFont.Wrap($"{_content.Text("ultName")}: {ult.Name}. {ult.Text}", _view.Width - 16).Take(3)) { _font.Draw(line, 8, y, Ui.Gold); y += 10; }

        if (_ui.Button(64, _view.Height - 28, _view.Width - 72, 24, _content.Text("map") + " >>", available ? Ui.Gold : null) && available)
        {
            Play("tap");
            _scene = Scene.MapSelect;
        }
        BackButton();
    }

    private void DrawMapSelect()
    {
        int mid = _view.Width / 2, w = _view.Width;
        _font.Center(_content.Text("choose_map"), mid, 6, Ui.Gold);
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
                Ui.Box(w - 40 + d * 10, y + 20, 8, 8, _profile.IsCleared(map.Id, d) ? Ui.Gold : Ui.Panel, Ui.Border);
            _font.Draw(open ? map.ObjectiveName : _content.Text("locked"), 10, y + 20, Ui.Soft);
            if (_ui.Hit(6, y, w - 12, 34))
            {
                Play("tap");
                if (open) _map = i;
            }
        }

        if (!_profile.DifficultyOpen(_content, _map, _difficulty)) _difficulty = 0;
        int third = (w - 16) / 3;
        for (int d = 0; d < 3; d++)
        {
            bool open = _profile.DifficultyOpen(_content, _map, d);
            if (_ui.Button(6 + d * (third + 2), y + 2, third, 22, open ? _content.Difficulties[d].Name : "-", d == _difficulty ? Ui.Gold : null) && open)
                _difficulty = d;
        }
        y += 28;
        DifficultyDef chosen = _content.Difficulties[_difficulty];
        var about = GameFont.Wrap(chosen.Text, w - 12);
        if (chosen.Objective != 0) about.AddRange(GameFont.Wrap($"{_content.Text("objective")}: {_content.Maps[_map].ObjectiveName}", w - 12));
        else if (_content.Maps.Length > _map + 1 && !_profile.MapOpen(_content, _map + 1)) about.AddRange(GameFont.Wrap(_content.Text("unlockDiff"), w - 12));
        Raylib.DrawRectangle(4, y - 3, w - 8, Math.Min(4, about.Count) * 10 + 6, new Color((byte)8, (byte)10, (byte)28, (byte)173));
        foreach (string line in about.Take(4)) { _font.Draw(line, 6, y, Ui.Soft); y += 10; }

        y = _view.Height - 80;
        if (_ui.Button(8, y, w - 16, 22, $"{_content.Text("seed")} {_seed}"))
        {
            Play("tap");
            if (_platform.HasText)
                _platform.Ask(_content.Text("typeSeed"), _seed.ToString(), typed => { if (ulong.TryParse(typed.Trim(), out ulong s)) _seed = s % 1_000_000; });
            else _seed = (_seed * 7919 + (ulong)(_now * 1000) + 1) % 1_000_000;
        }
        y += 25;
        if (_ui.Button(8, y, w / 2 - 12, 22, _content.Text("manual"), _idle ? null : Ui.Gold)) _idle = false;
        if (_ui.Button(w / 2 + 4, y, w / 2 - 12, 22, _content.Text("idle"), _idle ? Ui.Gold : null)) _idle = true;
        if (_ui.Button(64, _view.Height - 28, w - 72, 24, _content.Text("play"), Ui.Gold)) { Play("tap"); StartRun(); }
        if (_ui.Button(8, _view.Height - 28, 52, 24, _content.Text("back"))) { Play("tap"); _scene = Scene.Select; }
    }

    private void DrawShop()
    {
        Header("shop");
        int y = 40, row = Math.Clamp((_view.Height - 72) / _content.Shop.Length, 26, 36);
        foreach (ShopDef item in _content.Shop)
        {
            int owned = _profile.Owned(item.Id);
            bool full = owned >= item.Costs.Length;
            bool affordable = !full && _profile.Chips >= item.Costs[owned];
            Ui.Box(6, y, _view.Width - 12, row - 2, Ui.Panel, affordable ? Ui.Gold : Ui.Border);
            _font.Draw($"{item.Name} {owned}/{item.Costs.Length}", 10, y + 2, Ui.Bright);
            _font.Draw(full ? _content.Text("max") : $"{item.Costs[owned]} {_content.Text("chips")}", 10, y + 13, affordable ? Ui.Gold : Ui.Soft);
            if (row >= 34) _font.Draw(item.Text, 10, y + 23, Ui.Soft);
            if (_ui.Hit(6, y, _view.Width - 12, row - 2) && _profile.Buy(item))
            {
                Play("level");
                Persist();
            }
            y += row;
        }
        BackButton();
    }

    private void DrawMissions()
    {
        Header("missions");
        int y = 40;
        foreach (MissionDef mission in _content.Missions)
        {
            bool done = _profile.Missions.Contains(mission.Id);
            var lines = GameFont.Wrap(mission.Name, _view.Width - 20);
            int height = lines.Count * 10 + 14;
            if (y + height > _view.Height - 30) break;
            Ui.Box(6, y, _view.Width - 12, height - 1, Ui.Panel, done ? Ui.Gold : Ui.Border);
            int line = y + 2;
            foreach (string text in lines) { _font.Draw(text, 10, line, Ui.Bright); line += 10; }
            _font.Draw(done ? _content.Text("done") : $"+{mission.Reward} {_content.Text("chips")}", 10, line, done ? Ui.Gold : Ui.Soft);
            y += height + 1;
        }
        BackButton();
    }

    private void DrawOptions()
    {
        Header("options");
        int w = _view.Width - 24;
        string State(bool on) => _content.Text(on ? "on" : "off");
        if (_ui.Button(12, 44, w, 23, $"{_content.Text("sound")}: {State(!_profile.Muted)}")) { _profile.Muted = !_profile.Muted; Persist(); Play("tap"); }
        if (_ui.Button(12, 69, w, 23, $"{_content.Text("music")}: {State(!_profile.NoMusic)}")) { _profile.NoMusic = !_profile.NoMusic; Persist(); }
        if (_ui.Button(12, 94, w, 23, $"{_content.Text("numbers")}: {State(!_profile.HideNumbers)}")) { _profile.HideNumbers = !_profile.HideNumbers; Persist(); }
        if (_ui.Button(12, 119, w, 23, $"{_content.Text("shake")}: {State(!_profile.NoShake)}")) { _profile.NoShake = !_profile.NoShake; Persist(); }
        if (_ui.Button(12, 144, w, 23, $"{_content.Text("stick")}: {_content.Text(_profile.FixedStick ? "stickFixed" : "stickFree")}")) { _profile.FixedStick = !_profile.FixedStick; Persist(); }
        if (_ui.Button(12, 169, w, 23, $"{_content.Text("debug")}: {State(_debug)}")) { _debug = !_debug; _profile.Debug = _debug; Persist(); }
        string rate = _profile.FrameLimit == 0 ? _content.Text("fpsFree") : $"{_profile.FrameLimit}";
        if (_ui.Button(12, 194, w, 23, $"{_content.Text("fps")}: {rate}")) { _profile.FrameLimit = FramePacer.After(_profile.FrameLimit); Persist(); Play("tap"); }
        string full = !_platform.HasFullscreen ? _content.Text("missing") : State(_platform.Fullscreen);
        if (_ui.Button(12, 219, w, 23, $"{_content.Text("fullscreen")}: {full}") && _platform.HasFullscreen)
        {
            _platform.Fullscreen = !_platform.Fullscreen;
            Play("tap");
            Persist();
        }
        if (_ui.Button(12, 254, w, 23, _content.Text(_confirmReset ? "resetConfirm" : "reset"), _confirmReset ? Color.Red : null))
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
        int width = _view.Width - 16;
        var cards = new List<(Card Card, List<string> Title, List<string> Text, int Height)>();
        foreach (Card card in decision.Cards)
        {
            var title = GameFont.Wrap(card.Title, width - 12);
            var text = card.Text.Length == 0 ? [] : GameFont.Wrap(card.Text, width - 12);
            int extra = card.Rarity >= 0 || card.Kind is CardKind.NewPower ? 1 : 0;
            cards.Add((card, title, text, Math.Max(30, 10 + (title.Count + text.Count + extra) * 10)));
        }
        bool tools = decision.LevelUp && (sim.Rules.CanReroll || sim.Rules.CanSkip || sim.Rules.CanBan);
        int total = cards.Sum(c => c.Height + 6) + (tools ? 26 : 0);
        // Stacked in the lower part of the screen, within reach of one thumb.
        int y = Math.Max(52, _view.Height - total - 30);
        Ui.Box(8, y - 22, width, 18, Ui.Panel, Ui.Gold);
        _font.Center((_banning ? _content.Text("banPick") : decision.Title)
            + (InCoop ? $"  {Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.DecisionSeconds - sim.Player.DecisionAge))}s" : ""), _view.Width / 2, y - 19, Ui.Gold);
        // A short guard so a thumb already on the screen does not pick by accident.
        bool armed = _now - _decisionOpened > 0.35;
        for (int i = 0; i < cards.Count; i++)
        {
            (Card card, List<string> title, List<string> text, int height) = cards[i];
            Color color = card.Rarity >= 0 ? RarityColors[card.Rarity] : card.Kind == CardKind.NewPower ? Ui.Gold : Ui.Border;
            Ui.Box(8, y, width, height, Ui.Panel, color);
            int line = y + 5;
            foreach (string t in title) { _font.Draw(t, 14, line, Ui.Bright); line += 10; }
            foreach (string t in text) { _font.Draw(t, 14, line, Ui.Soft); line += 10; }
            if (card.Kind is CardKind.NewPower) _font.Draw(_content.Text("new"), 14, line, Ui.Gold);
            else if (card.Rarity >= 0) _font.Draw(_content.Text("r" + card.Rarity), 14, line, color);
            if (armed && _ui.Hit(8, y, width, height))
            {
                Play("tap");
                if (_banning) { _banning = false; Do(sim, CommandKind.Ban, i); }
                else
                {
                    Do(sim, CommandKind.Choose, i);
                }
                return;
            }
            y += height + 6;
        }
        if (!tools) return;
        int third = (width - 4) / 3;
        if (sim.Rules.CanReroll && _ui.Button(8, y, third + 12, 22, $"R ${sim.RerollCost}") && armed) Do(sim, CommandKind.Reroll);
        if (sim.Rules.CanSkip && _ui.Button(8 + third + 14, y, third - 12, 22, _content.Text("skip")) && armed) Do(sim, CommandKind.Skip);
        if (sim.Rules.CanBan && _ui.Button(8 + 2 * third + 4, y, third, 22, _content.Text("ban"), _banning ? Color.Red : null) && armed) _banning = !_banning;
    }

    private void DrawPause()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        DrawWorld(sim, InCoop ? _coop!.Alpha : 1);
        int mid = _view.Width / 2, y = 30;
        Ui.Box(8, y - 8, _view.Width - 16, _view.Height - y - 8, Ui.Panel, Ui.Border);
        _font.Center(_content.Text(InCoop ? "pauseCoop" : "pause"), mid, y, Ui.Gold);
        y += 18;
        foreach (PowerSlot slot in sim.Player.Powers)
            _font.Draw($"{slot.Def.Name} {_content.Text("level")}{slot.Level}", 16, y += 11, Ui.Bright);
        y += 6;
        foreach ((ProtocolDef p, int level) in sim.Player.Protocols)
            _font.Draw($"{p.Name} {_content.Text("level")}{level}", 16, y += 11, Ui.Soft);
        y += 6;
        foreach (IGrouping<string, ModuleDef> group in sim.Player.Modules.GroupBy(m => m.Name))
            if (y < _view.Height - 140) _font.Draw($"{group.Key} x{group.Count()}", 16, y += 11, Ui.Soft);

        int bottom = _view.Height - 122;
        if (sim.Idle && _ui.Button(24, bottom, _view.Width - 48, 24, _content.Text("style" + sim.Autopilot.Style)))
            Do(sim, CommandKind.Style, (sim.Autopilot.Style + 1) % 3);
        if (_ui.Button(24, bottom + 30, _view.Width - 48, 28, _content.Text("resume"), Ui.Gold)) { _scene = Scene.Play; _clock.Reset(); }
        if (_ui.Button(24, bottom + 64, _view.Width - 48, 24, _content.Text("quit")))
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
        int mid = _view.Width / 2, y = _view.Height / 6;
        bool won = sim.Victorious;
        y = 16;
        int top = y;
        y += 12; // room for the monster between the title and the numbers
        Ui.Box(8, y + 59, _view.Width - 16, _view.Height - 157, Ui.Panel, won ? Ui.Gold : Ui.Border);
        _font.Center(_content.Text(won ? "win" : "lose"), mid, top, won ? Ui.Gold : Ui.Bright);
        _font.Center($"{sim.Area.Name} - {sim.Difficulty.Name}", mid, top + 12, Ui.Soft);
        Show(_monsters[KindOf(sim)][FormOf(sim)], new(mid, y + 57), 1.15f, won ? "win" : "lose", MathF.Sin((float)_now) * 0.4f);
        _font.Center($"{_content.Text("time")} {Clock(sim.TotalTime)}", mid, y + 62, Ui.Bright);
        _font.Center($"{_content.Text("kills")} {sim.Player.Kills}", mid, y + 74, Ui.Bright);
        _font.Center($"{_content.Text("levelLabel")} {sim.Player.Level}", mid, y + 86, Ui.Bright);
        if (sim.ObjectiveRequired)
            _font.Center($"{_content.Text("objective")} {sim.ObjectiveDone}/{sim.ObjectiveTotal}", mid, y + 98, sim.ObjectiveMet ? Ui.Gold : Ui.Soft);
        _font.Center($"{_content.Text("seed")} {sim.Seed}", mid, y + 110, Ui.Soft);
        _font.Center($"+{_earned} {_content.Text("chips")}", mid, y + 124, Ui.Gold);
        int line = y + 140;
        if (sim.Coop) DrawTeamResult(sim, line);
        else _font.Center(_content.Text("damageBy"), mid, line, Ui.Soft);
        if (!sim.Coop) foreach ((string id, float damage) in sim.DamageBy.OrderByDescending(d => d.Value).Take(Math.Max(0, (_view.Height - 80 - line) / 10 - 1)))
        {
            string name = id == "ult" ? sim.Ult.Name : _content.Powers.FirstOrDefault(p => p.Id == id)?.Name ?? id;
            _font.Draw($"{name} {(int)damage}", 16, line += 10, Ui.Bright);
        }
        if (InCoop)
        {
            // The host takes the group back to the room; the guests follow.
            bool open = _coop!.Stage != CoopStage.Closed && !_coop.Solo, back = open && _coop.CanReturn;
            if (open && _ui.Button(14, _view.Height - 62, _view.Width - 28, 28, _content.Text(back ? "backToRoom" : _coop.IsHost ? "waitReady" : "waitHost"), back ? Ui.Gold : null) && back)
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
        else if (_ui.Button(30, _view.Height - 62, _view.Width - 60, 28, _content.Text("again"), Ui.Gold)) StartRun();
        if (_ui.Button(30, _view.Height - 30, _view.Width - 60, 24, _content.Text("menu"))) { LeaveRoom(); _scene = Scene.Title; }
    }

    private static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
