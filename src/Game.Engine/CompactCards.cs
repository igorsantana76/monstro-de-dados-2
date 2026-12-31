using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

// Compact, simultaneous card panels for the local seats of one device. Each seat has a stable region on the screen edge.
public sealed partial class GameApp
{
    /// <summary>The steady rectangle of one local seat's compact panel; split view clips it to its own half.</summary>
    private Rectangle CompactRegion(int local, int count, Rectangle? screen = null)
    {
        Rectangle full = screen ?? new Rectangle(0, 0, _view.Width, _view.Height);
        int w = (int)full.Width, h = (int)full.Height;
        bool wide = _view.Wide || w > h * 1.3f;
        int cols, rows, areaH;
        if (wide)
        {
            // One column on each side edge, leaving the middle for the heroes; rows fill each column from the top.
            rows = Math.Max(1, (count + 1) / 2);
            int sideW = Math.Min(110, Math.Max(64, w * 32 / 100));
            int sideCellH = Math.Max(1, h / rows);
            int col = count <= 1 ? 0 : local / rows, row = local % rows;
            if (row >= rows) return new Rectangle();
            int x = (int)full.X + (col == 0 ? 0 : w - sideW), y = (int)full.Y + row * sideCellH;
            return new Rectangle(x + 1, y + 1, Math.Max(1, sideW - 2), Math.Max(1, sideCellH - 2));
        }
        if (count <= 2)
        {
            cols = 2; rows = 1; areaH = Math.Min(h, 150);
        }
        else if (count <= 4)
        {
            cols = 2; rows = 2; areaH = Math.Min(h, 160);
        }
        else
        {
            cols = 2; rows = (count + 1) / 2; areaH = Math.Min(h, Math.Max(220, h * 7 / 10));
        }
        int cellW = Math.Max(1, w / cols), cellH = Math.Max(1, areaH / rows);
        int top = h - rows * cellH;
        int col2 = local % cols, row2 = local / cols;
        if (row2 >= rows) return new Rectangle();
        int x2 = (int)full.X + col2 * cellW, y2 = (int)full.Y + top + row2 * cellH;
        return new Rectangle(x2 + 1, y2 + 1, Math.Max(1, cellW - 2), Math.Max(1, cellH - 2));
    }

    /// <summary>How much of each side of the shared screen the open cards take, for the controls of who goes on playing.</summary>
    private (int Left, int Right, int Below) PanelRoom()
    {
        if (!InCoop || _coop!.LocalCount < 2 || SplitActive || _sim is not { } sim) return default;
        (int left, int right, int below) = (0, 0, 0);
        int count = _coop.LocalCount;
        bool wide = _view.Wide || _view.Width > _view.Height * 1.3f;
        for (int local = 0; local < count; local++)
        {
            if (!SeatDecisionOpen(sim, local, out _)) continue;
            Rectangle r = CompactRegion(local, count);
            if (!wide) below = Math.Max(below, _view.Height - (int)r.Y);
            else if (r.X < _view.Width / 2f) left = Math.Max(left, (int)(r.X + r.Width));
            else right = Math.Max(right, _view.Width - (int)r.X);
        }
        return (left, right, below);
    }

    /// <summary>While somebody on this device chooses, the panel of the run gives its room to the cards and keeps what the others need: the clock and their health. There is no pause, which would hide the cards.</summary>
    private void DrawBesideCards(Simulation sim, int count)
    {
        bool wide = _view.Wide || _view.Width > _view.Height * 1.3f;
        int side = wide ? (int)CompactRegion(0, count).Width + 3 : 0, left = side + 3, right = _view.Width - side - 3;
        float time = (sim.Formatting ? sim.FormatStart : sim.RunLength + sim.WaitedForBoss) - sim.Time;
        string clock = Clock(sim.Surviving ? sim.Time : MathF.Abs(time));
        PixelFont.Draw(clock, (left + right - PixelFont.Width(clock)) / 2, 5, _view.Scale, sim.Surviving || time < 0 ? Danger : time < 60 ? Ui.Gold : Color.White, _ui.Probe);
        int y = 9 + PixelFont.Height;
        for (int local = 0; local < count; local++)
        {
            if (SeatDecisionOpen(sim, local, out _)) continue;
            PlayerState p = sim.Players[_coop!.Slot + local];
            const int bar = 40;
            _font.Draw(GameFont.Clip(Called(p), Math.Max(12, right - left - bar - 6)), left, y, p.Away ? Ui.Soft : PlayerColors[p.Index % PlayerColors.Length]);
            float health = p.Downed ? p.Rescue / sim.Content.Coop.ReviveSeconds : p.Hp / (p.Monster.MaxHp + p.Stats["maxHp"]);
            Bar(right - bar, y + 4, bar, health, p.Downed ? Danger : new Color(100, 220, 100, 255));
            y += 11;
        }
    }

