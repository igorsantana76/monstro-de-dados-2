using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The collection (decision 162): all that the comics give, open or not, and where the looks and the pets are put on.
public sealed partial class GameApp
{
    private static readonly string[] CollectionTabs = ["hero", "looks", "pet", "weapon", "upgrade", "item"];
    private Scene _collectionBack;
    private int _collectionTab;
    private readonly string[] _collectionSeen = new string[6];
    private string _dressing = ""; // the hero whose looks are on the screen

    private void OpenCollection(Scene back, Reward? show = null)
    {
        Play("tap");
        if (AskHero()) return;
        (_scene, _collectionBack) = (Scene.Collection, back);
        if (KindOf(_dressing) < 0) _dressing = _content.Monsters[_monster].Id;
        _ui.Relight();
        if (show is not { } r || r.Type == "gold") return;
        bool looks = Content.CosmeticTypes.Contains(r.Type) && r.Type != "pet";
        _collectionTab = Array.IndexOf(CollectionTabs, looks ? "looks" : r.Type);
        if (looks) _dressing = Cosmetic(r.Id)!.Hero; else _collectionSeen[_collectionTab] = r.Id;
    }

    private void DrawCollection()
    {
        Backdrop(0);
        Sheet s = Measure();
        bool wide = _view.Wide;
        string tab = CollectionTabs[_collectionTab];
        int columns = wide ? 6 : 3, tabH = 18, top = s.Top + (6 / columns) * (tabH + 2) + 2;
        Rectangle Tabs(int i) { (int x, int w) = Part(s.Left, s.Width, i % columns, columns, 3); return new Rectangle(x, s.Top + i / columns * (tabH + 2), w, tabH); }

        // A window in the sheet for the body, wherever there is one: the looks, a hero, a pet.
        bool bodies = tab is "looks" or "hero" or "pet";
        int left = wide ? s.Width * 2 / 5 : s.Width, faces = tab == "looks" ? 25 : 0;
        int pictureTop = top + faces, pictureH = wide ? s.Bottom - pictureTop : Math.Clamp((s.Bottom - pictureTop) * 42 / 100, 50, 150);
        var picture = new Rectangle(s.Left, pictureTop, left, pictureH);
        string[] everything = [.. Comics.Everything(_content)];
        int have = everything.Count(k => Reward.Of(k) is var r && _profile.Has(_content, r.Type, r.Id));
        OpenSheet(_content.Text("collection"), note: _content.Text("ofAll", have).Replace("{1}", $"{everything.Length}"), alpha: 246, windows: bodies ? [Inside(picture)] : []);

        int turn = _ui.Tabs(Tabs(0), Tabs(5));
        for (int i = 0; i < 6; i++)
        {
            Rectangle at = Tabs(i);
            if (_ui.Button((int)at.X, (int)at.Y, (int)at.Width, tabH, _content.Text("tab_" + CollectionTabs[i]), i == _collectionTab ? Ui.Gold : null)) turn = i - _collectionTab;
        }
        if (turn != 0) { _collectionTab = (_collectionTab + turn + 6) % 6; PlayChoice(_collectionTab); return; }

        string comic = tab == "looks" ? DrawLooks(s, top, picture) : DrawThings(s, top, tab, picture, bodies);
        if (_scene != Scene.Collection) return;
        if (comic != "" && FootGo(_content.Text("seeComic"), Ui.Bright)) { OpenComic(comic, Scene.Collection); return; }
        if (FootBack()) { Play("back"); _scene = _collectionBack == Scene.Comic && _comic == "" ? Scene.Title : _collectionBack; }
    }

