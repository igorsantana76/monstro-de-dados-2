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
        decision.Source is { Kind: StructureKind.Npc } who && who.Variant < sim.Residents.Length ? "body_" + sim.Residents[who.Variant].Model : null;

    /// <summary>One icon. Content added without an icon shows a question mark.</summary>
    private void Icon(string name, int x, int y, Color? tint = null, bool half = false)
    {
        SpriteInfo icon = _icons.Find(name) ?? _icons.Get(NoIcon);
        int size = half ? IconSize / 2 : IconSize;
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

    /// <summary>
    /// Everything the hero carries, as icons with their level or number. A touch on one tells what it is, and what does not fit ends in a count.
    /// </summary>
    private void DrawCarried(Simulation sim, int x, int y, int width, int bottom)
    {
        var all = new List<(string Icon, string Count, string Name, string Text, Color Border)>();
        string level = _content.Text("level");
        foreach (PowerSlot s in sim.Player.Powers) all.Add(("power_" + s.Def.Id, $"{s.Level}", $"{s.Def.Name} {level}{s.Level}", s.Def.Text, Ui.Gold));
        foreach ((ProtocolDef p, int n) in sim.Player.Protocols)
            all.Add(("protocol_" + p.Id, $"{n}", $"{p.Name} {level}{n}", PerLevel(p), Ui.Bright));
        foreach (IGrouping<string, ModuleDef> g in sim.Player.Modules.GroupBy(m => m.Id))
            all.Add(("module_" + g.Key, g.Count() > 1 ? $"x{g.Count()}" : "", g.First().Name, g.First().Text, RarityColors[Math.Min(g.First().Rarity + 1, 4)]));
        if (all.Count == 0) return;
        int chosen = Math.Max(0, all.FindIndex(a => a.Icon == _pauseIcon));
        foreach (string line in GameFont.Wrap(all[chosen].Name, width).Take(1)) _font.Draw(line, x, y, all[chosen].Border);
        int lines = _view.Wide ? 1 : 2, top = y + 14 + lines * 10;
        int row = 0;
        foreach (string line in GameFont.Wrap(all[chosen].Text, width).Take(lines)) _font.Draw(line, x, y + 11 + row++ * 10, Ui.Bright);

        const int side = IconSize + 2; // each in a frame
        int columns = width / side, room = Math.Max(1, (bottom - top) / side) * columns;
        for (int i = 0; i < Math.Min(all.Count, room); i++)
        {
            var one = all[i];
            int ix = x + i % columns * side, iy = top + i / columns * side;
            if (i == room - 1 && all.Count > room) { _font.Draw($"+{all.Count - i}", ix + 4, iy + 8, Ui.Soft); break; }
            Ui.Box(ix, iy, side, side, i == chosen ? Ui.Border : SlotFill, one.Border);
            Icon(one.Icon, ix + 1, iy + 1);
            if (one.Count != "") _font.Draw(one.Count, ix + side - 2 - GameFont.Width(one.Count), iy + 15, Color.White);
            if (_ui.Hit(ix, iy, side, side, "")) { Play("tap"); _pauseIcon = one.Icon; }
        }
    }
}
