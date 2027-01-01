using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The account (decision 160): its bar, what each level opens, the card of a new level and the screen with the whole way.
public sealed partial class GameApp
{
    private static readonly Color BarOld = new(196, 140, 40, 255), Shut = new(60, 64, 92, 255);

    /// <summary>What a level of the account opens, to be shown: its icon, name, what it is and what it does.</summary>
    private (string Icon, string Name, string Kind, string Text) RewardOf(AccountReward r)
    {
        switch (r.Type)
        {
            case "slot_weapon": return ("shop_slot_power", _content.Text("slotPower", 3), _content.Text("rewardSlot"), _content.Text("slotPowerText"));
            case "slot_upgrade": return ("shop_slot_protocol", _content.Text("slotProtocol", 3), _content.Text("rewardSlot"), _content.Text("slotProtocolText"));
            case "hero":
                MonsterDef hero = _content.Monsters.First(m => m.Id == r.Id);
                return ($"body_{r.Id}_1", hero.Name, _content.Text("rewardHero"), hero.Text);
            case "weapon":
                PowerDef power = _content.Powers.First(p => p.Id == r.Id);
                return ("power_" + r.Id, power.Name, _content.Text("rewardPower"), power.Text);
            default:
                ProtocolDef protocol = _content.Protocols.First(p => p.Id == r.Id);
                return ("protocol_" + r.Id, protocol.Name, _content.Text("rewardProtocol"), PerLevel(protocol));
        }
    }

    /// <summary>The Ouro still missing for a level of the account.</summary>
    private int GoldTo(int level) => Math.Max(0, Account.GoldForLevel(_content, level) - _profile.LifetimeGold(_content));

