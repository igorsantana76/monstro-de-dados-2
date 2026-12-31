using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// The moment before the cards: a short draw in the colour of the best rarity that is coming. Only for the eyes: what comes was already
// decided by the simulation, so nothing here can change a run or differ between phones.
public sealed partial class GameApp
{
    private const int ReelRow = 30;            // from one icon of a reel to the next
    private const float ReelTurns = 13;        // icons that pass before the first reel stops
    private sealed class RevealState
    {
        public double Until;
        public float Seconds, Speed = 1; // how long it is, and how many times faster it runs since a touch
        public long DealtAt = -1;
        public int Luck, Lit, Ticks;
        public bool Told;
        public float? Held;               // for checks: the draw stands still at this moment
        public Decision? Shown;
        public Decision? LitDecision;
        public readonly List<string[]> Reels = [];
    }
    private readonly RevealState[] _reveal = [.. Enumerable.Range(0, CoopSession.MaxPlayers).Select(_ => new RevealState())];

    private int LocalSeats => InCoop ? _coop!.LocalCount : 1;
    private RevealState RevealOf(int local) => _reveal[Math.Clamp(local, 0, CoopSession.MaxPlayers - 1)];

    /// <summary>How far into the draw we are, in its own seconds.</summary>
    private float RevealAge(int local)
    {
        RevealState r = RevealOf(local);
        return r.Held ?? r.Seconds - (float)(r.Until - _now) * r.Speed;
    }

    private bool RevealingAt(int local)
    {
        RevealState r = RevealOf(local);
        return r.Held is not null || _now < r.Until;
    }

    /// <summary>Any local seat still in its draw; true for the single-player screen as before.</summary>
    public bool Revealing
    {
        get
        {
            for (int local = 0; local < LocalSeats; local++) if (RevealingAt(local)) return true;
            return false;
        }
    }

    private void ResetReveal(int local)
    {
        RevealState r = RevealOf(local);
        (r.Until, r.Seconds, r.Speed, r.DealtAt) = (0, 0, 1, -1);
        (r.Luck, r.Lit, r.Ticks, r.Told, r.Held, r.Shown, r.LitDecision) = (0, 0, 0, false, null, null, null);
        r.Reels.Clear();
    }

    private void ResetAllReveals() { for (int local = 0; local < CoopSession.MaxPlayers; local++) ResetReveal(local); }

    /// <summary>New cards are here for one seat: decides how long to make that person wait for them.</summary>
    private void OpenReveal(Simulation sim, Decision decision, int local)
    {
        Graphics g = _content.Graphics;
        RevealState r = RevealOf(local);
        // Dealt again while the run stands still, as by Recarregar: half the wait.
        bool again = r.Shown is { LevelUp: true } && decision.LevelUp && r.DealtAt == sim.StepCount;
        (r.Shown, r.DealtAt) = (decision, sim.StepCount);
        r.Luck = decision.Luck(sim.CardRules);
        float seconds = r.Luck < 0 ? 0 : (g.RevealMin + (g.RevealMax - g.RevealMin) * r.Luck / 4) * (again ? 0.5f : 1);
        (r.Seconds, r.Speed) = (seconds, 1);
        r.Until = _decisionOpenedAt[local] = _now + seconds;
        (r.Lit, r.Ticks, r.Told, r.Held) = (-1, 0, false, null);
        _ui.Relight();
        bool quiet = false;
        for (int other = 0; other < LocalSeats; other++) if (other != local && MathF.Abs(RevealOf(other).Seconds - seconds) < 0.001f && MathF.Abs((float)(RevealOf(other).Until - _now) - seconds) < 0.05f) quiet = true;
        if (!quiet) Play(decision.Chest ? "chest" : decision.LevelUp ? "level" : "cards");
        r.Reels.Clear();
        if (seconds <= 0 || decision.Chest) return;
        string[] pool = PoolOf(sim, decision);
        for (int i = 0; i < decision.Cards.Length; i++)
        {
            // What passes by is only for show; the last one is the card itself.
            var reel = new string[(int)ReelTurns + i * 5 + 1];
            for (int k = 0; k < reel.Length; k++) reel[k] = pool[(int)(Chance(k, i, r.Luck + (int)sim.StepCount) * pool.Length) % pool.Length];
            reel[^1] = IconOf(sim, decision.Cards[i]);
            r.Reels.Add(reel);
        }
    }

