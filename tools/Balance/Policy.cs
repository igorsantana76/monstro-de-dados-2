using Game.Core;

namespace BalanceTool;

/// <summary>Answers the decisions of a run with a fixed, repeatable policy: no human and no lucky choices.</summary>
public sealed class Policy
{
    private readonly Scenario _scenario;
    private readonly Dictionary<string, float> _statBase = [];
    private readonly Dictionary<string, float> _statWeight = new()
    {
        ["damage"] = 2f, ["attackSpeed"] = 2f, ["count"] = 2.5f, ["crit"] = 1.5f, ["area"] = 1f,
        ["moveSpeed"] = 1f, ["maxHp"] = 1.2f, ["armor"] = 1.2f, ["luck"] = 0.5f, ["pickup"] = 0.4f,
        ["regen"] = 1f, ["lifesteal"] = 1.5f, ["evasion"] = 1.2f, ["duration"] = 0.5f, ["projSpeed"] = 0.4f,
        ["knockback"] = 0.3f, ["thorns"] = 0.5f, ["xp"] = 0.7f, ["bits"] = 0.3f, ["chips"] = 0.3f,
        ["difficulty"] = 0.3f, ["shield"] = 1f, ["freeze"] = 0.8f, ["deathBlast"] = 0.7f, ["fatal"] = 1f,
        ["revive"] = 1.5f, ["shock"] = 1f, ["doubleAttack"] = 1.2f, ["eliteDamage"] = 0.8f,
        ["killCooldown"] = 0.6f, ["maxLevel"] = 1.5f, ["freeZip"] = 0.5f,
    };

    public Policy(Scenario scenario, Content content)
    {
        _scenario = scenario;
        foreach (StatueDef statue in content.Statues)
            if (statue.Value > 0) _statBase[statue.Stat] = statue.Value;
    }

    /// <summary>What a chosen card is called in the offer counts.</summary>
    public static string Key(Card card) => card.Kind switch
    {
        CardKind.NewPower or CardKind.PowerUp => $"{card.Kind}:{card.Id}",
        CardKind.Protocol => $"Protocol:{card.Id.Split('|')[0]}",
        CardKind.Stat => $"Stat:{card.Id}",
        CardKind.Module or CardKind.Buy => $"{card.Kind}:{card.Id}",
        CardKind.Npc => $"Npc:{card.Id}",
        CardKind.Deal => $"Deal:{card.Id}",
        _ => card.Kind.ToString(),
    };

    public int Choose(Simulation sim, Decision decision)
    {
        Card[] cards = decision.Cards;
        if (decision.Chest && !decision.PickOne) return 0;
        if (cards.Length <= 1) return 0;
        int First(CardKind kind) => Array.FindIndex(cards, c => c.Kind == kind);
        if (decision.Chest && decision.PickOne)
            return Best(sim, decision, card => card.Kind switch
            {
                CardKind.PowerUp or CardKind.NewPower or CardKind.Protocol => ScoreLevelCard(sim, card),
                CardKind.Stat => ScoreStat(card.Id, card.Value),
                CardKind.Module => ScoreModule(sim.Content, card.Id),
                _ => 0,
            });
        bool Affordable(int i) => cards[i].Price <= sim.Player.Bits;

        int evolve = First(CardKind.Evolve);
        if (evolve >= 0)
        {
            int stage = Math.Min(sim.Player.Stage, 1);
            int branch = _scenario.Branches.Length > stage ? _scenario.Branches[stage] : 0;
            string want = (stage * 2 + Math.Clamp(branch, 0, 1)).ToString();
            for (int i = 0; i < cards.Length; i++) if (cards[i].Id == want) return i;
            return evolve;
        }
        int leaveWin = First(CardKind.LeaveWin);
        if (leaveWin >= 0)
        {
            if (_scenario.PlayOn)
            {
                int stay = First(CardKind.Stay);
                if (stay >= 0) return stay;
            }
            return leaveWin;
        }
        int callBoss = First(CardKind.CallBoss);
        if (callBoss >= 0)
        {
            // Touching the portal by accident does not summon the boss before the autopilot intends to.
            int style = Math.Clamp(sim.Player.Autopilot.Style, 0, 2);
            bool timeToCall = (sim.Time - sim.WaitedForBoss) >= sim.RunLength * sim.Content.Autopilot.PortalTime[style];
            return timeToCall ? callBoss : LeaveIndex(cards);
        }
        int openZip = First(CardKind.OpenZip);
        if (openZip >= 0)
        {
            bool canPay = sim.Player.FreeZips > 0 || sim.Player.Bits >= Offers.ZipPrice(sim);
            return canPay ? openZip : LeaveIndex(cards);
        }
        if (First(CardKind.Curse) >= 0) return 0;
        if (cards.Any(c => c.Kind == CardKind.Stat)) return Best(sim, decision, c => ScoreStat(c.Id, c.Value));
        if (cards.Any(c => c.Kind == CardKind.Module)) return 0;
        if (cards.Any(c => c.Kind is CardKind.PowerUp or CardKind.NewPower or CardKind.Protocol))
            return Best(sim, decision, c => ScoreLevelCard(sim, c));
        if (cards.Any(c => c.Kind == CardKind.Buy))
            return Best(sim, decision, c => ScoreModule(sim.Content, c.Id), leaveWhenLow: true);
        if (cards.Any(c => c.Kind == CardKind.Npc))
            return Best(sim, decision, c => c.Gains.Sum(g => ScoreStat(g.Stat, g.Value)), leaveWhenLow: true);
        if (cards.Any(c => c.Kind == CardKind.Mine))
        {
            bool healthy = sim.Player.Hp > sim.MaxHp * 0.8f;
            return healthy ? First(CardKind.Mine) : LeaveIndex(cards);
        }
        if (cards.Any(c => c.Kind is CardKind.Pirate or CardKind.Quarantine or CardKind.Copy or CardKind.Deal or CardKind.Buy))
            return LeaveIndex(cards);
        // Anything else: the first card that can be paid, or the last one (usually Leave).
        for (int i = 0; i < cards.Length; i++) if (Affordable(i) && cards[i].Kind != CardKind.Leave) return i;
        return cards.Length - 1;
    }