    /// <summary>One kind of thing: all of them in a grid, and the one that was touched with what it does and where it is opened. Returns its comic.</summary>
    private string DrawThings(Sheet s, int top, string type, Rectangle picture, bool bodies)
    {
        bool wide = _view.Wide;
        string[] ids = type switch
        {
            "hero" => [.. _content.Monsters.Select(m => m.Id)], "weapon" => [.. _content.Powers.Select(p => p.Id)], "upgrade" => [.. _content.Protocols.Select(p => p.Id)],
            "item" => [.. _content.Modules.Select(m => m.Id)], _ => [.. _content.Cosmetics.Where(o => o.Type == "pet").Select(o => o.Id)],
        };
        bool Open(string id) => _profile.Has(_content, type, id);
        ids = [.. ids.OrderBy(id => !Open(id))];
        ref string seen = ref _collectionSeen[_collectionTab];
        if (Array.IndexOf(ids, seen) < 0) seen = ids[0];
        string id = seen;
        var told = Told(new Reward(type, id));
        bool open = Open(id);
        string place = PlaceWords(type, id), worn = WornBy(_monster).Pet;
        string state = open ? type == "pet" && worn == id ? _content.Text("inUse") : told.Kind : place;
        int listX = wide ? (int)(picture.X + picture.Width) + 10 : s.Left, listW = s.Right - listX, y;
        if (bodies)
        {
            Rectangle inside = Inside(picture);
            if (!open) Board(inside, type == "pet" ? DarkWall : new Color(66, 70, 84, 255));
            if (type == "hero") Showcase(inside, Dress(KindOf(id), 0, open ? WornBy(KindOf(id)) : Outfit.None), KindOf(id), open);
            else
            {
                Model3D pet = _stage.Models.Get("pet_" + id);
                float size = MathF.Min(inside.Height * 0.5f, inside.Width * 0.5f) / 20;
                Show(new Dressed(pet, [], uint.MaxValue, 1), new(inside.X + inside.Width / 2, inside.Y + inside.Height * 0.72f), size, open ? "win" : "idle", 0.5f, open ? Look.Plain : new Look(new Color(5, 6, 14, 255), 0, 1));
            }
            string about = open || type == "hero" ? $"{told.Name}: {told.Text}" 
                : _content.Text("surprise_pet") is { Length: > 0 } secret ? char.ToUpper(secret[0]) + secret[1..] : "";
            Caption(picture, about, Color.White, state);
            Frame(picture, false);
            y = wide ? top : (int)(picture.Y + picture.Height) + 4;
        }
        else
        {
            int w = wide ? (int)picture.Width : s.Width, lines = SmallWrap(told.Text, wide ? w - 12 : w - SlotSize - 16).Count, high = wide ? s.Bottom - top : Math.Max(SlotSize + 10, 22 + (int)(Math.Min(4, lines) * SmallLine));
            Ui.Box(s.Left, top, w, high, Mix(Ui.Panel, Ui.Gold, 0.08f) with { A = 240 }, open ? Ui.Gold : Dim);
            IconSlot(told.Icon, s.Left + 5, top + 5, open ? Ui.Gold : Dim, open ? null : Shut);
            int tx = s.Left + SlotSize + 10, tw = s.Left + w - 5 - tx;
            _font.StartAt(told.Name, tx, top + 10, tw, Ui.Gold);
            _smallFont.Draw(SmallClip(state, tw), tx, top + 17, open ? Ui.Soft : Ui.Bright);
            if (wide) Explain(told.Text, s.Left + 6, top + SlotSize + 11, w - 12, Ui.Bright, top + high - 1); else Explain(told.Text, tx, top + 26, tw, Ui.Bright, top + high);
            y = wide ? top : top + high + 5;
        }
        int foot = s.Bottom;
        if (type == "pet")
        {
            // A pet goes with every hero, so it is put on for all of them at once.
            foot -= 24;
            (int x1, int w1) = Part(listX, listW, 0, 2, 4);
            (int x2, int w2) = Part(listX, listW, 1, 2, 4);
            if (_ui.Button(x1, foot + 2, w1, 22, _content.Text("petNone"), worn == "" ? Ui.Gold : null)) TakePet("");
            if (_ui.Button(x2, foot + 2, w2, 22, _content.Text(!open ? "shutShort" : worn == id ? "inUse" : "use"), open && worn != id ? Ui.Gold : null))
            {
                if (open) TakePet(id); else Play("deny");
            }
        }
        // As many in a row as it takes for all of them to be there; twice as large when there are few.
        int pitch = 2 * IconSize + 7, perRow = Math.Clamp((listW + 3) / pitch, 1, ids.Length);
        if ((ids.Length + perRow - 1) / perRow * pitch > foot - y) (pitch, perRow) = (SlotSize + 3, Math.Clamp((listW + 3) / (SlotSize + 3), 1, ids.Length));
        while ((ids.Length + perRow - 1) / perRow * pitch > foot - y && pitch > 20) { pitch--; perRow = Math.Min(ids.Length, (listW + 3) / pitch); }
        int box = pitch - 3, from = listX + (listW - perRow * pitch + 3) / 2;
        for (int i = 0; i < ids.Length; i++)
        {
            int x = from + i % perRow * pitch, at = y + i / perRow * pitch;
            bool mine = Open(ids[i]);
            Ui.Box(x, at, box, box, mine ? SlotFill : DeepBlue, ids[i] == id ? Ui.Bright : mine ? Ui.Gold : Dim);
            Icon(Told(new Reward(type, ids[i])).Icon, x + 2, at + 2, mine ? null : type == "pet" ? new Color(10, 12, 24, 255) : Shut, size: box - 4);
            if (_ui.Hit(x, at, box, box)) { PlayChoice(i % 6); seen = ids[i]; }
        }
        return Comics.Place(_content, type, id)?.Comic ?? "";
    }

    private void TakePet(string id)
    {
        PlaySwitch(id != "");
        foreach (MonsterDef m in _content.Monsters) _profile.Wear(m.Id, _profile.Wears(_content, m.Id).With("pet", id));
        Persist();
    }

    /// <summary>A hero as large as the window allows, turning a little.</summary>
    private void Showcase(Rectangle inside, Dressed who, int kind, bool open)
    {
        float size = MathF.Min(inside.Height * 0.8f / (who.Height * 1.3f), inside.Width / 40f);
        Stand(who, kind, new(inside.X + inside.Width / 2, inside.Y + inside.Height * 0.84f), size, "idle", 0.15f + MathF.Sin((float)_now * 0.8f) * 0.5f, open ? Look.Plain : new Look(new Color(150, 152, 165, 255)));
    }