    /// <summary>Everything that could have come.</summary>
    private string[] PoolOf(Simulation sim, Decision decision) => decision.Cards[0].Kind switch
    {
        CardKind.Stat => [.. _content.Statues.Select(u => "stat_" + u.Stat)],
        CardKind.Module => [.. _content.Modules.Select(m => "module_" + m.Id)],
        CardKind.Evolve => [.. decision.Cards.Select(c => IconOf(sim, c))],
        _ => [.. _content.Powers.Select(p => "power_" + p.Id), .. _content.Protocols.Select(p => "protocol_" + p.Id)],
    };

    private void DrawReveal(Simulation sim, Decision decision, int local)
    {
        Graphics g = _content.Graphics;
        RevealState r = RevealOf(local);
        if (RevealAge(local) > g.RevealTap && _ui.TakeTap())
        {
            // A touch never cuts the draw short: all that is left of it runs, much faster.
            _tapHeard = true;
            if (r.Speed <= 1)
            {
                r.Until = _decisionOpenedAt[local] = _now + (r.Until - _now) / g.RevealSpeed;
                r.Speed = g.RevealSpeed;
            }
        }
        float seconds = r.Seconds, age = RevealAge(local), t = Math.Clamp(age / MathF.Max(0.01f, seconds), 0, 1);
        // The colour climbs from Comum to the best that is coming, and stays there for the last part.
        float climb = Math.Clamp(t / (1 - g.RevealHold), 0, 1);
        int tier = Math.Min(r.Luck, (int)(climb * (r.Luck + 1)));
        if (tier != r.Lit)
        {
            if (tier > 0) { Play("select", GemSteps[tier]); _shake = MathF.Max(_shake, 0.08f + tier * 0.03f); }
            r.Lit = tier;
        }
        bool settled = climb >= 1;
        if (settled) Result();
        float flash = settled ? MathF.Max(0, 1 - (t - (1 - g.RevealHold)) / 0.12f) : 0, open = Ease(Math.Clamp(age / 0.18f, 0, 1));
        Color color = RarityColors[tier];
        bool wide = _view.Wide;
        var middle = new Vector2(_view.Width / 2f, _view.Height * (wide ? 0.55f : 0.5f));
        int cards = r.Reels.Count, across = cards * (SlotSize + 8) - 8;
        float hole = decision.Chest ? 46 : MathF.Max(30, across / 2f);

        Rays(middle, hole, color, open, (settled ? 1 : 0.7f) * (0.4f + 0.15f * tier), flash, g);
        if (decision.Chest) ShakeChest(decision, middle, t, settled, color, local);
        else DrawReels(middle, across, t, color, flash, local);

        // What it is, once it is known.
        if (settled)
        {
            string name = _content.Text("r" + r.Luck);
            int width = GameFont.Width(name) + 16, top = (int)middle.Y + (decision.Chest ? 40 : 30);
            Ui.Box((int)middle.X - width / 2, top, width, 17, Ui.Panel, color);
            _font.Center(name, (int)middle.X, top + 3, color);
            if (r.Luck >= 3) Confetti(middle, (t - (1 - g.RevealHold)) * seconds, color);
        }

        // Heard once, as the colour settles.
        void Result()
        {
            if (r.Told || r.Held is not null) return;
            r.Told = true;
            Play(r.Luck >= 3 ? "jackpot" : "reveal", r.Luck >= 3 ? 0 : r.Luck * 2);
        }
    }