    /// <summary>Starts the independent UI focus context of one seat's compact panel, driven only by its owner.</summary>
    private void PushSeatPanel(int local)
    {
        int source = LocalSeatSource(local);
        Vector2? tap = source >= 0 ? null : _drawingSplitView ? _splitTap : TapIn(_view);
        MenuPress press;
        bool lights;
        if (source >= 0)
        {
            PadReader? pad = _padSwallow.Contains(source) ? null : PadFor(source);
            press = pad is null ? default : pad.Menu;
            lights = pad is not null && !_input.Listening;
        }
        else
        {
            press = _input.KeyMenu;
            lights = _input.Device != Device.Touch && !_input.Listening;
        }
        _ui.Push(200 + local, tap, lights, press);
    }

    private void DrawCompactPanel(Simulation sim, int local, Decision decision, Rectangle area)
    {
        RevealState reveal = RevealOf(local);
        if (decision != reveal.Shown) OpenReveal(sim, decision, local);
        if (RevealingAt(local)) { DrawCompactReveal(sim, local, decision, area); return; }
        DrawCompactCards(sim, local, decision, area);
    }

    private const float LeastDescription = 0.35f; // of the usual letters

    private void DrawCompactCards(Simulation sim, int local, Decision decision, Rectangle area)
    {
        if (area.Width < 4 || area.Height < 4) return;
        Color seat = PlayerColors[sim.Player.Index % PlayerColors.Length];
        Ui.Box((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height, Ui.Panel with { A = 236 }, seat);
        int pad = 3, x = (int)area.X + pad, y = (int)area.Y + 2, w = (int)area.Width - pad * 2, bottom = (int)(area.Y + area.Height) - 2;
        FitSmall();
        // Header: seat colour, number, name and countdown to its own timeout.
        string clock = $"{Math.Max(0, (int)MathF.Ceiling(sim.Content.Coop.DecisionSeconds - sim.Player.DecisionAge))}s";
        int clockW = GameFont.Width(clock);
        string head = _banningLocal[local] ? _content.Text("banPick") : decision.Title;
        string label = AllHere ? $"{_content.Text("player")[..1]}{sim.Player.Index + 1}" : Called(sim.Player); // narrow, and it shares the row with what is chosen
        string leftText = GameFont.Clip(label, Math.Max(8, w - clockW - GameFont.Width(head) - 8)) + " " + GameFont.Clip(head, Math.Max(8, w - clockW - GameFont.Width(label) - 8));
        _font.Draw(GameFont.Clip(leftText, Math.Max(1, w - clockW - 4)), x, y, seat);
        _font.Draw(clock, x + w - clockW, y, Ui.Gold);
        y += GameFont.LineHeight + 1;
        bool tools = decision.LevelUp && (sim.Rules.CanReroll || sim.Rules.CanSkip || sim.Rules.CanBan);
        int toolsH = tools ? 13 : 0, toolsY = bottom - toolsH;
        int avail = toolsY - y - 1;
        if (avail < 4) avail = Math.Max(0, bottom - y);
        int cards = Math.Max(1, decision.Cards.Length);
        int rowH = Math.Clamp(avail / (cards + 2), 8, 16);
        if (rowH * cards > avail && avail > 0) rowH = Math.Max(6, avail / cards);
        int optionTotal = cards * (rowH + 1) - 1;
        var rects = new Rectangle[decision.Cards.Length];
        int center = (Math.Max(1, decision.Cards.Count(c => c.Kind != CardKind.Leave)) - 1) / 2;
        int focus = center;
        for (int i = 0; i < decision.Cards.Length; i++)
        {
            rects[i] = new Rectangle(x, y + i * (rowH + 1), w, rowH);
            if (_ui.Lit is { } lit && MathF.Abs(lit.X - rects[i].X) < 1 && MathF.Abs(lit.Y - rects[i].Y) < 1) focus = i;
        }
        focus = Math.Clamp(focus, 0, decision.Cards.Length - 1);
        bool armed = _now - _decisionOpenedAt[local] > 0.35;
        for (int i = 0; i < decision.Cards.Length; i++)
        {
            Card card = decision.Cards[i];
            Rectangle r = rects[i];
            int rx = (int)r.X, ry = (int)r.Y, rw = (int)r.Width, rh = (int)r.Height;
            Color color = card.Rarity >= 0 ? RarityColors[card.Rarity] : card.Kind == CardKind.NewPower ? Ui.Gold : Ui.Border;
            bool pays = sim.Player.Bits >= card.Price;
            Ui.Box(rx, ry, rw, rh, Ui.Panel with { A = 210 }, i == focus ? Ui.Gold : color);
            int iconSize = Math.Clamp(rh - 2, 6, 14), ix = rx + 1, iy = ry + Math.Max(0, (rh - iconSize) / 2);
            Icon(IconOf(sim, card), ix, iy, pays ? null : Dim, size: iconSize);
            int tx = ix + iconSize + 2, right = rx + rw - 2;
            float priceW = card.Price > 0 ? SmallWidth($"¢{card.Price}") : 0;
            string rar = card.Rarity >= 0 ? _content.Text("r" + card.Rarity) : card.Kind == CardKind.NewPower ? _content.Text("new") : "";
            float rarW = rar == "" ? 0 : Math.Min(SmallWidth(rar), Math.Max(0, right - tx - priceW - 2 - 18));
            float textY = ry + Math.Max(0, (rh - 8) / 2);
            if (card.Price > 0)
                _smallFont.Draw($"¢{card.Price}", right - priceW, textY, pays ? Ui.Token : Ui.Short);
            if (rarW > 0)
                _smallFont.Draw(SmallClip(rar, rarW), right - priceW - (priceW > 0 ? 2 : 0) - rarW, textY, card.Rarity >= 0 ? color : Ui.Gold);
            float titleW = Math.Max(4, right - priceW - (rarW > 0 ? rarW + 2 : 0) - tx - 2);
            _smallFont.Draw(SmallClip(card.Title, titleW), tx, textY, Ui.Bright);
            if (_ui.Hit(rx, ry, rw, rh, main: i == center) && armed)
            {
                if (!pays && !_banningLocal[local]) { Play("deny"); return; }
                Play(_banningLocal[local] ? "tap" : "pick");
                if (_banningLocal[local]) { _banningLocal[local] = false; Do(sim, CommandKind.Ban, i); }
                else Do(sim, CommandKind.Choose, i);
                return;
            }
        }
        // Full description of the option the focus is on, wrapped and fitted inside the panel.
        Card shown = decision.Cards[focus];
        int descY = y + optionTotal + 2, descH = toolsY - descY - 1;
        if (descH >= 3)
        {
            string desc = shown.Text;
            string cost = shown.Cost;
            float times = 0.6f;
            List<string> lines = [];
            int step = 8;
            // Smaller than this nobody reads it: a text too long for the panel ends in an ellipsis instead.
            for (; ; times -= 0.05f)
            {
                _smallFont.Fit(_view.Scale, times);
                lines = [.. SmallWrap(desc, w)];
                if (cost != "") lines.AddRange(SmallWrap(cost, w));
                step = Math.Max(2, (int)MathF.Round(GameFont.SmallLineHeight * (times / 0.6f)));
                if (lines.Count * step <= descH || times - 0.05f < LeastDescription) break;
            }
            int fit = Math.Max(1, descH / step);
            if (lines.Count > fit)
            {
                lines.RemoveRange(fit, lines.Count - fit);
                string last = lines[^1];
                while (last.Length > 1 && SmallWidth(last + "...") > w) last = last[..^1];
                lines[^1] = last.TrimEnd() + "...";
            }
            int spacing = Math.Max(2, descH / Math.Max(1, lines.Count));
            for (int i = 0; i < lines.Count; i++)
            {
                int at = i * spacing;
                if (at + 1 > descH) break;
                _smallFont.Draw(lines[i], x, descY + at, Ui.Soft);
            }
            FitSmall();
        }
        if (tools)
        {
            int third = Math.Max(1, (w - 2) / 3);
            int ty = toolsY, th = Math.Max(8, toolsH - 1);
            if (sim.Rules.CanReroll)
            {
                if (_ui.Button(x, ty, third, th, _content.Text("reroll", sim.RerollCost)) && armed) Do(sim, CommandKind.Reroll);
            }
            if (sim.Rules.CanSkip && _ui.Button(x + third + 1, ty, third, th, _content.Text("skip")) && armed) Do(sim, CommandKind.Skip);
            if (sim.Rules.CanBan && _ui.Button(x + 2 * (third + 1), ty, w - 2 * (third + 1), th, _content.Text("ban"), _banningLocal[local] ? Color.Red : null) && armed)
                _banningLocal[local] = !_banningLocal[local];
        }
    }
}
