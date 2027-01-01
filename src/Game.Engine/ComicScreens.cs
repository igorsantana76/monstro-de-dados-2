using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The comics (decision 162): the choice of the first hero, the shelf with all of them, one comic with its panels, and the comic at the end of a run.
// What they give is in content/comics.json; how all of it works is in docs/PROGRESSION.md.
public sealed partial class GameApp
{
    private static readonly Color BarOld = new(196, 140, 40, 255), Shut = new(60, 64, 92, 255), PagePaper = new(250, 250, 244, 255), PageInk = new(14, 14, 20, 255), Label = new(255, 226, 118, 255),
        DeepBlue = new(28, 46, 88, 255), DarkWall = new(20, 32, 66, 255), CaptionInk = new(8, 9, 18, 255);

    /// <summary>A reward as it is shown: its icon, its name, what kind of thing it is and what it does.</summary>
    private (string Icon, string Name, string Kind, string Text) Told(Reward r)
    {
        switch (r.Type)
        {
            case "gold": return ("card_bits", $"${r.Id}", "", "");
            case "hero":
                MonsterDef hero = _content.Monsters.First(m => m.Id == r.Id);
                return ($"body_{r.Id}_1", hero.Name, _content.Text("kind_hero"), hero.Text);
            case "weapon":
                PowerDef power = _content.Powers.First(p => p.Id == r.Id);
                return ("power_" + r.Id, power.Name, _content.Text("kind_weapon"), power.Text);
            case "upgrade":
                ProtocolDef protocol = _content.Protocols.First(p => p.Id == r.Id);
                return ("protocol_" + r.Id, protocol.Name, _content.Text("kind_upgrade"), PerLevel(protocol));
            case "item":
                ModuleDef module = _content.Modules.First(m => m.Id == r.Id);
                return ("module_" + r.Id, module.Name, _content.Text("kind_item"), module.Text);
            default:
                CosmeticDef o = Cosmetic(r.Id)!;
                return ($"{o.Type}_{o.Id}", o.Name, _content.Text("kind_" + o.Type), o.Text);
        }
    }

    /// <summary>Names in one sentence: "a, b e c".</summary>
    private string Listed(IReadOnlyList<string> names) => names.Count < 2 ? string.Concat(names)
        : $"{string.Join(", ", names.Take(names.Count - 1))} {_content.Text("and")} {names[^1]}";

    /// <summary>What a panel gives, in words. The whole look and the pet are a surprise until they are opened.</summary>
    private string PanelWords(string hero, int panel, bool open) =>
        Listed([.. Comics.Panel(_content, hero, panel).OrderBy(r => r.Type == "gold").Select(r => !open && r.Type is "look" or "pet" && !open ? _content.Text("surprise_" + r.Type) : Told(r).Name)]);

    private int KindOf(string hero) => Array.FindIndex(_content.Monsters, m => m.Id == hero);
    private string HeroName(string hero) => _content.Monsters.First(m => m.Id == hero).Name;
    private string ComicName(string hero) => _content.Text("comicNumber", HeroName(hero));
    private bool HeroOpen(int kind) => _profile.MonsterOpen(_content, _content.Monsters[kind]);

    /// <summary>In which comic and panel something is opened, in words.</summary>
    private string PlaceWords(string type, string id) => Comics.Place(_content, type, id) is { } at ? _content.Text("openedBy", HeroName(at.Comic)).Replace("{1}", $"{at.Panel + 1}") : "";