    /// <summary>What a hero can wear. Colour or whole look, one at a time; hat and effect apart. Returns its comic.</summary>
    private string DrawLooks(Sheet s, int top, Rectangle picture)
    {
        bool wide = _view.Wide;
        int count = _content.Monsters.Length, w = (int)picture.Width, side = Math.Min(22, w / count - 2);
        Rectangle Face(int i) => new(s.Left + (w - side) * i / Math.Max(1, count - 1), top + (22 - side) / 2, side, side);
        for (int i = 0; i < count; i++) if (FaceButton(Face(i), _content.Monsters[i].Id, _content.Monsters[i].Id == _dressing)) { PlayChoice(i); _dressing = _content.Monsters[i].Id; return ""; }
        string hero = _dressing;
        int kind = KindOf(hero);
        bool open = HeroOpen(kind);
        Outfit worn = _profile.Wears(_content, hero);
        Rectangle inside = Inside(picture);
        if (!open) Board(inside, new Color(66, 70, 84, 255));
        Showcase(inside, Dress(kind, 0, worn), kind, open);
        string[] on = [.. new[] { worn.Look != "" ? worn.Look : worn.Color, worn.Look != "" ? "" : worn.Hat, worn.Effect }.Where(id => id != "").Select(id => Cosmetic(id)!.Name)];
        Caption(picture, on.Length == 0 ? HeroName(hero) : $"{HeroName(hero)}: {Listed(on)}", Color.White);
        Frame(picture, false);

        int from = wide ? (int)(picture.X + picture.Width) + 10 : s.Left, across = s.Right - from, y = wide ? top : (int)(picture.Y + picture.Height) + 4;
        CosmeticDef[] own = [.. _content.Cosmetics.Where(o => o.Hero == hero && o.Type != "pet")];
        // Two groups, each with "as it was" first.
        Group("looksBody", [.. own.Where(o => o.Type is "color" or "look")], worn.Color == "" && worn.Look == "", () => worn with { Color = "", Look = "" });
        Group("looksHat", [.. own.Where(o => o.Type == "hat")], worn.Hat == "", () => worn with { Hat = "" });
        Group("looksEffect", [.. own.Where(o => o.Type == "effect")], worn.Effect == "", () => worn with { Effect = "" });
        return hero;

        void Group(string title, CosmeticDef[] all, bool plain, Func<Outfit> none)
        {
            y = Section(_content.Text(title), from, y, across);
            int columns = Math.Max(2, Math.Min(across / 58, 3)), cells = all.Length + 1, rows = (cells + columns - 1) / columns, after = title == "looksBody" ? 2 : title == "looksHat" ? 1 : 0;
            // The groups share the height that is left, each with its title.
            int high = Math.Clamp((s.Bottom - y - after * (SectionGap + 2)) / (rows + after) - 2, 14, 34);
            for (int i = 0; i < cells; i++)
            {
                (int x, int each) = Part(from, across, i % columns, columns, 3);
                int at = y + i / columns * (high + 2);
                CosmeticDef? o = i == 0 ? null : all[i - 1];
                bool mine = o is null || _profile.Has(_content, o.Type, o.Id), used = o is null ? plain : worn.Of(o.Type) == o.Id && (o.Type != "color" || worn.Look == "");
                Ui.Box(x, at, each, high, mine ? Ui.Panel : SlotFill with { A = 140 }, used ? Ui.Gold : mine ? Ui.Border : Dim);
                string icon = o is null ? title == "looksBody" ? $"body_{hero}_1" : title == "looksHat" ? "" : "power_" + _content.Monsters[kind].Power : $"{o.Type}_{o.Id}";
                int size = Math.Min(24, high - 4);
                if (icon != "") Icon(icon, x + 3, at + (high - size) / 2, mine ? null : o!.Type == "look" ? new Color(10, 12, 24, 255) : Shut, size: size);
                int tx = x + (icon != "" ? size + 6 : 4), tw = x + each - 3 - tx;
                string name = o is null ? _content.Text(title == "looksHat" ? "hatNone" : "plain") : mine ? o.Name : _content.Text("panelShort", (Comics.Place(_content, o.Type, o.Id)?.Panel ?? 0) + 1);
                List<string> words = SmallWrap(name, tw);
                float line = at + (high - Math.Min(words.Count, 3) * SmallLine) / 2;
                Color ink = used ? Ui.Gold : mine ? Ui.Bright : Ui.Soft;
                if (words.Count == 1) _smallFont.StartAt(name, tx, at + high / 2f, tw, ink); else Small(words.Take(3), tx, line, ink);
                if (!_ui.Hit(x, at, each, high, name)) continue;
                if (!mine || !open) { Play("deny"); continue; }
                PlayChoice(i);
                // A colour and a whole look take each other's place.
                Outfit now = o is null ? none() : o.Type == "look" ? worn with { Look = o.Id, Color = "" } : o.Type == "color" ? worn with { Color = o.Id, Look = "" } : worn.With(o.Type, o.Id);
                _profile.Wear(hero, now);
                Persist();
            }
            y += rows * (high + 2) + 2;
        }
    }
}