    private int Best(Simulation sim, Decision decision, Func<Card, float> score, bool leaveWhenLow = false)
    {
        Card[] cards = decision.Cards;
        int best = -1;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < cards.Length; i++)
        {
            Card card = cards[i];
            if (card.Kind is CardKind.Leave or CardKind.Stay) continue;
            if (card.Price > sim.Player.Bits) continue;
            float value = score(card);
            if (value > bestScore) { best = i; bestScore = value; }
        }
        if (best >= 0 && (!leaveWhenLow || bestScore > 0)) return best;
        return LeaveIndex(cards);
    }

    private static int LeaveIndex(Card[] cards)
    {
        int leave = Array.FindIndex(cards, c => c.Kind is CardKind.Leave or CardKind.Stay);
        return leave >= 0 ? leave : cards.Length - 1;
    }

    private float ScoreStat(string stat, float value)
    {
        float weight = _statWeight.GetValueOrDefault(stat, 0.5f);
        float baseValue = _statBase.GetValueOrDefault(stat, 0.08f);
        return value / baseValue * weight;
    }

    private float ScoreModule(Content content, string id)
    {
        ModuleDef? module = content.Modules.FirstOrDefault(m => m.Id == id);
        if (module is null) return 0;
        float score = ScoreStat(module.Stat, module.Value);
        if (module.Stat2 is { } second) score += ScoreStat(second, module.Value2);
        return score;
    }

    private float ScoreLevelCard(Simulation sim, Card card)
    {
        if (card.Price > sim.Player.Bits) return float.NegativeInfinity;
        PlayerState p = sim.Player;
        float score;
        float rarity = Math.Max(0, card.Rarity);
        switch (card.Kind)
        {
            case CardKind.NewPower:
            {
                int index = Array.IndexOf(_scenario.Powers, card.Id);
                score = index >= 0 ? 9000 - index * 10 : _scenario.Powers.Length == 0 ? 7000 : 1500;
                break;
            }
            case CardKind.PowerUp:
            {
                int level = p.Powers.FirstOrDefault(s => s.Def.Id == card.Id)?.Level ?? 1;
                bool wanted = _scenario.Powers.Length == 0 || _scenario.Powers.Contains(card.Id);
                int index = Array.IndexOf(_scenario.Powers, card.Id);
                score = (wanted ? 5000 : 2500) - level * 40 + rarity * 30 - Math.Max(0, index);
                break;
            }
            case CardKind.Protocol:
            {
                string baseId = card.Id.Split('|')[0];
                bool owned = p.Protocols.Keys.Any(k => k.Id == baseId);
                int level = p.Protocols.Where(kv => kv.Key.Id == baseId).Select(kv => kv.Value).FirstOrDefault();
                bool wanted = _scenario.Protocols.Length == 0 || _scenario.Protocols.Contains(baseId);
                int index = Array.IndexOf(_scenario.Protocols, baseId);
                score = (wanted ? 4600 : 2200) + (owned ? -level * 40 : 300) + rarity * 30 - Math.Max(0, index);
                break;
            }
            case CardKind.Heal:
                score = p.Hp < sim.MaxHp * 0.45f ? 1200 : 100;
                break;
            case CardKind.Bits:
                score = 150;
                break;
            default:
                score = 100;
                break;
        }
        return score;
    }
}
