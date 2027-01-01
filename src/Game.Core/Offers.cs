using System.Globalization;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>Builds the decision cards and applies the chosen one. A card never offers something unusable.</summary>
public static class Offers
{
    /// <summary>Interpolates the Luck table (Luck is a fraction; the table stores percentages).</summary>
    private static int LuckTier(Simulation sim)
    {
        float luck = MathF.Max(0f, sim.Stats["luck"]) * 100f;
        LuckChance[] table = sim.CardRules.LuckTable;
        LuckChance a = table[0], b = table[^1];
        if (luck >= b.Luck) a = b;
        else if (luck > a.Luck)
            for (int i = 1; i < table.Length; i++)
                if (luck <= table[i].Luck)
                {
                    b = table[i];
                    float t = (luck - a.Luck) / (b.Luck - a.Luck);
                    a = new LuckChance(luck, a.Common + (b.Common - a.Common) * t, a.Rare + (b.Rare - a.Rare) * t,
                        a.Epic + (b.Epic - a.Epic) * t, a.Legendary + (b.Legendary - a.Legendary) * t);
                    b = a;
                    break;
                }
                else a = table[i];
        float roll = sim.CardRng.NextFloat();
        if (roll < a.Common) return 0;
        if (roll < a.Common + a.Rare) return 1;
        if (roll < a.Common + a.Rare + a.Epic) return 2;
        return 3;
    }

    /// <summary>Rolls one of our five card rarities from Luck: Common, Semi-rare, Rare, Epic, Legendary.</summary>
    private static int RollRarity(Simulation sim)
    {
        int tier = LuckTier(sim);
        return tier switch { 0 => 0, 1 => sim.CardRng.NextFloat() < 2f / 3f ? 1 : 2, 2 => 3, _ => 4 };
    }

    private static int ModuleRarity(Simulation sim) => LuckTier(sim);