    /// <summary>The bar of a panel: what there was before in a darker gold, what came now in a brighter one, and the count over them.</summary>
    private void XpBar(int x, int y, int w, int h, float have, float before, int cost)
    {
        Ui.Box(x, y, w, h, SlotFill, Ui.Gold);
        float now = Math.Clamp(have / cost, 0, 1), old = Math.Clamp(before / cost, 0, now);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + 2, (w - 4) * now, h - 4), Ui.Gold);
        Raylib.DrawRectangleRec(new Rectangle(x + 2, y + 2, (w - 4) * old, h - 4), BarOld);
        string count = $"{(int)have} / {cost} XP";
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

    // ---- A panel of a comic: white paper, a black edge, a yellow label in the corner and a caption at the foot ----

    /// <summary>The picture inside the frame of a panel, which is left open in the sheet when there is a body in it.</summary>
    private static Rectangle Inside(Rectangle panel) => new(panel.X + 3, panel.Y + 3, panel.Width - 6, panel.Height - 6);

    private void Frame(Rectangle p, bool lit)
    {
        Raylib.DrawRectangleLinesEx(p, 1, lit ? Ui.Gold : PageInk);
        Raylib.DrawRectangleLinesEx(new Rectangle(p.X + 1, p.Y + 1, p.Width - 2, p.Height - 2), 2, PagePaper);
        if (lit) Raylib.DrawRectangleLinesEx(new Rectangle(p.X - 1, p.Y - 1, p.Width + 2, p.Height + 2), 2, Ui.Gold);
    }

    private void Tab(Rectangle p, string text)
    {
        float w = SmallWidth(text) + 7;
        Raylib.DrawRectangleRec(new Rectangle(p.X + 3, p.Y + 3, w + 1, 11), PageInk);
        Raylib.DrawRectangleRec(new Rectangle(p.X + 3, p.Y + 3, w, 10), Label);
        _smallFont.Draw(text, p.X + 6.5f, p.Y + 4, PageInk, flat: true);
    }

    /// <summary>The words at the foot of a panel. Returns how high they go.</summary>
    private int Caption(Rectangle p, string words, Color color, string under = "", float bar = -1)
    {
        Rectangle inside = Inside(p);
        int most = Math.Max(1, (int)(inside.Height * 0.5f / SmallLine) - (under != "" ? 1 : 0));
        List<string> lines = SmallWrap(words, inside.Width - 6);
        if (lines.Count > most) lines = [.. lines.Take(most - 1), SmallClip(string.Join(' ', lines.Skip(most - 1)), inside.Width - 6)];
        if (under != "") lines.AddRange(SmallWrap(under, inside.Width - 6).Take(2));
        int high = (int)(lines.Count * SmallLine) + 4 + (bar >= 0 ? 5 : 0);
        float y = inside.Y + inside.Height - high;
        Raylib.DrawRectangleRec(new Rectangle(inside.X, y, inside.Width, high), CaptionInk with { A = 214 });
        Small(lines, inside.X + 3, y + 2, color);
        if (bar >= 0)
        {
            var at = new Rectangle(inside.X + 3, inside.Y + inside.Height - 6, inside.Width - 6, 3);
            Raylib.DrawRectangleLinesEx(at, 0.5f, color);
            Raylib.DrawRectangleRec(at with { Width = at.Width * Math.Clamp(bar, 0, 1) }, color);
        }
        return high;
    }

    private static readonly string[] Bodies = ["look", "color", "hero"];

    /// <summary>The body that a panel shows, or -1: the hero of the cover, the one in another colour, the whole look.</summary>
    private Reward? BodyOf(string hero, int panel)
    {
        Reward[] all = Comics.Panel(_content, hero, panel);
        foreach (string type in Bodies) foreach (Reward r in all) if (r.Type == type) return r;
        return null;
    }

    /// <summary>One panel with what it gives. Shut ones are in the dark, and a whole look is only its outline.</summary>
    private void DrawPanel(Rectangle p, string hero, int panel, bool open, bool next, string caption = "", string under = "", float bar = -1, string tab = "", string action = "idle")
    {
        Rectangle inside = Inside(p);
        Color words = open ? Color.White : next ? Ui.Gold : Ui.Soft;
        Reward? body = BodyOf(hero, panel);
        Reward[] things = [.. Comics.Panel(_content, hero, panel).Where(r => r.Type != "gold" && r != body)];
        bool cover = body is { Type: "hero" };
        if (body is { } b)
        {
            Outfit worn = b.Type == "hero" ? Outfit.None : Outfit.None.With(b.Type, b.Id);
            bool dark = !open && b.Type == "look";
            Dressed who = Dress(KindOf(hero), 0, worn);
            float room = inside.Height * 0.86f, size = MathF.Min(room / (who.Height * 1.3f), inside.Width / 34f);
            float feet = inside.Y + inside.Height * (bar >= 0 || under != "" ? 0.84f : 0.9f);
            if (!open) Board(inside, dark ? DarkWall : new Color(66, 70, 84, 255));
            Stand(who, KindOf(hero), new(inside.X + inside.Width / 2, feet), size, open ? action : "idle", 0.3f, dark ? new Look(new Color(5, 6, 14, 255), 0, 1) : open ? Look.Plain : new Look(new Color(150, 152, 165, 255)));
            if (open && !cover) Raylib.DrawRectangleRec(inside, Shade(Cosmetic(b.Id)!.Color) with { A = 26 });
        }
        else
        {
            Raylib.DrawRectangleRec(inside, open || next ? Mix(Ui.Panel, Ui.Bright, 0.12f) with { A = 255 } : DeepBlue);
            // Dots of cheap print.
            if (open)
                for (float y = inside.Y + 3; y < inside.Y + inside.Height - 2; y += 6)
                    for (float x = inside.X + 3; x < inside.X + inside.Width - 2; x += 6) Raylib.DrawRectangleRec(new Rectangle(x, y, 1, 1), Ui.Bright with { A = 50 });
        }
        if (caption == "") caption = PanelWords(hero, panel, open);
        int low = Caption(p, caption, words, under, bar);
        if (!cover && things.Length > 0)
        {
            // One thing alone is large; more of them are in rows, under the face when there is a body.
            float free = inside.Height - low - 12;
            int icon = SlotSize, perRow, rows;
            // Smaller where the words leave little room, never over them.
            float roomy = body is not null ? inside.Height - low - 10 : free;
            while (true)
            {
                perRow = Math.Clamp((int)((inside.Width - 2) / (icon + 3)), 1, things.Length);
                rows = (things.Length + perRow - 1) / perRow;
                if (rows * (icon + 3) <= roomy || icon <= 14) break;
                icon--;
            }
            bool large = things.Length == 1 && body is null && MathF.Min(free, inside.Width) >= 50;
            if (large) icon = 48;
            int step = icon + 3;
            float top = body is not null ? inside.Y + inside.Height - low - rows * step : inside.Y + 11 + MathF.Max(0, (free - rows * step) / 2);
            for (int i = 0; i < things.Length; i++)
            {
                int inRow = Math.Min(perRow, things.Length - i / perRow * perRow), x = (int)(inside.X + (inside.Width - inRow * step + 3) / 2 + i % perRow * step), y = (int)(top + i / perRow * step);
                bool secret = !open && things[i].Type == "pet";
                Color? tint = secret ? new Color(10, 12, 24, 255) : open || next ? null : Dim;
                if (large) { Icon(Told(things[i]).Icon, x, y, tint, size: 48); continue; }
                Ui.Box(x, y, icon, icon, secret ? DeepBlue : SlotFill, open || next ? Ui.Gold : Dim);
                Icon(Told(things[i]).Icon, x + 2, y + 2, tint, size: icon - 4);
            }
        }
        Tab(p, tab != "" ? tab : $"{panel + 1}");
        Frame(p, next);
    }

    /// <summary>A hero inside a picture, on a round of light of its own colour.</summary>
    private void Stand(Dressed who, int kind, Vector2 feet, float size, string action, float yaw, in Look look)
    {
        Color aura = Auras[kind % Auras.Length];
        Vector3 floor = _stage.OnScreen(feet, _stage.FocusDepth - ShowDepth);
        float unit = _stage.UnitsPerPixel(ShowDepth);
        if (look.Light == 0) _stage.Ball(floor - new Vector3(0, 0.6f * unit, 0), 15 * size * unit, look.Tint.R == 255 ? aura : Ash, 0.55f, 0.07f);
        Show(who, feet, size, action, yaw, look);
    }

    /// <summary>A wall right behind a body of a menu, so that the view of the menu is not seen around it.</summary>
    private void Board(Rectangle at, Color color)
    {
        const float depth = ShowDepth + 60;
        float unit = _stage.UnitsPerPixel(depth);
        Vector3 middle = _stage.OnScreen(new(at.X + at.Width / 2, at.Y + at.Height / 2), _stage.FocusDepth - depth);
        _stage.Board(middle, new Vector2(at.Width + 6, at.Height + 6) * unit, color);
    }

    // ---- The first time: who starts ----

    private int _first;
    private bool _beginLater;

    private void DrawBegin()
    {
        Backdrop(0);
        Sheet s = Measure();
        bool wide = _view.Wide;
        int count = _content.Monsters.Length, columns = wide ? count : 2, rows = (count + columns - 1) / columns;
        int top = s.Top + 1 + (wide ? 10 : 2 * (int)SmallLine + 3), below = SlotSize + (wide ? 6 : 6 + 3 * (int)MathF.Ceiling(SmallLine)), high = (s.Bottom - below - top + 3) / rows;
        _first = Math.Clamp(_first, 0, count - 1);
        Rectangle Cell(int i) { (int x, int w) = Part(s.Left, s.Width, i % columns, columns, 4); return new Rectangle(x, top + i / columns * high, w, high - 4); }
        OpenSheet(_content.Text("beginTitle"), alpha: 246, windows: [.. Enumerable.Range(0, count).Select(i => Inside(Cell(i)))]);
        string how = _content.Text("beginText");
        float line = s.Top;
        foreach (string part in SmallWrap(how, s.Width)) { _smallFont.Draw(part, s.Middle - SmallWidth(part) / 2, line, Ui.Bright); line += SmallLine; }
        if (_ui.Tabs(Cell(0), Cell(count - 1)) is var turn && turn != 0) { _first = (_first + turn + count) % count; PlayChoice(_first); }
        for (int i = 0; i < count; i++)
        {
            Rectangle p = Cell(i), inside = Inside(p);
            Dressed who = Dress(i, 0, Outfit.None);
            Stand(who, i, new(inside.X + inside.Width / 2, inside.Y + inside.Height * 0.9f), MathF.Min(inside.Height * 0.76f / (who.Height * 1.3f), inside.Width / 36f), i == _first ? "walk" : "idle", 0.3f, Look.Plain);
            Tab(p, _content.Monsters[i].Name);
            Frame(p, i == _first);
            if (_ui.Hit((int)p.X, (int)p.Y, (int)p.Width, (int)p.Height, _content.Monsters[i].Name)) { PlayChoice(i); _first = i; }
        }
        // What the run begins with.
        MonsterDef hero = _content.Monsters[_first];
        string[] keys = ["weapon:" + hero.Power, .. _content.Account.StarterWeapons.Select(id => "weapon:" + id), .. _content.Account.StarterUpgrades.Select(id => "upgrade:" + id)];
        int y = s.Bottom - SlotSize - 1;
        for (int i = 0; i < keys.Length; i++) IconSlot(Told(Reward.Of(keys[i])).Icon, s.Left + i * (SlotSize + 3), y, Ui.Gold);
        int from = s.Left + keys.Length * (SlotSize + 3) + 3;
        // Beside the pictures, or over them where the window is narrow.
        int words = wide ? y - 2 : y - 4 - 3 * (int)MathF.Ceiling(SmallLine);
        if (!wide) from = s.Left;
        _smallFont.Draw(_content.Text("beginWith"), from, words, Ui.Gold);
        Explain(Listed([.. keys.Select(k => Told(Reward.Of(k)).Name)]), from, words + SmallLine, s.Right - from, Ui.Bright, wide ? s.Bottom + 4 : y);
        if (FootGo(_content.Text("beginGo", hero.Name), Ui.Gold))
        {
            Play("start");
            _profile.Begin(_content, hero.Id);
            (_monster, _scene) = (_first, Scene.Title);
            Persist();
            return;
        }
        if (FootBack()) { Play("back"); (_beginLater, _scene) = (true, Scene.Title); }
    }

    /// <summary>Before the first hero was chosen, whatever plays leads to the choice.</summary>
    private bool AskHero()
    {
        if (!_profile.NeedsHero) return false;
        _scene = Scene.Begin;
        _ui.Relight();
        return true;
    }

    // ---- The shelf ----

    private Scene _comicsBack, _comicBack;
    private string _comic = "";

    private void OpenComics(Scene back)
    {
        Play("tap");
        if (AskHero()) return;
        (_scene, _comicsBack) = (Scene.Comics, back);
        _ui.Relight();
    }

    private void OpenComic(string hero, Scene back)
    {
        Play("tap");
        if (AskHero()) return;
        (_scene, _comicBack, _comic) = (Scene.Comic, back, hero);
        _ui.Relight();
    }

    /// <summary>How a comic is doing, and how far its next panel is (-1 when it is whole).</summary>
    private (string Words, float Part, Color Color) ComicState(string hero)
    {
        int have = _profile.PanelsOf(hero), all = Comics.Of(_content, hero).Panels.Length, xp = _profile.ComicXp.GetValueOrDefault(hero), cost = _profile.NextCost(_content);
        string count = $"{have}/{all}";
        if (have >= all) return (_content.Text("comicDone"), 1, Ui.Gold);
        if (have == 0 && _profile.Comic != hero) return (_content.Text("comicShut", Math.Max(1, cost - xp)), (float)xp / cost, Ui.Soft);
        return (_content.Text(_profile.Comic == hero ? "comicGoing" : "comicPaused", count), (have + (float)xp / cost) / all, _profile.Comic == hero ? Ui.Gold : Color.White);
    }

    private void DrawComics()
    {
        Backdrop(0);
        Sheet s = Measure();
        bool wide = _view.Wide;
        int count = _content.Comics.Length, columns = wide ? Math.Min(count, 6) : 2, rows = (count + columns - 1) / columns;
        string how = _profile.SpareXp > 0 && _profile.NeedsComic(_content) ? _content.Text("comicsSpare", _profile.SpareXp) : _content.Text("comicsHow");
        int top = s.Top + 1 + Math.Min(wide ? 1 : 2, SmallWrap(how, s.Width).Count) * (int)MathF.Ceiling(SmallLine) + 2, high = (s.Bottom - top + 4) / rows;
        Rectangle Cell(int i) { (int x, int w) = Part(s.Left, s.Width, i % columns, columns, 4); return new Rectangle(x, top + i / columns * high, w, high - 4); }
        int open = _content.Comics.Count(k => _profile.PanelsOf(k.Id) > 0);
        OpenSheet(_content.Text("comics"), note: _content.Text("comicsOpen", open).Replace("{1}", $"{count}"), alpha: 246, windows: [.. Enumerable.Range(0, count).Select(i => Inside(Cell(i)))]);
        Explain(how, s.Left, s.Top, s.Width, Ui.Bright, top);
        for (int i = 0; i < count; i++)
        {
            string id = _content.Comics[i].Id;
            (string words, float part, Color _) = ComicState(id);
            Rectangle p = Cell(i);
            DrawPanel(p, id, 0, HeroOpen(KindOf(id)), id == _profile.Comic, words, bar: part, tab: HeroName(id), action: id == _profile.Comic ? "walk" : "idle");
            if (_ui.Hit((int)p.X, (int)p.Y, (int)p.Width, (int)p.Height, HeroName(id), main: id == _profile.Comic)) { OpenComic(id, Scene.Comics); return; }
        }
        if (_ui.Button(s.Left, s.Foot, FootBackWidth, FootHeight, _content.Text("back"))) { Play("back"); _scene = _comicsBack; return; }
        if (FootGo(_content.Text("collection"), Ui.Bright)) OpenCollection(Scene.Comics);
    }

    // ---- One comic ----

    private void DrawComic()
    {
        Backdrop(0);
        Sheet s = Measure();
        bool wide = _view.Wide;
        ComicDef comic = Array.Find(_content.Comics, k => k.Id == _comic) ?? _content.Comics[0];
        _comic = comic.Id;
        int have = _profile.PanelsOf(comic.Id), all = comic.Panels.Length, xp = _profile.ComicXp.GetValueOrDefault(comic.Id), cost = _profile.NextCost(_content), heroes = _content.Comics.Length;
        bool going = _profile.Comic == comic.Id, done = have >= all;
        string note = going || done || _profile.Comic == "" ? "" : have == 0 ? _content.Text("comicStart", HeroName(comic.Id)) : _content.Text("comicSwitch", HeroName(comic.Id));
        // While the comic that gets the XP gives way, it is said that nothing is lost.
        if (note != "" && !_profile.ComicDone(_content, _profile.Comic)) note = _content.Text("comicWaits", HeroName(_profile.Comic)).Replace("{1}", $"{_profile.ComicXp.GetValueOrDefault(_profile.Comic)}") + " " + note;

        const int face = 22;
        int y = s.Top, barW = s.Width, barX = s.Left, faces = wide ? heroes * (face + 3) : s.Width;
        int noteH = note == "" ? 0 : (int)(Math.Min(wide ? 1 : 3, SmallWrap(note, s.Width).Count) * SmallLine) + 3;
        if (wide) (barX, barW) = (s.Left + faces + 6, s.Width - faces - 6);
        int top = y + face + (wide ? 5 : 24), columns = wide ? all : 2, rows = (all + columns - 1) / columns, high = (s.Bottom - noteH - top + 4) / rows;
        Rectangle Cell(int i) { (int x, int w) = Part(s.Left, s.Width, i % columns, columns, 4); return new Rectangle(x, top + i / columns * high, w, high - 4); }
        OpenSheet(ComicName(comic.Id), note: $"${_profile.Gold}", alpha: 246, windows: [.. Enumerable.Range(0, all).Where(i => BodyOf(comic.Id, i) is not null).Select(i => Inside(Cell(i)))]);

        Rectangle Face(int i) { (int x, int w) = Part(s.Left, faces, i, heroes, 0); return new Rectangle(wide ? x : x + (w - face) * i / MathF.Max(1, heroes - 1), y, face, face); }
        if (_ui.Tabs(Face(0), Face(heroes - 1)) is var turn && turn != 0) { int to = (Array.IndexOf(_content.Comics, comic) + turn + heroes) % heroes; PlayChoice(to); _comic = _content.Comics[to].Id; return; }
        for (int i = 0; i < heroes; i++) if (FaceButton(Face(i), _content.Comics[i].Id, _content.Comics[i].Id == comic.Id)) { PlayChoice(i); _comic = _content.Comics[i].Id; return; }
        if (!wide) y += face + 2; else y += 1;
        string state = done ? _content.Text("comicDone") : going ? _content.Text("comicGoingHere") : ComicState(comic.Id).Words;
        string count = _content.Text("panelsOf", have).Replace("{1}", $"{all}");
        _smallFont.Draw(count, barX, y, Ui.Gold);
        state = SmallClip(state, barW - SmallWidth(count) - 6);
        _smallFont.Draw(state, barX + barW - SmallWidth(state), y, going ? Ui.Bright : Ui.Soft);
        XpBar(barX, y + 9, barW, 11, done ? cost : xp, done ? cost : xp, cost);

        for (int i = 0; i < all; i++)
        {
            Rectangle p = Cell(i);
            bool open = i < have, next = i == have;
            DrawPanel(p, comic.Id, i, open, next, under: next ? _content.Text("left", Math.Max(1, cost - xp)) : "");
            // A touch on what was opened goes to where it is put on.
            if (!_ui.Hit((int)p.X, (int)p.Y, (int)p.Width, (int)p.Height, $"{i + 1}")) continue;
            if (!open) { Play("deny"); continue; }
            OpenCollection(Scene.Comic, Comics.Panel(_content, comic.Id, i).OrderBy(r => r.Type is "look" or "color" or "hat" or "effect" ? 0 : r.Type == "gold" ? 2 : 1).First());
            return;
        }
        if (note != "") Explain(note, s.Left, s.Bottom - noteH + 3, s.Width, Ui.Bright, s.Bottom + 1);

        if (going || done)
        {
            if (FootGo(_content.Text("play"), Ui.Gold)) { Play("tap"); if (have > 0) _monster = KindOf(comic.Id); _scene = Scene.Select; return; }
        }
        else if (FootGo(_content.Text("comicFollow"), Ui.Gold))
        {
            Play(_profile.Follow(_content, comic.Id) > 0 ? "evolve" : "buy");
            Persist();
            return;
        }
        if (FootBack()) { Play("back"); _scene = _comicBack; }
    }

    /// <summary>The face of a hero to touch: in the dark while it is shut, and with a dot on the comic that gets the XP.</summary>
    private bool FaceButton(Rectangle at, string hero, bool chosen)
    {
        int x = (int)at.X, y = (int)at.Y, side = (int)at.Width;
        bool open = HeroOpen(KindOf(hero));
        Ui.Box(x, y, side, side, SlotFill, chosen ? Ui.Bright : open ? Ui.Gold : Dim);
        Icon($"body_{hero}_1", x + 2, y + 2, open ? null : Shut, size: side - 4);
        if (hero == _profile.Comic && !_profile.ComicDone(_content, hero)) { Raylib.DrawCircleV(new(x + side - 4, y + 4), 3, PageInk); Raylib.DrawCircleV(new(x + side - 4, y + 4), 2, Ui.Gold); }
        return _ui.Hit(x, y, side, side, HeroName(hero));
    }

    // ---- The end of a run: the bar fills with the XP of the run, and each panel that it opens is shown ----

    private Simulation? _countedRun;
    private float _xpLeft, _xpIn, _xpWas, _xpTick;
    private string _xpComic = "";
    private int _xpPanels, _xpTotal;
    private readonly List<int> _xpOpened = [];
    private bool Counting => _xpLeft > 0;

    /// <summary>The comic that got the XP had no more panels to give.</summary>
    private bool XpFull => _xpComic == "" || _xpPanels >= Comics.Of(_content, _xpComic).Panels.Length;
    private int XpCost => Comics.Cost(_content, _xpTotal);

    private void CountXp(Simulation sim)
    {
        if (!ReferenceEquals(_countedRun, sim))
        {
            (_countedRun, _xpLeft, _xpTick) = (sim, _profile.XpGained, 0);
            (_xpComic, _xpPanels, int xp, _xpTotal) = _profile.XpFrom;
            _xpIn = _xpWas = xp;
            _xpOpened.Clear();
            if (XpFull) _xpLeft = 0;
        }
        if (!Counting) return;
        float seconds = _content.Graphics.ComicFill;
        PourShown(seconds <= 0 ? _xpLeft : XpCost * _delta / seconds);
        if ((_xpTick -= _delta) <= 0 && Counting) { _xpTick = 0.09f; Play("coin"); }
    }

    private void PourShown(float xp)
    {
        xp = MathF.Min(xp, _xpLeft);
        _xpLeft -= xp;
        _xpIn += xp;
        while (!XpFull && _xpIn >= XpCost)
        {
            _xpIn -= XpCost;
            _xpWas = 0;
            _xpOpened.Add(_xpPanels++);
            _xpTotal++;
            Play("evolve");
            _ui.Relight();
        }
        if (XpFull) _xpLeft = 0;
    }

    /// <summary>A way out of the result: whatever was still to be shown comes first, at once. True when it can go.</summary>
    private bool DoneCounting()
    {
        if (!Counting) return true;
        PourShown(_xpLeft);
        return false;
    }

    private int EarnedHeight => 46 + (_profile.XpBonus.Count > 1 ? (int)SmallLine : 0);

    /// <summary>The comic, its bar with the XP of the run, and where that XP came from.</summary>
    private void DrawEarned(int x, int y, int w)
    {
        int h = EarnedHeight;
        Ui.Box(x, y, w, h, Mix(Ui.Panel, Ui.Gold, 0.08f) with { A = 240 }, Ui.Gold);
        string plus = $"+{_profile.XpGained} XP";
        int plusW = GameFont.Width(plus);
        _font.Draw(plus, x + w - 6 - plusW, y + 4, Ui.Bright);
        string title = _xpComic == "" ? _content.Text("xpSaved") : ComicName(_xpComic);
        _font.StartAt(title, x + 6, y + 9, w - 18 - plusW, Ui.Gold);
        bool full = XpFull;
        XpBar(x + 6, y + 17, w - 12, 12, full ? XpCost : _xpIn, full ? XpCost : _xpWas, XpCost);
        float line = y + 32;
        foreach ((string text, int xp) in _profile.XpBonus) { _smallFont.Draw(SmallClip($"{_content.Text(text)}: +{xp} XP", w - 12), x + 6, line, Ui.Bright); line += SmallLine; }
        string gold = _content.Text("goldFrom", _earned) + (_earned > _runGold ? _content.Text("goldMissions", _earned - _runGold) : "");
        if (_profile.XpBonus.Count < 2 || line + SmallLine <= y + h) _smallFont.Draw(SmallClip(gold, w - 12), x + 6, line, Ui.Soft);
    }

    /// <summary>The panels that the run opened, side by side; each one leads to the collection.</summary>
    private Rectangle[] OpenedCells(Rectangle area)
    {
        int count = Math.Min(3, _xpOpened.Count);
        return [.. Enumerable.Range(0, count).Select(i => { (int x, int w) = Part((int)area.X, (int)area.Width, i, count, 4); return new Rectangle(x, area.Y, w, area.Height); })];
    }

    private void DrawOpened(Rectangle[] cells)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            int panel = _xpOpened[_xpOpened.Count - cells.Length + i];
            Rectangle p = cells[i];
            DrawPanel(p, _xpComic, panel, true, false, action: "win");
            if (_ui.Hit((int)p.X, (int)p.Y, (int)p.Width, (int)p.Height, $"{panel + 1}")) { OpenCollection(Scene.Result, Comics.Panel(_content, _xpComic, panel)[0]); return; }
        }
    }

    private string OpenedWords => _xpOpened.Count == 0 ? "" : _xpOpened.Contains(0) ? _content.Text("newHero") : _xpOpened.Count == 1 ? _content.Text("panelOpened", _xpOpened[0] + 1) : _content.Text("panelsOpened", _xpOpened.Count);

    /// <summary>The comic that got the XP is whole: where does the next go? One touch on a face. Returns where the next thing goes.</summary>
    private int DrawNextComic(int x, int y, int w)
    {
        _smallFont.Draw(SmallClip(_content.Text("nextXp"), w), x, y, Ui.Gold);
        y += SectionGap;
        string[] left = [.. _content.Comics.Select(k => k.Id).Where(id => !_profile.ComicDone(_content, id))];
        for (int i = 0; i < left.Length; i++)
        {
            (int fx, int fw) = Part(x, w, i, Math.Max(left.Length, 6), 3);
            if (!FaceButton(new Rectangle(fx, y, Math.Min(fw, 26), Math.Min(fw, 26)), left[i], false)) continue;
            Play(_profile.Follow(_content, left[i]) > 0 ? "evolve" : "buy");
            Persist();
        }
        return y + 28;
    }
}