    /// <summary>The same draw in a compact panel for one local seat among several, without covering the others.</summary>
    private void DrawCompactReveal(Simulation sim, int local, Decision decision, Rectangle area)
    {
        RevealState r = RevealOf(local);
        Graphics g = _content.Graphics;
        if (RevealAge(local) > g.RevealTap && _ui.TakeTap())
        {
            _tapHeard = true;
            if (r.Speed <= 1)
            {
                r.Until = _decisionOpenedAt[local] = _now + (r.Until - _now) / g.RevealSpeed;
                r.Speed = g.RevealSpeed;
            }
        }
        float seconds = r.Seconds, age = RevealAge(local), t = Math.Clamp(age / MathF.Max(0.01f, seconds), 0, 1);
        float climb = Math.Clamp(t / (1 - g.RevealHold), 0, 1);
        int tier = Math.Min(r.Luck, (int)(climb * (r.Luck + 1)));
        if (tier != r.Lit) { if (tier > 0) Play("select", GemSteps[tier]); r.Lit = tier; }
        Color color = RarityColors[Math.Clamp(tier, 0, RarityColors.Length - 1)];
        Color seat = PlayerColors[sim.Player.Index % PlayerColors.Length];
        int ax = (int)area.X, ay = (int)area.Y, aw = (int)area.Width, ah = (int)area.Height;
        Ui.Box(ax, ay, aw, ah, Ui.Panel with { A = 240 }, seat);
        int cx = ax + aw / 2, cy = ay + ah / 2;
        string head = $"{sim.Player.Index + 1} {sim.Player.Name}";
        _font.Draw(GameFont.Clip(head, aw - 8), ax + 4, ay + 3, seat);
        Raylib.DrawRectangle(ax + 4, ay + ah - 6, Math.Max(1, (aw - 8) * (int)(climb * 100) / 100), 2, color);
        int size = Math.Clamp(Math.Min(aw, ah) / 3, 10, 24);
        if (decision.Cards.Length > 0) Icon(IconOf(sim, decision.Cards[Math.Min(decision.Cards.Length - 1, (int)(t * decision.Cards.Length))]), cx - size / 2, cy - size / 2 - 2, null, size: size);
        string name = _content.Text("r" + Math.Clamp(r.Luck, 0, 4));
        _font.Center(GameFont.Clip(name, aw - 8), cx, ay + ah - 18, color);
        if (climb >= 1 && !r.Told) { r.Told = true; Play(r.Luck >= 3 ? "jackpot" : "reveal", r.Luck >= 3 ? 0 : r.Luck * 2); }
    }

