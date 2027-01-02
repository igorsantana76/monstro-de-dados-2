using Game.Core.Net;

namespace Game.Core;

/// <summary>How one build judges the cards. <see cref="Stats"/> is what each attribute is worth to it.</summary>
public sealed record BuildDef(string Id, string Name, string Text, float NewPower, float PowerUp, float Other, Dictionary<string, float> Stats);

/// <param name="Suggested">The build of each character, by the character's id.</param>
public sealed record BuildRules(Dictionary<string, string> Suggested, int SoloDifficulties, float NoticeSeconds, int NoticeMost, float RarityBonus, CustomRules Custom, BuildDef[] Builds);

/// <summary>How a build that a person put together judges the cards: what was asked for, and the rest.</summary>
public sealed record CustomRules(float NewPower, float PowerUp, float Focus, float Improvement, float Other, int FocusMost, int SavedMost, int RoomWeapons, int RoomImprovements);

/// <summary>What a build took by itself, for the notice on the screen.</summary>
public readonly record struct AutoPick(Card Card, int Level, float At);

/// <summary>Builds put together by themselves (decision 146): levels, evolutions and what comes out of chests are taken in the same step, so that the run never stops for them.</summary>
public static class Builds
{
    /// <summary>Manual takes each card by hand. Custom goes by itself after what the person asked for.</summary>
    public const string Manual = "manual", Custom = "custom", Random = "random";

    public static BuildDef? Find(Content content, string id) => Array.Find(content.Builds.Builds, b => b.Id == id);

    /// <summary>The build meant by what was saved or sent: nothing is the one suggested for the character, and what is unknown is choosing by hand.</summary>
    public static string Resolve(Content content, string id, string monster) =>
        id == "" ? content.Builds.Suggested.GetValueOrDefault(monster, Manual) : id == Custom || Find(content, id) is not null ? id : Manual;

    /// <summary>What the player's cards are judged by, or null for who takes them by hand. A custom one with weapons alone judges the rest as the build suggested for the character.</summary>
    internal static BuildDef? For(Content content, Entrant e)
    {
        if (e.Build != Custom) return Find(content, e.Build);
        CustomRules rules = content.Builds.Custom;
        string[] focus = Focus(content, e.Focus), improvements = Improvements(content, e.Improvements);
        if (focus.Length + improvements.Length == 0 && Find(content, Resolve(content, "", e.Monster.Id)) is { } like) return like with { Id = Custom };
        var stats = new Dictionary<string, float> { ["difficulty"] = 0 };
        foreach (string id in improvements) stats[Array.Find(content.Protocols, d => d.Id == id)!.Stat] = rules.Improvement;
        foreach (string stat in focus) stats[stat] = rules.Focus;
        return new BuildDef(Custom, "", "", rules.NewPower, rules.PowerUp, rules.Other, stats);
    }

    /// <summary>Old ids of the two removed luck/difficulty tomes now point to the Tigrinho luck tome.</summary>
    public static string MigrateImprovements(string wanted) =>
        string.Join(',', wanted.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(id => id is "algorithm" or "malware" ? "tigrinho" : id).Distinct(StringComparer.Ordinal));

    /// <summary>The improvements asked for, as many as anybody may have.</summary>
    public static string[] Improvements(Content content, string wanted) =>
        [.. wanted.Split(',').Select(id => id is "algorithm" or "malware" ? "tigrinho" : id)
            .Where(id => Array.Exists(content.Protocols, d => d.Id == id)).Distinct().Take(Math.Max(content.Coop.SlotChoices.Max(), content.Builds.Custom.RoomImprovements))];

    /// <summary>The attributes to look for in everything, by their ids.</summary>
    public static string[] Focus(Content content, string wanted) =>
        [.. wanted.Split(',').Where(id => Array.Exists(content.Statues, u => u.Stat == id)).Distinct().Take(content.Builds.Custom.FocusMost)];

    /// <summary>The weapons somebody asked their build to look for, by their ids with commas between; whatever is not another weapon of the game is left out.</summary>
    public static string[] Weapons(Content content, string wanted, string monster)
    {
        string own = Array.Find(content.Monsters, m => m.Id == monster)?.Power ?? "";
        return [.. wanted.Split(',').Where(id => id != own && Array.Exists(content.Powers, p => p.Id == id)).Distinct().Take(MostWeapons(content))];
    }

    /// <summary>How many weapons can be asked for, more than the places there are with friends: the run takes those that come.</summary>
    public static int MostWeapons(Content content) => Math.Max(Math.Max(content.Balance.PowerSlots, content.Coop.SlotChoices.Max()) - 1, content.Builds.Custom.RoomWeapons);

