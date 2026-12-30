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

    private readonly Atlas _icons;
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

    /// <summary>A rectangular icon drawn at exactly these pixels, for the boss faces.</summary>
    private void IconRect(string name, int x, int y, int width, int height, Color? tint = null)
    {
        SpriteInfo icon = _icons.Find(name) ?? _icons.Get(NoIcon);
        _ui.Probe?.Icons.Add((new Rectangle(x, y, width, height), name));
        _icons.DrawSized(icon, x, y, width, height, tint ?? Color.White);
    }

    /// <summary>An icon in a frame of its own.</summary>
    private void IconSlot(string name, int x, int y, Color? border = null, Color? tint = null)
    {
        Ui.Box(x, y, SlotSize, SlotSize, SlotFill, border ?? Ui.Border);
        Icon(name, x + 2, y + 2, tint);
    }

    private string PerLevel(ProtocolDef p) =>
        p.Text.Contains("{0}") ? $"{p.Text.Replace("{0}", $"{MathF.Round(p.Value * (p.Value < 1 ? 100 : 1))}")} {_content.Text("perLevel")}" : p.Text;
}
