using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The 16-bit icons of weapons, items, offers, characters and challenges. tools/IconGen draws them.
public sealed partial class GameApp
{
    /// <summary>Side of an icon, and of the slot that frames it.</summary>
    private const int IconSize = 24, SlotSize = 28;
    private const string NoIcon = "unknown";
    private static readonly Color SlotFill = new(12, 12, 32, 235), Dim = new(96, 100, 130, 255);

    private readonly Atlas _icons = new("assets/sprites/icons.json");
    private string? _pauseIcon;

    /// <summary>The icon of a decision card.</summary>
    private static string IconOf(Simulation sim, Card card) => card.Kind switch
    {
        CardKind.NewPower or CardKind.PowerUp => "power_" + card.Id,
        CardKind.Protocol => "protocol_" + card.Id.Split('|')[0],
        CardKind.Module or CardKind.Buy => "module_" + card.Id,
        CardKind.Copy => "module_" + card.Id.Split('|')[0],
        CardKind.Stat => "stat_" + card.Id,
        CardKind.Evolve => $"body_{sim.Monster.Id}_{int.Parse(card.Id) + 1}",
        CardKind.Npc => $"offer_{card.Id}_{(int)card.Value}",
        CardKind.Heal => "card_heal",
        CardKind.Bits => "card_bits",
        CardKind.Mine => "card_mine",
        CardKind.Deal => "deal_" + card.Id,
        CardKind.Curse => "card_curse",
        CardKind.OpenZip => "card_zip",
        CardKind.CallBoss => "card_boss",
        CardKind.LeaveWin => "card_win",
        CardKind.Stay => "card_stay",
        CardKind.Pirate => "card_pirate",
        CardKind.Quarantine => "card_quarantine",
        _ => "card_leave",
    };

    /// <summary>Who is making the offer, if it is a person of the map.</summary>
    private static string? SpeakerOf(Simulation sim, Decision decision) =>
        decision.Source switch
        {
            { Kind: StructureKind.Npc } who when who.Variant < sim.Residents.Length => "body_" + sim.Residents[who.Variant].Model,
            { Kind: StructureKind.Seller } => "body_seller",
            _ => null,
        };

    /// <summary>One icon. Content added without an icon shows a question mark.</summary>
    private void Icon(string name, int x, int y, Color? tint = null, bool half = false, int size = 0)
    {
        SpriteInfo icon = _icons.Find(name) ?? _icons.Get(NoIcon);
        if (size == 0) size = half ? IconSize / 2 : IconSize;
        _ui.Probe?.Icons.Add((new Rectangle(x, y, size, size), name));
        _icons.DrawSized(icon, x, y, size, tint ?? Color.White);
    }

    /// <summary>An icon in a frame of its own.</summary>
    private void IconSlot(string name, int x, int y, Color? border = null, Color? tint = null)
    {
        Ui.Box(x, y, SlotSize, SlotSize, SlotFill, border ?? Ui.Border);
        Icon(name, x + 2, y + 2, tint);
    }

    private string PerLevel(ProtocolDef p) =>
        p.Text.Contains("{0}") ? $"{p.Text.Replace("{0}", $"{MathF.Round(p.Value * (p.Value < 1 ? 100 : 1))}")} {_content.Text("perLevel")}" : p.Text;

    /// <summary>One thing carried: its icon, the number over it and what a touch tells about it.</summary>
    private readonly record struct Carried(string Icon, string Count, string Name, string Text, Color Border);

    /// <summary>One kind of thing carried. Slots is how many fit in all, or 0 when there is no limit.</summary>
    private sealed record CarriedGroup(string Title, Color Color, List<Carried> Things, int Slots = 0)
    {
        public int Cells => Math.Max(Things.Count, Slots);
        public string Count => Slots > 0 ? $"{Things.Count}/{Slots}" : $"{Things.Count}";
    }

    private const int CellSize = IconSize + 2, GroupTitle = 11, GroupGap = 3; // each icon in a frame
    private readonly Dictionary<string, int> _pausePages = [];

    private CarriedGroup[] CarriedBy(Simulation sim)
    {
        string level = _content.Text("level");
        PlayerState p = sim.Player;
        return
        [
            new(_content.Text("file_powers"), Ui.Gold,
                [.. p.Powers.Select(s => new Carried("power_" + s.Def.Id, $"{s.Level}", $"{s.Def.Name} {level}{s.Level}", s.Def.Text, Ui.Gold))], sim.PowerSlots),
            new(_content.Text("file_protocols"), Ui.Bright,
                [.. p.Protocols.Select(o => new Carried("protocol_" + o.Key.Id, $"{o.Value}", $"{o.Key.Name} {level}{o.Value}", PerLevel(o.Key), Ui.Bright))], sim.ProtocolSlots),
            new(_content.Text("file_modules"), Ui.Bright,
                [.. p.Modules.GroupBy(m => m.Id).Select(g => new Carried("module_" + g.Key, g.Count() > 1 ? $"x{g.Count()}" : "", g.First().Name, g.First().Text, RarityColors[Offers.RarityOf(g.First())])),
                    .. _content.Deals.Where(d => p.Deals.Contains(d.Id)).Select(d => new Carried("deal_" + d.Id, "", d.Name, d.Text, Ui.Token))]),
            new(_content.Text("groupStatus"), Ui.Bright, [.. Gained(p)]),
        ];

        IEnumerable<Carried> Gained(PlayerState of)
        {
            foreach (string stat in Stats.All.ToArray())
            {
                if (of.Gained[stat] == 0) continue;
                string amount = Offers.Format(stat, of.Gained[stat]);
                // People also take some of an attribute away.
                bool less = of.Gained[stat] < 0;
                string told = _content.Text("st_" + stat, amount);
                yield return new("stat_" + stat, less ? amount : "+" + amount, _content.Text("groupStatus"), less ? told.TrimStart('+') : told, less ? Lost : Ui.Border);
            }
        }
    }