    /// <summary>How many weapons and improvements a custom build must have in a room: what the rules say, or everything that is open when that is less.</summary>
    public static (int Weapons, int Improvements) Needed(Content content, Guest guest)
    {
        string own = Array.Find(content.Monsters, m => m.Id == guest.Monster)?.Power ?? "";
        bool Open(string id) => content.Coop.UnlockAll != 0 || !guest.Rules.LockedIds.Contains(id);
        return (Math.Min(content.Builds.Custom.RoomWeapons, content.Powers.Count(p => p.Id != own && Open(p.Id))),
            Math.Min(content.Builds.Custom.RoomImprovements, content.Protocols.Count(p => p.Stat != "random" && Open(p.Id))));
    }

    /// <summary>Whether the build of this person may start a run with friends: a custom one only with everything chosen (asked for by Igor).</summary>
    public static bool Complete(Content content, Guest guest)
    {
        if (guest.Build != Custom) return true;
        (int weapons, int improvements) = Needed(content, guest);
        return Weapons(content, guest.Weapons, guest.Monster).Length >= weapons && Improvements(content, guest.Improvements).Length >= improvements;
    }

    /// <summary>Whether a new weapon may be offered: a build that was asked for some brings those first and only then looks for others.</summary>
    internal static bool Allows(Simulation sim, PlayerState p, PowerDef def)
    {
        if (p.Build is null || p.Weapons.Length == 0) return true;
        bool missing = false;
        foreach (string id in p.Weapons)
        {
            if (id == def.Id) return true;
            missing |= !sim.Banned.Contains(id) && !p.Powers.Exists(s => s.Def.Id == id);
        }
        return !missing;
    }

    /// <summary>The same for a new improvement. One that does nothing for the character is not waited for.</summary>
    internal static bool Allows(Simulation sim, PlayerState p, ProtocolDef def)
    {
        if (p.Build is null || p.Improvements.Length == 0) return true;
        bool missing = false;
        foreach (string id in p.Improvements)
        {
            if (id == def.Id) return true;
            missing |= !sim.Banned.Contains(id) && !p.Protocols.Keys.Any(d => d.Id == id) && Offers.Fits(sim, Array.Find(sim.Content.Protocols, d => d.Id == id)!.Stat);
        }
        return !missing;
    }

    /// <summary>What a level, a chest or an evolution offers is taken at once. Towers, shops, people of the map and the portal still ask: the player walked up to them.</summary>
    public static void Run(Simulation sim)
    {
        foreach (PlayerState p in sim.Players)
        {
            if (p.Build is not { } build) continue;
            // Taking one may open another, as a box that holds a card; never without end.
            for (int i = 0; i < 8 && p.Decision is { Source: null, Group: false } decision; i++)
            {
                sim.Use(p.Index);
                int pick = Pick(sim, build, decision);
                sim.TakeAlone(p, decision, pick);
                if (pick < 0) continue;
                if (p.Picks.Count >= 8) p.Picks.RemoveAt(0);
                p.Picks.Add(new AutoPick(decision.Cards[pick], p.TotalLevel, sim.TotalTime));
            }
        }
        sim.Use(0);
    }

    /// <summary>The card worth most to the build among those the player can pay for; -1 when there is none.</summary>
    public static int Pick(Simulation sim, BuildDef build, Decision decision)
    {
        int[] can = [.. Enumerable.Range(0, decision.Cards.Length).Where(i => decision.Cards[i].Price <= sim.Player.Bits)];
        if (can.Length == 0) return -1;
        if (build.Id == Random) return can[sim.CardRng.Range(0, can.Length)];
        int best = can[0];
        float most = float.MinValue;
        foreach (int i in can)
            if (Worth(sim, build, decision.Cards[i]) is var worth && worth > most) (best, most) = (i, worth);
        return best;
    }

    private static float Worth(Simulation sim, BuildDef build, Card card)
    {
        float Of(string stat) => stat == "" ? 0 : build.Stats.GetValueOrDefault(stat, build.Other);
        float Gains() => card.Gains.Sum(g => Of(g.Stat));
        float worth = card.Kind switch
        {
            CardKind.NewPower => Array.IndexOf(sim.Player.Weapons, card.Id) is >= 0 and var place ? 1000 - place : build.NewPower, // asked for by name, the first ones first
            CardKind.PowerUp => build.PowerUp + Gains(),
            CardKind.Protocol when sim.Player.Improvements.Contains(card.Id) && !sim.Player.Protocols.Keys.Any(d => d.Id == card.Id) => 900 - Array.IndexOf(sim.Player.Improvements, card.Id),
            CardKind.Protocol => card.Gains.Length > 0 ? Gains() : Of(card.Id[(card.Id.IndexOf('|') + 1)..]),
            CardKind.Stat => Of(card.Id),
            CardKind.Module => Array.Find(sim.Content.Modules, m => m.Id == card.Id) is { } module ? Of(module.Stat) : 0,
            CardKind.Evolve => sim.Monster.Branches[int.Parse(card.Id, System.Globalization.CultureInfo.InvariantCulture)] is var branch ? Of(branch.Stat) + Of(branch.Stat2) : 0,
            _ => 0,
        };
        return worth * (1 + sim.Content.Builds.RarityBonus * Math.Max(0, card.Rarity));
    }
}