    /// <summary>Darkness around, and turning rays of light that leave the middle free.</summary>
    private void Rays(Vector2 middle, float hole, Color color, float open, float power, float flash, Graphics g)
    {
        float far = new Vector2(_view.Width, _view.Height).Length();
        const int sides = 40;
        Color none = new(8, 8, 24, 0), dark = none with { A = (byte)(255 * g.RevealDim * open) };
        for (int i = 0; i < sides; i++)
        {
            Vector2 a = Way(i * MathF.Tau / sides), b = Way((i + 1) * MathF.Tau / sides);
            Quad(middle + a * hole, middle + b * hole, middle + a * hole * 2.4f, middle + b * hole * 2.4f, none, dark);
            Quad(middle + a * hole * 2.4f, middle + b * hole * 2.4f, middle + a * far, middle + b * far, dark, dark);
        }
        const int rays = 14;
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < rays; i++)
            {
                float turn = (float)_now * (layer == 0 ? 0.5f : -0.34f) + (i + layer * 0.5f) * MathF.Tau / rays, half = layer == 0 ? 0.1f : 0.06f;
                float reach = (hole + far * (layer == 0 ? 0.36f : 0.5f)) * open;
                Color bright = color with { A = (byte)Math.Clamp(255 * g.RevealRays * power * open * (1 + flash), 0, 255) };
                Quad(middle + Way(turn - half) * hole, middle + Way(turn + half) * hole, middle + Way(turn - half) * reach, middle + Way(turn + half) * reach, bright, color with { A = 0 });
            }
        if (flash > 0) Raylib.DrawRing(middle, hole + (1 - flash) * 60, hole + 3 + (1 - flash) * 66, 0, 360, 48, color with { A = (byte)(230 * flash) });
    }

    private static Vector2 Way(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    /// <summary>Four corners, the first two in one colour and the last two in another.</summary>
    private static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color near, Color away)
    {
        Rlgl.Begin(DrawMode.Triangles);
        // Turned the other way, the back of it would not be drawn.
        Point(a, near); Point(b, near); Point(d, away);
        Point(a, near); Point(d, away); Point(c, away);
        Rlgl.End();

        static void Point(Vector2 at, Color color) { Rlgl.Color4ub(color.R, color.G, color.B, color.A); Rlgl.Vertex2f(at.X, at.Y); }
    }

    /// <summary>One window per card, whose icons run past ever slower and stop from left to right.</summary>
    private void DrawReels(Vector2 middle, int across, float t, Color color, float flash, int local)
    {
        RevealState r = RevealOf(local);
        int left = (int)middle.X - across / 2, top = (int)middle.Y - SlotSize / 2, turns = 0;
        float running = 1 - _content.Graphics.RevealHold;
        for (int i = 0; i < r.Reels.Count; i++)
        {
            string[] reel = r.Reels[i];
            // The last stops as the colour settles.
            float end = running * (0.7f + 0.3f * (i + 1) / r.Reels.Count), part = Math.Clamp(t / end, 0, 1), rest = 1 - part;
            float at = (reel.Length - 1) * (1 - rest * rest * rest);
            int x = left + i * (SlotSize + 8), first = (int)at;
            turns += first;
            bool stopped = part >= 1;
            Ui.Box(x - 3, top - 7, SlotSize + 6, SlotSize + 14, Ui.Panel, stopped ? color : Ui.Border);
            Raylib.DrawRectangle(x, top - 5, SlotSize, SlotSize + 10, SlotFill);
            // Only what is inside the window shows.
            Raylib.BeginScissorMode(x * _view.Scale, (top - 5) * _view.Scale, SlotSize * _view.Scale, (SlotSize + 10) * _view.Scale);
            for (int k = first; k <= Math.Min(first + 1, reel.Length - 1); k++)
            {
                SpriteInfo icon = _icons.Find(reel[k]) ?? _icons.Get(NoIcon);
                _icons.DrawSized(icon, x + 2, top + 2 + (at - k) * ReelRow, IconSize, Color.White);
            }
            Raylib.EndScissorMode();
            if (stopped && flash > 0) Raylib.DrawRectangle(x, top - 5, SlotSize, SlotSize + 10, color with { A = (byte)(140 * flash) });
        }
        if (turns != r.Ticks && r.Held is null) { r.Ticks = turns; Play("tick", t * 7); }
    }

    /// <summary>The chest trembles more and more, and opens when the colour settles.</summary>
    private void ShakeChest(Decision decision, Vector2 middle, float t, bool settled, Color color, int local)
    {
        RevealState r = RevealOf(local);
        Model3D body = ChestOf(decision);
        float running = 1 - _content.Graphics.RevealHold, seconds = r.Seconds, beat = Math.Clamp(t / running, 0, 1);
        int turns = (int)(beat * beat * 14);
        if (!settled && turns != r.Ticks) { r.Ticks = turns; Play("tick", beat * 7); }
        float size = 1.15f + 0.25f * beat + (settled ? 0.1f : 0);
        Vector2 feet = middle + new Vector2(settled ? 0 : MathF.Sin(t * 90) * 2.2f * beat, 16);
        StandChest(body, feet, size, settled ? "open" : "rattle", settled ? (t - running) * seconds : t * seconds * (0.6f + beat), color, settled ? 1.6f : 0.4f + beat * 0.7f);
    }

    private Model3D ChestOf(Decision decision) => decision.Title == _content.Text("bossChest") ? _bossChest : _chest;

    /// <summary>The chest in front of the view, lit by what is inside.</summary>
    private void StandChest(Model3D body, Vector2 feet, float size, string action, float seconds, Color color, float light)
    {
        float unit = _stage.UnitsPerPixel(ChestDepth);
        // Turned to the camera and seen a little from above, whatever way the camera looks.
        Matrix4x4 world = Matrix4x4.CreateScale(size * 1.7f * unit) * Matrix4x4.CreateRotationY(-0.35f) * Matrix4x4.CreateRotationX(0.42f) * _stage.Facing;
        world.Translation = _stage.OnScreen(feet, _stage.FocusDepth - ChestDepth);
        _stage.Add(body, world, [new Play(body.Clip(action), seconds, 1)], new Look(Color.White, 0, 0.1f * light));
        _stage.Lamp(_stage.OnScreen(feet - new Vector2(0, 26), _stage.FocusDepth - ChestDepth * 0.9f), 60 * unit, color, light);
    }

    /// <summary>Pieces that jump out for a great prize.</summary>
    private void Confetti(Vector2 from, float age, Color color)
    {
        for (int i = 0; i < 46; i++)
        {
            float turn = Chance(i, 1, 7) * MathF.Tau, speed = 60 + Chance(i, 2, 7) * 150;
            Vector2 at = from + Way(turn) * speed * age * new Vector2(1, 0.8f) + new Vector2(0, -60 * age + 190 * age * age);
            float side = 2 + Chance(i, 3, 7) * 2, flat = MathF.Abs(MathF.Sin(age * 9 + i));
            Color piece = i % 3 == 0 ? Color.White : i % 3 == 1 ? color : Ui.Gold;
            Raylib.DrawRectangleRec(new Rectangle(at.X, at.Y, side, 0.6f + side * flat), piece);
        }
    }

    /// <summary>What was inside: all of it is taken together.</summary>
    private void DrawChest(Simulation sim, Decision decision, int local)
    {
        RevealState rs = RevealOf(local);
        int columns = _view.Wide && decision.Cards.Length > 1 ? 2 : 1, full = Math.Min(_view.Width - 16, columns * 190), width = (full - (columns - 1) * 6) / columns, left = (_view.Width - full) / 2;
        int words = width - 14 - SlotSize, rows = (decision.Cards.Length + columns - 1) / columns;
        var lines = decision.Cards.Select(c => GameFont.Wrap(c.Text, words)).ToArray();
        var titles = decision.Cards.Select(c => GameFont.Wrap(c.Title, words)).ToArray();
        // Each row is as tall as its tallest card. In two columns, an odd number of cards leaves a place for the button.
        int[] heights = [.. Enumerable.Range(0, rows).Select(r => Enumerable.Range(r * columns, columns).Where(i => i < lines.Length)
            .Max(i => Math.Max(SlotSize + 8, 8 + (titles[i].Count + lines[i].Count + (decision.Cards[i].Rarity >= 0 ? 1 : 0)) * 10)))];
        bool beside = columns == 2 && decision.Cards.Length % 2 == 1;
        int total = 22 + heights.Sum(h => h + 5) + (beside ? 0 : 28), y = Math.Max(_view.Wide ? 26 : 34, _view.Wide ? (_view.Height - total) / 2 + 14 : _view.Height - total - 12);
        // Upright there is room for the open chest over what it gave.
        if (y > 34 + 84) StandChest(ChestOf(decision), new(_view.Width / 2f, y - 16), 1.2f, "open", 9, RarityColors[Math.Max(0, rs.Luck)], 1.2f);
        Ui.Box(left, y, full, 18, Ui.Panel, Ui.Gold);
        string clock = InCoop ? $"  {Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.DecisionSeconds - sim.Player.DecisionAge))}s" : "";
        _font.Center((InCoop ? $"{sim.Player.Index + 1} " : "") + decision.Title + clock, _view.Width / 2, y + 3, Ui.Gold);
        y += 22;
        if (decision != rs.LitDecision) { rs.LitDecision = decision; _ui.Relight(); }
        bool armed = _now - _decisionOpenedAt[local] > 0.35, taken = false;
        for (int i = 0; i < decision.Cards.Length; i++)
        {
            Card card = decision.Cards[i];
            Color color = card.Rarity >= 0 ? RarityColors[card.Rarity] : Ui.Gold;
            int row = i / columns, height = heights[row], x = left + i % columns * (width + 6), top = y + heights.Take(row).Sum(h => h + 5), line = top + 4;
            Ui.Box(x, top, width, height, Ui.Panel, color);
            IconSlot(IconOf(sim, card), x + 4, top + (height - SlotSize) / 2, color);
            foreach (string t in titles[i]) { _font.Draw(t, x + 8 + SlotSize, line, Ui.Bright); line += 10; }
            foreach (string t in lines[i]) { _font.Draw(t, x + 8 + SlotSize, line, Ui.Soft); line += 10; }
            if (card.Rarity >= 0) _font.Draw(_content.Text("r" + card.Rarity), x + 8 + SlotSize, line, color);
            taken |= _ui.Hit(x, top, width, height, main: i == (decision.Cards.Length - 1) / 2) && armed;
        }
        y += heights.Sum(h => h + 5);
        taken |= _ui.Button(beside ? left + width + 6 : left, beside ? y - heights[^1] - 5 : y, beside ? width : full, beside ? heights[^1] : 24, _content.Text("chestTake"), Ui.Gold) && armed;
        if (!taken) return;
        Play("pick");
        Do(sim, CommandKind.Choose);
    }

    /// <summary>Well in front of the hero, with either camera.</summary>
    private float ChestDepth => _stage.FocusDepth * 0.4f;

    /// <summary>For automated checks: opens a draw of a kind, and holds it at this many seconds; more than it lasts shows the cards, and without one it runs its course.</summary>
    public void Deal(string kind, float? hold = null)
    {
        if (_sim is not { } sim) return;
        sim.Decision = null;
        // Offers that ask for something find it: Fichas, and modules to copy.
        if (kind is "download" or "zip" or "copier") sim.Player.Bits = Offers.ZipPrice(sim) * 2;
        if (kind == "copier") sim.Player.Modules.AddRange(_content.Modules.Where(m => m.Rarity < 2 && m.Stat is not ("revive" or "count")));
        Structure tower = sim.Map.Structures.First(s => s.Kind == StructureKind.Statue);
        sim.Decision = kind switch
        {
            "level" => Offers.LevelUp(sim),
            "tower" => Offers.Statue(sim, tower),
            "seller" => Offers.Seller(sim, tower),
            "npc" => Offers.Npc(sim, tower),
            "mining" => Offers.Mining(sim, tower),
            "download" => Offers.Download(sim, tower),
            "quarantine" => Offers.Quarantine(sim, tower),
            "pirate" => Offers.Pirate(sim, tower),
            "zip" => Offers.Zip(sim, tower),
            "copier" => Offers.Copier(sim, tower),
            "curse" => Offers.Curse(sim, 0.15f),
            _ => null,
        };
        if (kind == "module") Offers.FreeModule(sim);
        if (kind is "chest" or "boss") Offers.OpenChest(sim, kind == "boss" ? 1 : 0);
        OpenReveal(sim, sim.Decision!, 0);
        if (hold is not { } at) return;
        RevealState r = RevealOf(0);
        if (at < r.Seconds) r.Held = at; else r.Until = _decisionOpenedAt[0] = _now;
    }
}