    /// <summary>
    /// Everything the hero carries, in one group for each kind, with the empty slots in sight. A touch on an icon tells what it is.
    /// </summary>
    private void DrawCarried(Simulation sim, int x, int y, int width, int bottom)
    {
        CarriedGroup[] groups = CarriedBy(sim);
        Carried[] all = [.. groups.SelectMany(g => g.Things)];
        if (all.Length == 0) return;
        Carried chosen = all[Math.Max(0, Array.FindIndex(all, a => a.Icon == _pauseIcon))];
        foreach (string line in GameFont.Wrap(chosen.Name, width).Take(1)) _font.Draw(line, x, y, chosen.Border);
        int lines = _view.Wide ? 1 : 2, top = y + 14 + lines * 10, row = 0;
        foreach (string line in GameFont.Wrap(chosen.Text, width).Take(lines)) _font.Draw(line, x, y + 11 + row++ * 10, Ui.Bright);

        // Tall: one group under the other. Wide: what has slots on the left, the rest on the right.
        if (!_view.Wide) { DrawGroups(groups, chosen, x, top, width, bottom); return; }
        int left = Math.Clamp(Math.Max(sim.PowerSlots, sim.ProtocolSlots) * CellSize, 4 * CellSize, width / 2 - 6);
        DrawGroups(groups[..2], chosen, x, top, left, bottom);
        DrawGroups(groups[2..], chosen, x + left + 12, top, width - left - 12, bottom);
    }

    private void DrawGroups(CarriedGroup[] groups, Carried chosen, int x, int y, int width, int bottom)
    {
        int columns = width / CellSize;
        // A row for each, then the rows left over go to who needs them.
        int[] rows = [.. groups.Select(_ => 1)];
        int spare = (bottom - y - groups.Length * (GroupTitle + CellSize) - (groups.Length - 1) * GroupGap) / CellSize;
        for (bool given = true; given && spare > 0;)
        {
            given = false;
            for (int i = 0; i < groups.Length && spare > 0; i++)
                if (groups[i].Cells > rows[i] * columns) { rows[i]++; spare--; given = true; }
        }
        for (int i = 0; i < groups.Length; i++)
        {
            DrawGroup(groups[i], chosen, x, y, columns, rows[i] * columns);
            y += GroupTitle + rows[i] * CellSize + GroupGap;
        }
    }

    private void DrawGroup(CarriedGroup group, Carried chosen, int x, int y, int columns, int room)
    {
        _font.Draw(group.Title, x, y, group.Color);
        _font.Draw(group.Count, x + GameFont.Width(group.Title) + 5, y, Ui.Soft);
        y += GroupTitle;
        if (group.Cells == 0) { _font.Draw(_content.Text("noneYet"), x, y + 7, Ui.Soft); return; }

        // What does not fit goes to further pages, turned by the last cell.
        bool paged = group.Cells > room && room > 1;
        int each = paged ? room - 1 : room, pages = (group.Cells + each - 1) / each;
        int page = _pausePages.GetValueOrDefault(group.Title) % pages;
        for (int cell = 0; cell < each && page * each + cell < group.Cells; cell++)
        {
            int ix = x + cell % columns * CellSize, iy = y + cell / columns * CellSize, i = page * each + cell;
            if (i >= group.Things.Count) { Ui.Box(ix, iy, CellSize, CellSize, SlotFill, Dim); continue; } // an empty slot
            Carried one = group.Things[i];
            Ui.Box(ix, iy, CellSize, CellSize, one.Icon == chosen.Icon ? Ui.Border : SlotFill, one.Border);
            Icon(one.Icon, ix + 1, iy + 1);
            if (one.Count != "") _font.Draw(one.Count, ix + CellSize - 2 - GameFont.Width(one.Count), iy + 15, Color.White);
            if (_ui.Hit(ix, iy, CellSize, CellSize, "")) { Play("tap"); _pauseIcon = one.Icon; }
        }
        if (!paged) return;
        int lastX = x + (room - 1) % columns * CellSize, lastY = y + (room - 1) / columns * CellSize;
        string turn = $"{page + 1}/{pages}";
        Ui.Box(lastX, lastY, CellSize, CellSize, SlotFill, Ui.Gold);
        _font.Center(turn, lastX + CellSize / 2, lastY + 8, Ui.Gold);
        if (_ui.Hit(lastX, lastY, CellSize, CellSize, "")) { Play("tap"); _pausePages[group.Title] = page + 1; }
    }
}