    private static void Shuffle<T>(Simulation sim, List<T> list, int take)
    {
        for (int i = 0; i < Math.Min(take, list.Count); i++)
        {
            int j = sim.CardRng.Range(i, list.Count);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void Deal(Simulation sim, List<Card> pool, int take) => Shuffle(sim, pool, take);

    /// <summary>Every power or improvement that can still be taken: owned below their ceiling, or new while a slot is free.</summary>
    private static List<Card> UpgradePool(Simulation sim)
    {
        Content c = sim.Content;
        PlayerState p = sim.Player;
        var pool = new List<Card>();
        foreach (PowerSlot slot in p.Powers)
            if (slot.Level < MaxPowerLevel(sim) && !sim.Banned.Contains(slot.Def.Id))
                pool.Add(new Card(CardKind.PowerUp, slot.Def.Name, slot.Def.Text, 0, slot.Def.Id));
        if (p.Powers.Count < sim.PowerSlots)
            foreach (PowerDef def in c.Powers)
                if (p.Powers.All(s => s.Def != def) && !sim.Banned.Contains(def.Id) && Builds.Allows(sim, p, def))
                    pool.Add(new Card(CardKind.NewPower, def.Name, def.Text, -1, def.Id));
        foreach (ProtocolDef def in c.Protocols)
        {
            bool owned = p.Protocols.TryGetValue(def, out int level);
            if (!sim.Banned.Contains(def.Id) && Fits(sim, def.Stat) &&
                (owned ? level < sim.Balance.MaxProtocolLevel : p.Protocols.Count < sim.ProtocolSlots && Builds.Allows(sim, p, def)))
                pool.Add(new Card(CardKind.Protocol, def.Name, def.Text, 0, def.Id));
        }
        return pool;
    }

    /// <summary>Rolls a rarity for each power or improvement card and fills what it gives and its words.</summary>
    private static void RateCards(Simulation sim, List<Card> cards)
    {
        Content c = sim.Content;
        PlayerState p = sim.Player;
        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            if (card.Kind is not (CardKind.PowerUp or CardKind.Protocol)) continue;
            int rarity = RollRarity(sim);
            if (card.Kind == CardKind.PowerUp)
            {
                PowerSlot slot = p.Powers.First(s => s.Def.Id == card.Id);
                var (gains, actual) = Improve(sim, slot, rarity);
                cards[i] = card with { Rarity = actual, Gains = gains, Text = string.Join('\n', gains.Select(g => Told(c, slot, g.Stat, g.Value))) };
            }
            else
            {
                ProtocolDef def = c.Protocols.First(d => d.Id == card.Id);
                if (def.Stat == "random")
                {
                    StatueDef[] pool_ = [.. c.Statues.Where(u => Fits(sim, u.Stat))];
                    string stat = pool_[sim.CardRng.Range(0, pool_.Length)].Stat;
                    StatueDef picked = pool_.First(u => u.Stat == stat);
                    float amount = Amount(sim, stat, picked.Value * (def.Value / 0.1f) * sim.CardRules.RarityScale[rarity]);
                    cards[i] = card with { Rarity = rarity, Value = amount, Id = def.Id + "|" + stat,
                        Text = c.Text("st_" + stat, Format(stat, amount)) };
                    continue;
                }
                float value = def.Value * sim.CardRules.RarityScale[rarity];
                value = Amount(sim, def.Stat, value);
                (string Stat, float Value)[] gains = [(def.Stat, value)];
                cards[i] = card with { Rarity = rarity, Gains = gains, Text = string.Join('\n', gains.Select(g => Told(sim, g.Stat, g.Value))) };
            }
        }
    }

    public static Decision LevelUp(Simulation sim)
    {
        Content c = sim.Content;
        PlayerState p = sim.Player;
        var pool = UpgradePool(sim);
        // The loaded die shows one more.
        int show = 3 + (Deals.Of(sim, "loadedDie") is { } die ? Math.Clamp((int)die.Value, 0, 1) : 0);
        Deal(sim, pool, show);
        var cards = pool.Take(show).ToList();
        RateCards(sim, cards);
        // At the weapon/improvement cap: items and attributes fill the offer instead of empty or only two cards.
        if (cards.Count < 3)
        {
            var items = new List<int>();
            var taken = new HashSet<string>();
            while (cards.Count < 3)
            {
                Card? extra = null;
                if (cards.Count % 2 == 0)
                {
                    Card item = ModuleCard(sim, items, avoid: taken);
                    if (item.Kind == CardKind.Module) { extra = item; taken.Add(c.Modules.First(m => m.Id == item.Id).Stat); }
                }
                extra ??= StatCard(sim, taken);
                if (extra is null) break;
                cards.Add(extra);
            }
        }
        if (cards.Count < 3) cards.Add(new Card(CardKind.Heal, c.Text("heal"), c.Text("healText")));
        if (cards.Count < 3) cards.Add(new Card(CardKind.Bits, c.Text("bitsCard"), c.Text("bitsText")));
        return new Decision(c.Text("levelUp", p.TotalLevel), [.. cards], LevelUp: true);
    }

    // ---- Weapon cards: Common rolls 1-2 attribute lines; Uncommon and above always roll 2; rarity multiplies the gain. ----

    private static ((string Stat, float Value)[] Gains, int Rarity) Improve(Simulation sim, PowerSlot slot, int rarity)
    {
        Cards rules = sim.CardRules;
        string rank1 = slot.Def.UpgradeRank[0], rank2 = slot.Def.UpgradeRank[1];
        bool Can(string stat) => stat != "count" || rules.UpgradeQuantityMax - slot.More >= 1;
        var available = new List<string>();
        foreach (string stat in (string[])["damage", "attackSpeed", rank1, rank2])
            if (Can(stat) && !available.Contains(stat)) available.Add(stat);
        int lines = Math.Min(rarity == 0 ? (sim.CardRng.NextFloat() < 0.5f ? 1 : 2) : 2, available.Count);
        var picks = new List<string>();
        for (int i = 0; i < lines; i++)
        {
            int at = sim.CardRng.Range(0, available.Count);
            picks.Add(available[at]);
            available.RemoveAt(at);
        }
        string[] order = ["damage", "attackSpeed", rank1, rank2];
        float scale = rules.RarityScale[rarity];
        var gains = picks
            .OrderBy(p => Array.IndexOf(order, p))
            .Select(stat => (Stat: stat, Value: stat == "count" ? Math.Min(1, rules.UpgradeQuantityMax - slot.More) : rules.UpgradeMin * scale * (stat == "range" ? rules.RangeUpgradeScale : 1)))
            .Where(g => g.Value > 0)
            .ToArray();
        return (gains, rarity);
    }

    /// <summary>One line of the card of a weapon: from how much, to how much, and the difference.</summary>
    public static string Told(Content c, PowerSlot slot, string stat, float value)
    {
        PowerDef def = slot.Def;
        string name = def.Upgrades.GetValueOrDefault(stat) ?? c.Text("up_" + stat);
        if (stat == "count") return $"{name} {def.Count + slot.More} > {def.Count + slot.More + (int)value}";
        string more = $"+{DetMath.Round(value * 100)}%";
        float now = slot.Of(stat);
        string? change = stat switch
        {
            "damage" => Change(def.Damage * now, def.Damage * (now + value)),
            "range" => Change(def.Range * c.Combat.RangeScale * now, def.Range * c.Combat.RangeScale * (now + value)),
            "seconds" => Change(def.Seconds * now, def.Seconds * (now + value)) + " s",
            _ => null,
        };
        return change is null ? $"{name} {more}" : $"{name} {change} ({more})";
    }

    /// <summary>One line of the card of a tome: what comes and, when it is a share, from how much to how much.</summary>
    private static string Told(Simulation sim, string stat, float value)
    {
        return Line(sim, stat, Named(sim.Content, stat), value);
    }

    private static string Line(Simulation sim, string stat, string name, float value)
    {
        string text = name.Replace("{0}", Format(stat, value));
        float now = stat == "maxHp" ? sim.MaxHp : sim.Stats[stat];
        return $"{text} ({Format(stat, now)} > {Format(stat, now + value)}{(Plain(stat) ? "" : "%")})";
    }

    /// <summary>An attribute in words, with {0} for how much.</summary>
    private static string Named(Content c, string stat) => c.Protocols.FirstOrDefault(p => p.Stat == stat)?.Text ?? c.Text("st_" + stat);

    private static string Change(float from, float to)
    {
        // Small values need the decimal to show that they changed.
        string format = to < 20 ? "0.#" : "0";
        return $"{from.ToString(format, CultureInfo.InvariantCulture)} > {to.ToString(format, CultureInfo.InvariantCulture)}".Replace('.', ',');
    }

    /// <summary>Quantity is stored as a fraction in bonuses and rounded into Player.Quantity; nothing offers it past its ceiling.</summary>
    private static float Amount(Simulation sim, string stat, float value) =>
        stat == "count" ? Math.Max(0, value) : value;

    internal static bool Fits(Simulation sim, string stat) => stat != "count" || sim.QuantityRoom > 0;

    /// <summary>A plain attribute, which takes no slot and has no level.</summary>
    private static void Gain(Simulation sim, string stat, float value)
    {
        sim.Bonus.Add(stat, value);
        sim.Player.Gained.Add(stat, value);
    }

    public static string Format(string stat, float value) =>
        stat == "regen" ? (value * 60f).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') : ((int)DetMath.Round(Plain(stat) ? value : value * 100)).ToString();

    /// <summary>Attributes counted in points, not in shares.</summary>
    private static bool Plain(string stat) => stat is "maxHp" or "shield" or "thorns" or "count" or "regen" or "ultCooldown";

    /// <summary>Branches 0 and 1 are offered at level 10, branches 2 and 3 at level 20.</summary>
    public static Decision Evolution(Simulation sim)
    {
        int first = sim.Player.Stage * 2;
        Card[] cards = [.. new[] { first, first + 1 }.Select(index =>
            new Card(CardKind.Evolve, sim.Monster.Branches[index].Name, sim.Monster.Branches[index].Text, -1, index.ToString()))];
        return new Decision(sim.Content.Text("evolve"), cards);
    }

    public static Decision Statue(Simulation sim, Structure source)
    {
        StatueDef[] uploads = [.. sim.Content.Statues.Where(u => Fits(sim, u.Stat))];
        var picks = Enumerable.Range(0, uploads.Length).ToList();
        Shuffle(sim, picks, 3);
        Card[] cards = picks.Take(3).Select(i =>
        {
            int rarity = RollRarity(sim);
            float value = Amount(sim, uploads[i].Stat, uploads[i].Value * sim.CardRules.RarityScale[rarity]);
            return new Card(CardKind.Stat, sim.Content.Text("r" + rarity), sim.Content.Text("st_" + uploads[i].Stat, Format(uploads[i].Stat, value)),
                rarity, uploads[i].Stat, value);
        }).ToArray();
        return new Decision(sim.Content.Text("statue"), cards, source);
    }

    /// <summary>Modules have four rarities and cards five: modules have no Semi-raro.</summary>
    public static int RarityOf(ModuleDef module) => module.Rarity == 0 ? 0 : module.Rarity + 1;

    private static Card ModuleCard(Simulation sim, List<int> taken, int? forced = null, HashSet<string>? avoid = null)
    {
        int rarity = forced is { } f ? Math.Clamp(f, 0, 3) : ModuleRarity(sim);
        var pool = new List<int>();
        ModuleDef[] modules = sim.Content.Modules;
        bool Open(int i) => !taken.Contains(i) && !sim.Banned.Contains(modules[i].Id) && (modules[i].Stat != "revive" || sim.Stats["revive"] == 0) && Fits(sim, modules[i].Stat)
            && (avoid is null || !avoid.Contains(modules[i].Stat));
        for (int i = 0; i < modules.Length; i++)
            if (modules[i].Rarity == rarity && Open(i)) pool.Add(i);
        if (pool.Count == 0)
            for (int i = 0; i < modules.Length; i++)
                if (Open(i) && !taken.Contains(i)) pool.Add(i);
        if (pool.Count == 0)
            return new Card(CardKind.Bits, sim.Content.Text("chestBits"), sim.Content.Text("chestBitsText", sim.CardRules.BitsCardValue), -1, "", sim.CardRules.BitsCardValue);
        int pick = pool[sim.CardRng.Range(0, pool.Count)];
        taken.Add(pick);
        return new Card(CardKind.Module, modules[pick].Name, modules[pick].Text, RarityOf(modules[pick]), modules[pick].Id);
    }

    /// <summary>What a module of the download tower costs: more than a Zip, because it lets one choose.</summary>
    public static int DownloadPrice(Simulation sim, int rarity) =>
        (int)DetMath.Round(ZipPrice(sim) * sim.World_.DownloadPrice * (1 + sim.World_.DownloadRarityPrice * rarity) * (1 + sim.World_.SectorPrice * sim.MapIndex));

    public static Decision Download(Simulation sim, Structure source)
    {
        var taken = new List<int>();
        var used = new HashSet<string>();
        var cards = new List<Card>();
        for (int i = 0; i < 3; i++)
        {
            Card module = ModuleCard(sim, taken, avoid: used);
            if (module.Kind == CardKind.Bits) break; // every item already at its copy cap
            used.Add(sim.Content.Modules[taken[^1]].Stat);
            cards.Add(module with { Kind = CardKind.Buy, Price = DownloadPrice(sim, sim.Content.Modules[taken[^1]].Rarity) });
        }
        cards.Add(Leave(sim));
        return new Decision(sim.Content.Text("download"), [.. cards], source);
    }

    /// <summary>
    /// Opens a chest with a choice of options: 0 regular/band (items and attributes), 1 boss and 2 alone miniboss (powers
    /// and improvements). The Fichas of the chest come at once.
    /// </summary>
    public static void OpenChest(Simulation sim, int kind)
    {
        if (sim.Player.Downed || sim.Decision is not null) return;
        Drops drops = sim.Drops;
        PlayerState p = sim.Player;
        bool boss = kind == 1;
        int bits = boss ? drops.BossChestBits : drops.ChestBits;
        if (bits > 0) p.Bits += bits;
        var cards = new List<Card>();
        if (kind == 0)
        {
            var taken = new List<int>();
            var stats = new HashSet<string>();
            while (cards.Count < drops.ChestOptions)
            {
                bool wantItem = cards.Count % 2 == 0;
                Card? added = null;
                if (wantItem)
                {
                    Card module = ModuleCard(sim, taken, avoid: stats);
                    if (module.Kind == CardKind.Module) { added = module; stats.Add(sim.Content.Modules.First(m => m.Id == module.Id).Stat); }
                }
                added ??= StatCard(sim, stats);
                if (added is null && !wantItem)
                {
                    Card module = ModuleCard(sim, taken, avoid: stats);
                    if (module.Kind == CardKind.Module) { added = module; stats.Add(sim.Content.Modules.First(m => m.Id == module.Id).Stat); }
                }
                if (added is null) break;
                cards.Add(added);
            }
        }
        else
        {
            var pool = UpgradePool(sim);
            Deal(sim, pool, Math.Min(drops.ChestOptions, pool.Count));
            var chosen = pool.Take(Math.Min(drops.ChestOptions, pool.Count)).ToList();
            if (chosen.Count > 0) RateCards(sim, chosen);
            cards.AddRange(chosen);
            var stats = new HashSet<string>();
            while (cards.Count < drops.ChestOptions)
            {
                Card? stat = StatCard(sim, stats);
                if (stat is null) break;
                cards.Add(stat);
            }
        }
        if (cards.Count == 0) cards.Add(new Card(CardKind.Heal, sim.Content.Text("heal"), sim.Content.Text("healText")));
        sim.Decision = new Decision(sim.Content.Text(boss ? "bossChest" : "chest"), [.. cards], Chest: true, PickOne: true);
    }

    private static Card? StatCard(Simulation sim, HashSet<string> taken)
    {
        StatueDef[] all = [.. sim.Content.Statues.Where(u => Fits(sim, u.Stat) && !taken.Contains(u.Stat))];
        if (all.Length == 0) return null;
        StatueDef picked = all[sim.CardRng.Range(0, all.Length)];
        taken.Add(picked.Stat);
        int rarity = RollRarity(sim);
        float value = Amount(sim, picked.Stat, picked.Value * sim.CardRules.RarityScale[rarity]);
        return new Card(CardKind.Stat, sim.Content.Text("r" + rarity), sim.Content.Text("st_" + picked.Stat, Format(picked.Stat, value)), rarity, picked.Stat, value);
    }

    /// <summary>A module for free, for example from an arena.</summary>
    public static void FreeModule(Simulation sim)
    {
        if (!sim.Player.Downed && sim.Decision is null) sim.Decision = new Decision(sim.Content.Text("zipGot"), [ModuleCard(sim, [])]);
    }

    private static int MiningBits(Simulation sim) => sim.World_.MiningBaseBits + (int)(ZipPrice(sim) * sim.World_.MiningZipFraction);

    public static int ZipPrice(Simulation sim) =>
        sim.Balance.ZipPrices[Math.Min(sim.Player.ZipsOpened, sim.Balance.ZipPrices.Length - 1)];

    /// <summary>Fichas and an attribute drawn by chance, for a harder run. The card says all three.</summary>
    public static Decision Mining(Simulation sim, Structure source)
    {
        Content c = sim.Content;
        StatueDef[] all = [.. c.Statues.Where(u => u.Stat != "count")];
        StatueDef gift = all[sim.CardRng.Range(0, all.Length)];
        float value = gift.Value * sim.CardRules.RarityScale[RollRarity(sim)];
        return new(c.Text("mining"),
        [
            new Card(CardKind.Mine, c.Text("mine"), $"{c.Text("mineText", MiningBits(sim))}\n{c.Text("st_" + gift.Stat, Format(gift.Stat, value))}")
                { Gains = [(gift.Stat, value)], Cost = c.Text("mineCost", Format("difficulty", sim.World_.MiningDifficulty)) },
            Leave(sim),
        ], source);
    }

    public static Decision? Zip(Simulation sim, Structure source)
    {
        bool free = sim.Player.FreeZips > 0;
        int price = ZipPrice(sim);
        if (!free && sim.Player.Bits < price)
        {
            source.Decline(sim.Player);
            sim.Effect(EffectKind.Number, source.Position, source.Position, 0, 1f, price);
            return null;
        }
        Card open = new(CardKind.OpenZip, sim.Content.Text("open", free ? sim.Content.Text("freeZip") : $"¢{price}"), sim.Content.Text("openText"));
        return new Decision(sim.Content.Text("zip"), [open, Leave(sim)], source);
    }

    public static Decision Portal(Simulation sim, Structure source) => new(sim.Content.Text("portal"),
    [
        new Card(CardKind.CallBoss, sim.Content.Text("call"), sim.Content.Text("callText")),
        new Card(CardKind.Leave, sim.Content.Text("leave"), ""),
    ], source, Group: true);

    public static void Apply(Simulation sim, Decision decision, Card card)
    {
        PlayerState p = sim.Player;
        Content c = sim.Content;
        Structure? source = decision.Source;
        p.Bits -= card.Price;
        if (source is not null)
        {
            if (card.Kind == CardKind.Leave) source.Decline(sim.Player);
            else if (card.Kind == CardKind.Stay) foreach (PlayerState each in sim.Players) source.Decline(each);
            else if (card.Kind == CardKind.Copy) source.Used = ++source.Uses >= sim.World_.CopierUses;
            else source.Used = true;
            if (card.Kind == CardKind.Copy) source.Decline(sim.Player);
        }
        switch (card.Kind)
        {
            case CardKind.NewPower: p.Powers.Add(new PowerSlot { Def = c.Powers.First(d => d.Id == card.Id) }); break;
            case CardKind.PowerUp:
                PowerSlot slot = p.Powers.First(s => s.Def.Id == card.Id);
                slot.Level++;
                foreach ((string stat, float value) in card.Gains) slot.Gain(stat, value);
                break;
            case CardKind.Protocol:
                string[] parts = card.Id.Split('|');
                ProtocolDef protocol = c.Protocols.First(d => d.Id == parts[0]);
                p.Protocols.TryGetValue(protocol, out int level);
                // What this level gives past the plain one goes through the bonus list.
                p.Protocols[protocol] = level + 1;
                if (protocol.Stat == "random") sim.Bonus.Add(parts[1], card.Value);
                else
                {
                    foreach ((string stat, float value) in card.Gains) sim.Bonus.Add(stat, value);
                    sim.Bonus.Add(protocol.Stat, -protocol.Value);
                }
                break;
            case CardKind.Heal: p.Hp = MathF.Min(sim.MaxHp, p.Hp + sim.CardRules.HealCardValue); break;
            case CardKind.Bits: p.Bits += card.Value > 0 ? (int)card.Value : sim.CardRules.BitsCardValue; break;
            case CardKind.Evolve:
                if (p.Stage == 0) p.First = int.Parse(card.Id);
                else p.Second = int.Parse(card.Id);
                p.Stage++;
                p.Invulnerable = 2;
                break;
            case CardKind.Stat: Gain(sim, card.Id, card.Value); break;
            case CardKind.Module: p.Modules.Add(c.Modules.First(m => m.Id == card.Id)); break;
            case CardKind.Mine:
                p.Bits += MiningBits(sim);
                Gain(sim, "difficulty", sim.World_.MiningDifficulty);
                foreach ((string stat, float value) in card.Gains) Gain(sim, stat, value);
                break;
            case CardKind.OpenZip:
                // One from the master key costs nothing, and does not make the next ones dearer.
                if (p.FreeZips > 0) p.FreeZips--;
                else
                {
                    p.Bits -= ZipPrice(sim);
                    p.ZipsOpened++;
                }
                sim.Decision = new Decision(c.Text("zipGot"), [ModuleCard(sim, [])]);
                break;
            case CardKind.CallBoss: SpawnSystem.CallBoss(sim, source!.Position); break;
            case CardKind.LeaveWin: sim.Outcome = Outcome.Won; break;
            case CardKind.Pirate:
                sim.Pirated++;
                SpawnSystem.SpawnNear(sim, c.EnemyIndex(sim.Area.Miniboss), miniboss: true);
                sim.Messages.Add("challenge");
                break;
            case CardKind.Quarantine: StartArena(sim, source!.Position); break;
            case CardKind.Copy:
                (string copy, string lost) = (card.Id.Split('|')[0], card.Id.Split('|')[1]);
                p.Modules.Remove(p.Modules.First(m => m.Id == lost));
                p.Modules.Add(c.Modules.First(m => m.Id == copy));
                p.Copied.Add(copy);
                break;
            case CardKind.Npc:
                sim.Dealt.Add(card.Id);
                foreach ((string stat, float value) in card.Gains) Gain(sim, stat, value);
                break;
            case CardKind.Curse:
                foreach ((string stat, float value) in card.Gains) Gain(sim, stat, value);
                break;
            case CardKind.Buy: p.Modules.Add(c.Modules.First(m => m.Id == card.Id)); break;
            case CardKind.Deal: Deals.Buy(sim, card.Id); break;
        }
        sim.RecomputeStats();
    }

    public static int MaxPowerLevel(Simulation sim) => sim.Balance.MaxPowerLevel;

    private static Card Leave(Simulation sim) => new(CardKind.Leave, sim.Content.Text("leave"), "");

    /// <summary>The portal during survival: win and end the run, or go on.</summary>
    public static Decision WayOut(Simulation sim, Structure source)
    {
        Content c = sim.Content;
        return new Decision(c.Text("portal"), [new Card(CardKind.LeaveWin, c.Text("leaveWin"), c.Text("leaveWinText")), new Card(CardKind.Stay, c.Text("stay"), c.Text("stayText"))], source, Group: true);
    }

    public static Decision Pirate(Simulation sim, Structure source) => new(sim.Content.Text("pirate"),
        [new Card(CardKind.Pirate, sim.Content.Text("pirateDo"), sim.Content.Text("pirateText")), Leave(sim)], source);

    public static Decision Quarantine(Simulation sim, Structure source) => new(sim.Content.Text("quarantine"),
        [
            new Card(CardKind.Quarantine, sim.Content.Text("quarantineDo"), sim.Content.Text("quarantineText"))
                { Cost = sim.Content.Text("quarantineCost", Format("", sim.World_.QuarantineMinibosses)) },
            Leave(sim),
        ], source);

    private static void StartArena(Simulation sim, System.Numerics.Vector2 center)
    {
        int count = sim.World_.QuarantineEnemies;
        sim.ArenaCenter = center;
        sim.ArenaLeft = count;
        foreach (PlayerState p in sim.Players)
            p.Trapped = !p.Downed && DetMath.Distance(p.Position, center) <= sim.World_.ArenaRadius;
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count;
            Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex("chaser"));
            e.Hp = e.MaxHp = e.MaxHp * sim.World_.QuarantineHp;
            e.Arena = true;
            Spawning.At(sim, center + new System.Numerics.Vector2(DetMath.Cos(a), DetMath.Sin(a)) * (sim.World_.ArenaRadius - 12), e);
        }
        sim.Commands.Playback(sim.World);
    }

    /// <summary>
    /// Duplicates one module and gives up another of the same rarity, for the price of a Zip. Neither what is copied nor what a copier made
    /// more of before can be given up.
    /// </summary>
    public static Decision? Copier(Simulation sim, Structure source)
    {
        PlayerState p = sim.Player;
        var cards = new List<Card>();
        foreach (var rarity in p.Modules.GroupBy(m => m.Rarity))
        {
            List<ModuleDef> can = [.. rarity.Where(m => m.Stat != "revive" && Fits(sim, m.Stat)).Distinct()];
            List<ModuleDef> spare = [.. rarity.Where(m => m.Stat != "revive" && !p.Copied.Contains(m.Id)).Distinct()];
            Shuffle(sim, can, can.Count);
            foreach (ModuleDef copy in can)
            {
                ModuleDef[] lose = [.. spare.Where(m => m != copy)];
                if (lose.Length == 0 || cards.Count >= 2) continue;
                ModuleDef lost = lose[sim.CardRng.Range(0, lose.Length)];
                cards.Add(new Card(CardKind.Copy, copy.Name, copy.Text, RarityOf(copy), copy.Id + "|" + lost.Id) { Cost = lost.Name, Price = ZipPrice(sim) });
                break;
            }
        }
        if (cards.Count == 0) { source.Decline(p); return null; }
        cards.Add(Leave(sim));
        return new Decision(sim.Content.Text("copier"), [.. cards], source);
    }

    /// <summary>What someone living on the map offers: one attribute up, another down, and no money.</summary>
    public static Decision? Npc(Simulation sim, Structure source)
    {
        NpcDef[] here = sim.Residents;
        if (source.Variant >= here.Length) { source.Used = true; return null; }
        NpcDef npc = here[source.Variant];
        // The maximum health counts in points: a share of what there is now.
        float Worth(string stat, float share) => stat == "maxHp" ? DetMath.Round(sim.MaxHp * share) : share;
        string Told(string stat, float share, char sign) => sign + Named(sim.Content, stat).TrimStart('+').Replace("{0}%", "{0}").Replace("{0}", $"{DetMath.Round(share * 100)}%");
        return new Decision(npc.Name,
        [
            .. npc.Offers.Select((o, i) => new Card(CardKind.Npc, o.Title, Told(o.Gives, o.Value, '+'), -1, npc.Id, i)
                { Cost = Told(o.Takes, o.Cost, '-'), Gains = [(o.Gives, Worth(o.Gives, o.Value)), (o.Takes, -Worth(o.Takes, o.Cost))] }),
            Leave(sim),
        ], source);
    }

    /// <summary>The shady seller shows some of what he has, and sells one. Whoever has no money still sees the prices.</summary>
    public static Decision? Seller(Simulation sim, Structure source)
    {
        List<DealDef> goods = [.. sim.Content.Deals.Where(d => !sim.Player.Deals.Contains(d.Id))];
        if (goods.Count == 0) { source.Decline(sim.Player); return null; }
        Shuffle(sim, goods, sim.World_.SellerGoods);
        return new Decision(sim.Content.Text("seller"),
        [
            .. goods.Take(sim.World_.SellerGoods).Select(d => new Card(CardKind.Deal, d.Name, d.Text, -1, d.Id)
                { Price = (int)DetMath.Round(ZipPrice(sim) * d.Price * (1 + sim.World_.SectorPrice * sim.MapIndex)) }),
            Leave(sim),
        ], source);
    }

    /// <summary>The good side of the closed box.</summary>
    public static Decision LegendaryBox(Simulation sim) => new(sim.Content.Text("zipGot"), [ModuleCard(sim, [], 3)]);

    /// <summary>The bad side of the closed box: part of an attribute drawn by chance is gone.</summary>
    public static Decision Curse(Simulation sim, float share)
    {
        StatueDef[] all = [.. sim.Content.Statues.Where(u => u.Stat != "count")];
        string stat = all[sim.CardRng.Range(0, all.Length)].Stat;
        float loss = stat == "maxHp" ? DetMath.Round(sim.MaxHp * share) : share;
        return new Decision(sim.Content.Text("curse"), [new Card(CardKind.Curse, sim.Content.Text("curseTake"), "")
            { Cost = "-" + sim.Content.Text("st_" + stat, Format(stat, loss)).TrimStart('+'), Gains = [(stat, -loss)] }]);
    }
}