    /// <summary>The bar of a level: what there was before in a darker gold, what came now in a brighter one, and the count over them.</summary>
    private void AccountBar(int x, int y, int w, int h, float gold, float before)
    {
        int level = Account.Level(_content, (int)gold);
        bool whole = level >= Account.MaxLevel(_content);
        int from = Account.GoldForLevel(_content, level), size = Math.Max(1, Account.GoldForLevel(_content, level + 1) - from);
        float now = whole ? 1 : Math.Clamp((gold - from) / size, 0, 1), old = Math.Clamp((before - from) / size, 0, now);
        Ui.Box(x, y, w, h, SlotFill, Ui.Gold);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + 2, (w - 4) * now, h - 4), Ui.Gold);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + 2, (w - 4) * old, h - 4), BarOld);
        string count = whole ? _content.Text("max") : $"{(int)gold - from} / {size}";
        _smallFont.Draw(count, x + (w - SmallWidth(count)) / 2, y + (h - SmallLine) / 2 + 0.5f, Color.White);
    }

    /// <summary>A cross in the middle of a box: what is still shut.</summary>
    private static void Cross(float x, float y, float w, float h, Color color)
    {
        float mx = x + w / 2, my = y + h / 2, r = MathF.Min(w, h) * 0.22f;
        Raylib.DrawLineEx(new(mx - r, my - r), new(mx + r, my + r), 1.6f, color);
        Raylib.DrawLineEx(new(mx - r, my + r), new(mx + r, my - r), 1.6f, color);
    }

    private static void Padlock(float middle, float y)
    {
        Raylib.DrawRing(new(middle, y + 4), 2.2f, 3.4f, 180, 360, 12, Ui.Bright);
        Raylib.DrawRectangleRec(new Rectangle(middle - 4, y + 4, 8, 6), Ui.Bright);
    }

    // ---- The end of a run: the bar fills with the Ouro of the run, and stops at each new level for its card ----

    private Simulation? _countedRun;
    private float _goldBefore, _goldShown, _goldTick;
    private int _goldAfter, _newLevel; // the level whose card is open, or 0
    private bool Counting => _goldShown < _goldAfter;

    private void CountGold(Simulation sim)
    {
        if (!ReferenceEquals(_countedRun, sim))
        {
            _countedRun = sim;
            (_goldAfter, _newLevel, _goldTick) = (_profile.LifetimeGold(_content), 0, 0);
            _goldBefore = _goldShown = Math.Max(0, _goldAfter - _earned);
            if (_profile.AllUnlocked(_content, (int)_goldBefore)) _goldShown = _goldAfter;
        }
        if (!Counting || _newLevel > 0) return;
        int level = Account.Level(_content, (int)_goldShown);
        float seconds = _content.Graphics.AccountFill, next = Account.GoldForLevel(_content, level + 1);
        float step = seconds <= 0 ? float.MaxValue : (next - Account.GoldForLevel(_content, level)) * _delta / seconds;
        FillTo(MathF.Min(_goldAfter, _goldShown + step));
        if ((_goldTick -= _delta) <= 0 && Counting && _newLevel == 0) { _goldTick = 0.09f; Play("coin"); }
    }

    /// <summary>As far as this, or only to the next level, whose card comes first.</summary>
    private void FillTo(float gold)
    {
        int level = Account.Level(_content, (int)_goldShown);
        float next = level < Account.MaxLevel(_content) ? Account.GoldForLevel(_content, level + 1) : float.MaxValue;
        _goldShown = MathF.Min(gold, next);
        if (_goldShown < next) return;
        _newLevel = level + 1;
        Play("evolve");
        _ui.Relight();
    }

    /// <summary>The card of a new level. True while it has the screen.</summary>
    private bool DrawNewLevel()
    {
        if (_newLevel == 0) return false;
        FitSmall();
        AccountReward reward = Account.Rewards(_content)[_newLevel - 2];
        var told = RewardOf(reward);
        bool wide = _view.Wide;
        Raylib.DrawRectangle(0, 0, _view.Width, _view.Height, Ui.Panel with { A = 130 });
        int w = Math.Min(_view.Width - 28, wide ? 300 : 220), h = Math.Min(_view.Height - 24, wide ? 190 : 250), x = (_view.Width - w) / 2, y = (_view.Height - h) / 2;
        for (int i = 3; i > 0; i--) Raylib.DrawRectangleLinesEx(new Rectangle(x - i, y - i, w + 2 * i, h + 2 * i), 1, Ui.Gold with { A = (byte)(140 - 35 * i) });
        var box = new Rectangle(x, y, w, h);
        int picW = wide ? w * 2 / 5 : w - 16, picH = wide ? h - 16 : Math.Max(50, h - 146), px = x + 8, py = wide ? y + 8 : y + 36;
        var pic = new Rectangle(px, py, picW, picH);
        PanelAround(box, Ui.Panel with { A = 245 }, reward.Type == "hero" ? [pic] : []);
        if (reward.Type == "hero")
        {
            Model3D body = _monsters[Array.FindIndex(_content.Monsters, m => m.Id == reward.Id)][0];
            Show(body, new(px + picW / 2f, py + picH - 12), MathF.Min(picH - 26, picW) / MathF.Max(40, body.Height * 1.5f), "win", 0.35f + MathF.Sin((float)_now) * 0.3f);
        }
        else
        {
            int size = Math.Min(72, Math.Min(picW, picH) / 24 * 24);
            Raylib.DrawRectangleRec(pic, SlotFill);
            Icon(told.Icon, px + (picW - size) / 2, py + (picH - size) / 2, size: size);
        }
        Raylib.DrawRectangleLinesEx(pic, 1, PauseLine);
        Raylib.DrawRectangleLinesEx(box, 1, Ui.Gold);

        int tx = wide ? px + picW + 8 : x + 8, tw = x + w - 8 - tx, middle = tx + tw / 2, ty = y + 9;
        _font.CenterWithin(_content.Text("accountNewLevel", _newLevel), middle, ty, tw, Ui.Gold);
        Raylib.DrawRectangle(tx + 10, ty + 15, tw - 20, 4, Ui.Gold);
        ty = wide ? ty + 28 : py + picH + 6;
        string kind = _content.Text("opened_" + reward.Type);
        _smallFont.Draw(kind, middle - SmallWidth(kind) / 2, ty, Ui.Bright);
        _font.CenterWithin(told.Name, middle, ty + 10, tw, Ui.Gold);
        int button = y + h - 8 - 24;
        float line = ty + 25;
        foreach (string part in SmallWrap(told.Text, tw))
        {
            if (line + SmallLine > button) break;
            _smallFont.Draw(part, middle - SmallWidth(part) / 2, line, Ui.Bright);
            line += SmallLine;
        }
        if (_ui.Button(tx, button, tw, 24, _content.Text("resume"), Ui.Gold) || Raylib.IsKeyPressed(KeyboardKey.Enter)) { Play("tap"); _newLevel = 0; _ui.Relight(); }
        return true;
    }

    /// <summary>A way out of the result: whatever was still to be shown comes first, at once. True when it can go.</summary>
    private bool DoneCounting()
    {
        if (!Counting) return true;
        FillTo(_goldAfter);
        return _newLevel == 0;
    }

    /// <summary>How tall the box of the account is, with the picture of what comes next or in two lines.</summary>
    private int AccountHeight(bool full) => _profile.AllUnlocked(_content, (int)_goldShown) ? 30 : full ? 78 : 44;

    private void DrawEarned(int x, int y, int w, bool full)
    {
        int level = Account.Level(_content, (int)_goldShown), h = AccountHeight(full);
        bool all = _profile.AllUnlocked(_content, (int)_goldShown);
        Ui.Box(x, y, w, h, Mix(Ui.Panel, Ui.Gold, 0.08f) with { A = 240 }, Ui.Gold);
        string plus = $"$+{_earned}";
        int plusW = GameFont.Width(plus);
        _font.Draw(plus, x + w - 6 - plusW, y + 4, Ui.Bright);
        string title = _content.Text(all ? "accountAll" : "accountLevel", level);
        float room = w - 18 - plusW;
        _font.StartAt(title, x + 6, y + 9, room, Ui.Gold);
        string from = SmallClip(_content.Text("goldFrom", _runGold).Replace("{1}", (_earned - _runGold).ToString()), w - 12);
        if (all) { _smallFont.Draw(from, x + 6, y + 18, Ui.Soft); return; }
        AccountBar(x + 6, y + 18, w - 12, 13, _goldShown, _goldBefore);
        var next = RewardOf(Account.Rewards(_content)[level - 1]);
        int left = Account.GoldForLevel(_content, level + 1) - (int)_goldShown;
        if (!full) { _smallFont.Draw(SmallClip($"{_content.Text("accountLeft", left)}: {next.Name}", w - 12), x + 6, y + 34, Ui.Bright); return; }
        _smallFont.Draw(from, x + 6, y + 33, Ui.Soft);
        Divide(x + 6, y + 43, w - 12);
        IconSlot(next.Icon, x + 6, y + 46);
        int tx = x + 6 + SlotSize + 5, tw = x + w - 4 - tx;
        _smallFont.Draw(SmallClip($"{_content.Text("levelShort", level + 1)}: {_content.Text("accountLeft", left)}", tw), tx, y + 50, Ui.Bright);
        _smallFont.Draw(SmallClip(next.Name, tw), tx, y + 60, Ui.Gold);
    }

    /// <summary>What this run opened: its name when it is one thing, and the pictures when there are more.</summary>
    private void DrawOpened(int x, int y, int w, int from, int to)
    {
        _smallFont.Draw(_content.Text("openedNow"), x, y, Ui.Gold);
        y += SectionGap;
        Ui.Box(x, y, w, 30, SlotFill with { A = 120 }, Ui.Gold);
        IReadOnlyList<AccountReward> rewards = Account.Rewards(_content);
        int shown = Math.Min(to - from, (w - 8) / 27);
        for (int i = 0; i < shown; i++) Icon(RewardOf(rewards[to - 1 - shown + i]).Icon, x + 4 + i * 27, y + 3);
        if (to - from != 1) return;
        var one = RewardOf(rewards[to - 2]);
        _font.StartAt(one.Name, x + 33, y + 10, w - 38, Ui.Bright);
        _smallFont.Draw(one.Kind, x + 33, y + 18, Ui.Soft);
    }

    // ---- The screen of the account ----

    private Scene _accountBack;
    private int _rewardSeen = -1;

    private void OpenAccount(Scene back)
    {
        Play("tap");
        (_scene, _accountBack, _rewardSeen) = (Scene.Account, back, -1);
        _ui.Relight();
    }

    private void DrawAccount()
    {
        Backdrop(0);
        Sheet s = OpenSheet(_content.Text("account"), note: $"${_profile.Gold}");
        bool wide = _view.Wide;
        IReadOnlyList<AccountReward> rewards = Account.Rewards(_content);
        int gold = _profile.LifetimeGold(_content), level = Account.Level(_content, gold), open = _profile.LegacyUnlocked ? rewards.Count : level - 1;
        bool all = open >= rewards.Count;
        int w = wide ? s.Width * 2 / 5 : s.Width, y = s.Top + 1;
        string count = _content.Text("accountOpened", open).Replace("{1}", rewards.Count.ToString());
        _font.StartAt(_content.Text(all ? "accountAll" : "accountLevel", level), s.Left, y + 5, w - SmallWidth(count) - 6, Ui.Gold);
        _smallFont.Draw(count, s.Left + w - SmallWidth(count), y + 2, Ui.Soft);
        y += 14;
        if (!all) { AccountBar(s.Left, y, w, 13, gold, gold); y += 17; }

        // The one touched last, or the next to come.
        int seen = _rewardSeen >= 0 && _rewardSeen < rewards.Count ? _rewardSeen : Math.Min(open, rewards.Count - 1);
        var told = RewardOf(rewards[seen]);
        bool have = seen < open || _profile.Has(_content, rewards[seen].Type, rewards[seen].Id);
        int high = wide ? Math.Min(s.Bottom - y, 76) : 46;
        Ui.Box(s.Left, y, w, high, Mix(Ui.Panel, Ui.Gold, 0.08f) with { A = 240 }, have || seen == open ? Ui.Gold : Dim);
        IconSlot(told.Icon, s.Left + 5, y + 5, have || seen == open ? Ui.Gold : Dim);
        int tx = s.Left + 5 + SlotSize + 5, tw = s.Left + w - 4 - tx;
        _font.StartAt(told.Name, tx, y + 10, tw, Ui.Gold);
        string state = have ? told.Kind : $"{_content.Text("levelShort", seen + 2)}: {_content.Text("accountLeft", GoldTo(seen + 2))}";
        _smallFont.Draw(SmallClip(state, tw), tx, y + 17, have ? Ui.Soft : Ui.Bright);
        if (wide) Explain(told.Text, s.Left + 5, y + 36, w - 10, Ui.Bright, y + high - 1);
        else Explain(told.Text, tx, y + 26, tw, Ui.Bright, y + high - 1);
        y += high + 4;
        if (wide)
        {
            if (SmallWrap(_content.Text("accountHow"), w).Count * SmallLine <= s.Bottom - y) Explain(_content.Text("accountHow"), s.Left, y, w);
            Divide(s.Left + w + 6, s.Top, s.Height, upright: true);
        }

        // The way: as many in a row as it takes for every one to be on the sheet.
        int from = wide ? s.Left + w + 12 : s.Left, across = s.Right - from, top = Section(_content.Text("accountWay"), from, wide ? s.Top + 1 : y, across), columns = 5;
        while ((rewards.Count + columns - 1) / columns * 30 > s.Bottom - top && across / (columns + 1) >= 21) columns++;
        int rows = (rewards.Count + columns - 1) / columns, step = Math.Clamp((s.Bottom - top + 2) / rows, 20, 42), box = step - (int)SmallLine - 3, size = Math.Clamp(box - 2, 8, 24);
        for (int i = 0; i < rewards.Count; i++)
        {
            (int x, int each) = Part(from, across, i % columns, columns, 3);
            int at = top + i / columns * step;
            bool mine = i < open || _profile.Has(_content, rewards[i].Type, rewards[i].Id), next = i == open;
            Ui.Box(x, at, each, box, mine ? Mix(Ui.Panel, Ui.Gold, 0.12f) : SlotFill, i == seen ? Ui.Bright : mine || next ? Ui.Gold : Dim);
            int icon = Math.Min(size, each - 2);
            Icon(RewardOf(rewards[i]).Icon, x + (each - icon) / 2, at + (box - icon) / 2, mine ? null : next ? new Color(190, 196, 215, 255) : Shut, size: icon);
            string number = $"{i + 2}";
            _smallFont.Draw(number, x + (each - SmallWidth(number)) / 2, at + box + 1, mine ? Ui.Gold : next ? Ui.Bright : Ui.Soft);
            if (_ui.Hit(x, at, each, box)) { PlayChoice(i % 6); _rewardSeen = i; }
        }
        if (FootGo(_content.Text("play"), Ui.Gold)) { Play("tap"); _scene = Scene.Select; }
        if (FootBack()) { Play("back"); _scene = _accountBack; }
    }
}
