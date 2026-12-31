using System.Globalization;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>Builds the decision cards and applies the chosen one. A card never offers something unusable.</summary>
public static class Offers
{
    /// <summary>Highest step whose chance, counted from the rarest down, covers the roll.</summary>
    private static int Roll(Simulation sim, float[] chances)
    {
        float roll = sim.CardRng.NextFloat() / (1 + sim.Stats["luck"]);
        float covered = 0;
        for (int rarity = chances.Length; rarity >= 1; rarity--)
            if (roll < (covered += chances[rarity - 1])) return rarity;
        return 0;
    }

    private static int Rarity(Simulation sim) => Roll(sim, sim.CardRules.RarityChances);

    // ---- Luck that piles up (asked for by Igor): the longer something good stays away, the surer it comes. ----

    private const int Epic = 3, Legendary = 4;

    /// <summary>The rarities of the cards of a level, helped along when the good ones have stayed away.</summary>
    private static int[] Rarities(Simulation sim, List<Card> cards)
    {
        Cards rules = sim.CardRules;
        PlayerState p = sim.Player;
        float[] chances = rules.RarityChances;
        if (rules.PityRareAfter > 0 && p.DryRare >= rules.PityRareAfter)
        {
            float more = 1 + rules.PityRareStep * (p.DryRare - rules.PityRareAfter + 1);
            chances = [.. chances.Select((c, i) => i >= Epic - 1 ? c * more : c)];
        }
        int[] rarities = [.. cards.Select(card => card.Kind == CardKind.NewPower ? -1 : Roll(sim, chances))];
        bool legend = rules.PityLegendAfter > 0 && p.DryLegend >= rules.PityLegendAfter;
        bool epic = rules.PityRareGuarantee > 0 && p.DryRare >= rules.PityRareGuarantee - 1 && !rarities.Any(r => r >= Epic);
        if (legend || epic)
        {
            int[] can = [.. Enumerable.Range(0, rarities.Length).Where(i => rarities[i] >= 0)];
            if (can.Length > 0) rarities[can[sim.CardRng.Range(0, can.Length)]] = legend ? Legendary : Epic;
        }
        return rarities;
    }

    /// <summary>A level that brought no weapon for a while brings one: a new one, or more of one already held.</summary>
    private static void KeepWeaponsComing(Simulation sim, List<Card> cards, List<Card> pool)
    {
        int after = sim.CardRules.PityWeaponAfter;
        static bool Weapon(Card c) => c.Kind is CardKind.NewPower or CardKind.PowerUp;
        if (after <= 0 || sim.Player.DryWeapon < after || cards.Count == 0 || cards.Any(Weapon)) return;
        Card[] weapons = [.. pool.Where(Weapon)];
        if (weapons.Length > 0) cards[sim.CardRng.Range(0, cards.Count)] = weapons[sim.CardRng.Range(0, weapons.Length)];
    }

    /// <summary>A level is decided: what it showed counts for or against the next ones.</summary>
    public static void Settle(Simulation sim, Decision decision)
    {
        if (!decision.LevelUp) return;
        PlayerState p = sim.Player;
        int best = decision.Cards.Max(c => c.Kind is CardKind.PowerUp or CardKind.Protocol ? c.Rarity : 0);
        p.DryRare = best >= Epic ? 0 : p.DryRare + 1;
        p.DryLegend = best >= Legendary ? 0 : p.DryLegend + 1;
        p.DryWeapon = decision.Cards.Any(c => c.Kind is CardKind.NewPower or CardKind.PowerUp) ? 0 : p.DryWeapon + 1;
    }

    private static void Shuffle<T>(Simulation sim, List<T> list, int take)
    {
        for (int i = 0; i < Math.Min(take, list.Count); i++)
        {
            int j = sim.CardRng.Range(i, list.Count);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>How much likelier a new power is on each card: only in the first part of the run.</summary>
    private static float NewPowerBoost(Simulation sim) =>
        !sim.Surviving && sim.Time < sim.RunLength * sim.CardRules.NewPowerBoostUntil ? sim.CardRules.NewPowerBoost : 1;

    /// <summary>Shuffles the first cards to the front; each is a new power as often as an even draw would make it, times the boost.</summary>
    private static void Deal(Simulation sim, List<Card> pool, int take, bool boostPowers = true)
    {
        float boost = boostPowers ? NewPowerBoost(sim) : 1;
        if (pool.Any(card => card.Weight != 1))
        {
            // Weighted draw without replacement; the early boost of new powers raises their chance as before.
            for (int i = 0; i < Math.Min(take, pool.Count); i++)
            {
                float total = 0, powers = 0;
                for (int j = i; j < pool.Count; j++)
                {
                    float weight = pool[j].Weight;
                    total += weight;
                    if (pool[j].Kind == CardKind.NewPower) powers += weight;
                }
                bool pickPower = powers > 0 && sim.CardRng.NextFloat() < boost * powers / total;
                float roll = sim.CardRng.NextFloat() * (pickPower ? powers : total - powers);
                int at = pool.Count - 1;
                for (int j = i; j < pool.Count; j++)
                {
                    if (pool[j].Kind == CardKind.NewPower != pickPower) continue;
                    roll -= pool[j].Weight;
                    if (roll < 0) { at = j; break; }
                }
                (pool[i], pool[at]) = (pool[at], pool[i]);
            }
            return;
        }
        if (boost == 1) { Shuffle(sim, pool, take); return; }
        for (int i = 0; i < Math.Min(take, pool.Count); i++)
        {
            int left = pool.Count - i, powers = 0;
            for (int j = i; j < pool.Count; j++) if (pool[j].Kind == CardKind.NewPower) powers++;
            bool power = powers == left || powers > 0 && sim.CardRng.NextFloat() < boost * powers / left;
            int skip = sim.CardRng.Range(0, power ? powers : left - powers), at = i;
            while (pool[at].Kind == CardKind.NewPower != power || skip-- > 0) at++;
            (pool[i], pool[at]) = (pool[at], pool[i]);
        }
    }

    /// <summary>Every power or improvement that can still be taken: owned below their ceiling, or new while a slot is free.</summary>
    private static List<Card> UpgradePool(Simulation sim)
    {
        Content c = sim.Content;
        PlayerState p = sim.Player;
        var pool = new List<Card>();
        foreach (PowerSlot slot in p.Powers)
            if (slot.Level < MaxPowerLevel(sim) && !sim.Banned.Contains(slot.Def.Id))
                pool.Add(new Card(CardKind.PowerUp, slot.Def.Name, slot.Def.Text, 0, slot.Def.Id) { Weight = sim.CardRules.PowerUpWeight });
        if (p.Powers.Count < sim.PowerSlots)
            foreach (PowerDef def in c.Powers)
                if (p.Powers.All(s => s.Def != def) && !sim.Banned.Contains(def.Id) && Builds.Allows(sim, p, def))
                    pool.Add(new Card(CardKind.NewPower, def.Name, def.Text, -1, def.Id) { Weight = sim.CardRules.NewPowerWeight });
        foreach (ProtocolDef def in c.Protocols)
        {
            bool owned = p.Protocols.TryGetValue(def, out int level);
            if (!sim.Banned.Contains(def.Id) && Fits(sim, def.Stat) &&
                (owned ? level < sim.Balance.MaxProtocolLevel : p.Protocols.Count < sim.ProtocolSlots && Builds.Allows(sim, p, def)))
                pool.Add(new Card(CardKind.Protocol, def.Name, def.Text, 0, def.Id) { Weight = def.Weight });
        }
        return pool;
    }

    /// <summary>Rolls a rarity for each power or improvement card and fills what it gives and its words.</summary>
    private static void RateCards(Simulation sim, List<Card> cards, int least = 0)
    {
        Content c = sim.Content;
        PlayerState p = sim.Player;
        int[] rarities = Rarities(sim, cards);
        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            if (card.Kind is not (CardKind.PowerUp or CardKind.Protocol)) continue;
            int rarity = Math.Max(least, rarities[i]);
            if (card.Kind == CardKind.PowerUp)
            {
                PowerSlot slot = p.Powers.First(s => s.Def.Id == card.Id);
                var (gains, actual) = Improve(sim, slot, rarity);
                cards[i] = card with { Rarity = actual, Gains = gains, Text = string.Join('\n', gains.Select(g => Told(c, slot, g.Stat, g.Value))) };
            }
            else
            {
                ProtocolDef def = c.Protocols.First(d => d.Id == card.Id);
                float levels = sim.CardRules.RarityScale[rarity];
                if (def.Stat == "random")
                {
                    // Número Aleatório: the attribute is drawn when the card is dealt.
                    StatueDef[] pool_ = [.. c.Statues.Where(u => Fits(sim, u.Stat))];
                    string stat = pool_[sim.CardRng.Range(0, pool_.Length)].Stat;
                    StatueDef picked = pool_.First(u => u.Stat == stat);
                    float amount = Amount(sim, stat, picked.Value * (def.Value / 0.1f) * levels);
                    cards[i] = card with { Rarity = rarity, Value = amount, Id = def.Id + "|" + stat,
                        Text = c.Text("st_" + stat, Format(stat, amount)) };
                    continue;
                }
                (string Stat, float Value)[] gains = def.Family == "" ? [(def.Stat, Amount(sim, def.Stat, def.Value * levels))] : Widen(sim, def, rarity);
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
        KeepWeaponsComing(sim, cards, pool);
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
                    Card item = ModuleCard(sim, items);
                    if (item.Kind == CardKind.Module) extra = item;
                }
                extra ??= StatCard(sim, taken, 0);
                if (extra is null) break;
                cards.Add(extra);
            }
        }
        if (cards.Count < 3) cards.Add(new Card(CardKind.Heal, c.Text("heal"), c.Text("healText")));
        if (cards.Count < 3) cards.Add(new Card(CardKind.Bits, c.Text("bitsCard"), c.Text("bitsText")));
        return new Decision(c.Text("levelUp", p.TotalLevel), [.. cards], LevelUp: true);
    }

    // ---- What an improvement gives (Igor's table): a rarer card gives more, in one, two or three attributes. ----

    /// <summary>In how many attributes the card gives, at most <paramref name="most"/>, and how much of a level-1 weapon in each.</summary>
    private static (int Attributes, float Share) Spread(Simulation sim, int rarity, int most)
    {
        Cards rules = sim.CardRules;
        float[][] tables = [rules.UpgradeOne, rules.UpgradeTwo, rules.UpgradeThree];
        int[] can = [.. Enumerable.Range(0, Math.Min(most, 3)).Where(n => tables[n][rarity] > 0)];
        if (can.Length == 0) return (1, rules.UpgradeTwo[rarity]);
        int n = can[sim.CardRng.Range(0, can.Length)];
        return (n + 1, tables[n][rarity]);
    }

    /// <summary>
    /// A weapon card has four attributes: damage and attack speed (common, 3 and 4), the power's own medium-synergy
    /// attribute (2) and its high-synergy one (1). The composition decides the rarity: common attributes only = Comum;
    /// attribute 1 or 2 alone = Semi-raro; an amount above the minimum = Raro; 1 or 2 with 3 and/or 4 = Épico;
    /// 1 and 2 (with or without 3/4) = Lendário. The rarer the card, the bigger the reward.
    /// </summary>
    private static ((string Stat, float Value)[] Gains, int Rarity) Improve(Simulation sim, PowerSlot slot, int requestedRarity)
    {
        Cards rules = sim.CardRules;
        string rank1 = slot.Def.UpgradeRank[0], rank2 = slot.Def.UpgradeRank[1];
        bool Can(string stat, bool high) => stat != "count" || (rules.UpgradeQuantityMax - slot.More) >= (high ? 2 : 1);
        string Special()
        {
            bool one = Can(rank1, false), two = Can(rank2, false);
            if (!one && !two) return "";
            if (!one) return rank2;
            if (!two) return rank1;
            float chance = Math.Min(0.85f, rules.UpgradeRank1Share * (1 + sim.Stats["luck"]));
            return sim.CardRng.NextFloat() < chance ? rank1 : rank2;
        }
        var picks = new List<(string Stat, bool High)>();
        int rarity = requestedRarity;
        void Common()
        {
            picks.Add((sim.CardRng.Range(0, 2) == 0 ? "damage" : "attackSpeed", false));
        }
        void HighSingle()
        {
            string[] all = [.. new[] { rank1, rank2, "damage", "attackSpeed" }.Where(s => Can(s, true))];
            picks.Add((all[sim.CardRng.Range(0, all.Length)], true));
        }
        void Epic()
        {
            string special = Special();
            if (special == "") { rarity = 2; HighSingle(); return; }
            picks.Add((special, false));
            int sub = sim.CardRng.Range(0, 3);
            if (sub != 1) picks.Add(("damage", false));
            if (sub != 0) picks.Add(("attackSpeed", false));
        }
        switch (requestedRarity)
        {
            case 0: Common(); break;
            case 1:
                string special = Special();
                if (special == "") { rarity = 0; Common(); }
                else picks.Add((special, false));
                break;
            case 2: HighSingle(); rarity = 2; break;
            case 3: Epic(); rarity = 3; break;
            default:
                if (!Can(rank1, false) || !Can(rank2, false)) { rarity = 3; Epic(); break; }
                picks.Add((rank1, false));
                picks.Add((rank2, false));
                int extra = sim.CardRng.Range(0, 4);
                if (extra is 1 or 3) picks.Add(("damage", false));
                if (extra is 2 or 3) picks.Add(("attackSpeed", false));
                rarity = 4;
                break;
        }
        string[] order = ["damage", "attackSpeed", rank1, rank2];
        var gains = picks
            .OrderBy(p => Array.IndexOf(order, p.Stat))
            .Select(p =>
            {
                float value = p.Stat == "count"
                    ? Math.Min(p.High ? 2 : 1, rules.UpgradeQuantityMax - slot.More)
                    : (p.High ? rules.UpgradeHigh : rules.UpgradeMin) * rules.UpgradeReward[rarity];
                return (p.Stat, value);
            })
            .Where(g => g.value > 0)
            .ToArray();
        return (gains, rarity);
    }

    /// <summary>A tome always gives its own attribute; the others of the card come from its family.</summary>
    private static (string, float)[] Widen(Simulation sim, ProtocolDef def, int rarity)
    {
        List<ProtocolDef> family = [.. sim.Content.Protocols.Where(o => o.Family == def.Family && o != def)];
        (int count, float share) = Spread(sim, rarity, family.Count + 1);
        float levels = share / sim.CardRules.UpgradeOne[0];
        Shuffle(sim, family, count - 1);
        return [(def.Stat, def.Value * levels), .. family.Take(count - 1).Select(o => (o.Stat, o.Value * levels))];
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
            "range" => Change(def.Range * now, def.Range * (now + value)),
            "seconds" => Change(def.Seconds * now, def.Seconds * (now + value)) + " s",
            _ => null,
        };
        return change is null ? $"{name} {more}" : $"{name} {change} ({more})";
    }

    /// <summary>One line of the card of a tome: what comes and, when it is a share, from how much to how much.</summary>
    private static string Told(Simulation sim, string stat, float value)
    {
        // Difficulty brings the same of luck, and each is an attribute of its own with its own numbers.
        if (stat == "difficulty") return Line(sim, stat, sim.Content.Text("st_difficulty"), value) + "\n" + Line(sim, "luck", sim.Content.Text("st_luck"), value);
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

    /// <summary>Quantity comes only whole, and nothing offers it past its ceiling.</summary>
    private static float Amount(Simulation sim, string stat, float value) =>
        stat == "count" ? Math.Clamp(DetMath.Round(value), 1, Math.Max(1, sim.QuantityRoom)) : value;

    internal static bool Fits(Simulation sim, string stat) => stat != "count" || sim.QuantityRoom > 0;

    /// <summary>A plain attribute, which takes no slot and has no level.</summary>
    private static void Gain(Simulation sim, string stat, float value)
    {
        sim.Bonus.Add(stat, value);
        sim.Player.Gained.Add(stat, value);
    }

    public static string Format(string stat, float value) =>
        stat == "regen" ? value.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') : ((int)DetMath.Round(Plain(stat) ? value : value * 100)).ToString();

    /// <summary>Attributes counted in points, not in shares.</summary>
    private static bool Plain(string stat) => stat is "maxHp" or "shield" or "thorns" or "count" or "regen";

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
            int rarity = Rarity(sim);
            float value = Amount(sim, uploads[i].Stat, uploads[i].Value * sim.CardRules.RarityScale[rarity]);
            return new Card(CardKind.Stat, sim.Content.Text("r" + rarity), sim.Content.Text("st_" + uploads[i].Stat, Format(uploads[i].Stat, value)),
                rarity, uploads[i].Stat, value);
        }).ToArray();
        return new Decision(sim.Content.Text("statue"), cards, source);
    }

    /// <summary>Modules have four rarities and cards five: modules have no Semi-raro.</summary>
    public static int RarityOf(ModuleDef module) => module.Rarity == 0 ? 0 : module.Rarity + 1;

    /// <param name="least">The lowest rarity it may have, as in modules.json.</param>
    private static Card ModuleCard(Simulation sim, List<int> taken, int least = 0)
    {
        int rarity = Math.Max(least, Roll(sim, sim.CardRules.ModuleChances));
        var pool = new List<int>();
        ModuleDef[] modules = sim.Content.Modules;
        bool Open(int i) => !taken.Contains(i) && !ModuleAtCap(sim, modules[i].Id);
        for (int i = 0; i < modules.Length; i++)
            if (modules[i].Rarity == rarity && Open(i) && (modules[i].Stat != "revive" || sim.Stats["revive"] == 0) && Fits(sim, modules[i].Stat)) pool.Add(i);
        if (pool.Count == 0)
            for (int i = 0; i < modules.Length; i++)
                if (modules[i].Rarity == 0 && Open(i)) pool.Add(i);
        if (pool.Count == 0)
            for (int i = 0; i < modules.Length; i++)
                if (Open(i)) pool.Add(i);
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
        var cards = new List<Card>();
        for (int i = 0; i < 3; i++)
        {
            Card module = ModuleCard(sim, taken);
            if (module.Kind == CardKind.Bits) break; // every item already at its copy cap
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
        // Too many chests without anything above rare: this one brings an epic option at least.
        bool owed = sim.CardRules.PityChestAfter > 0 && p.DryChest >= sim.CardRules.PityChestAfter;
        int least = Math.Max(boss ? drops.BossChestMinRarity : kind == 2 ? drops.MinibossChestMinRarity : drops.ChestMinRarity, owed ? Epic : 0);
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
                    Card module = ModuleCard(sim, taken, ModuleLeast(least));
                    if (module.Kind == CardKind.Module) added = module;
                }
                added ??= StatCard(sim, stats, least);
                if (added is null && !wantItem)
                {
                    Card module = ModuleCard(sim, taken, ModuleLeast(least));
                    if (module.Kind == CardKind.Module) added = module;
                }
                if (added is null) break;
                cards.Add(added);
            }
        }
        else
        {
            var pool = UpgradePool(sim);
            Deal(sim, pool, Math.Min(drops.ChestOptions, pool.Count), boostPowers: false);
            var chosen = pool.Take(Math.Min(drops.ChestOptions, pool.Count)).ToList();
            if (chosen.Count > 0) RateCards(sim, chosen, least);
            cards.AddRange(chosen);
            var stats = new HashSet<string>();
            while (cards.Count < drops.ChestOptions)
            {
                Card? stat = StatCard(sim, stats, least);
                if (stat is null) break;
                cards.Add(stat);
            }
        }
        if (cards.Count == 0) cards.Add(new Card(CardKind.Heal, sim.Content.Text("heal"), sim.Content.Text("healText")));
        p.DryChest = cards.Any(c => c.Rarity >= Epic) ? 0 : p.DryChest + 1;
        sim.Decision = new Decision(sim.Content.Text(boss ? "bossChest" : "chest"), [.. cards], Chest: true, PickOne: true);
    }

    /// <summary>Modules skip the Semi-raro step: Raro is index 1 of modules and 2 of cards.</summary>
    private static int ModuleLeast(int cardLeast) => cardLeast <= 0 ? 0 : cardLeast <= 2 ? 1 : cardLeast == 3 ? 2 : 3;

    private static Card? StatCard(Simulation sim, HashSet<string> taken, int least)
    {
        StatueDef[] all = [.. sim.Content.Statues.Where(u => Fits(sim, u.Stat) && !taken.Contains(u.Stat))];
        if (all.Length == 0) return null;
        StatueDef picked = all[sim.CardRng.Range(0, all.Length)];
        taken.Add(picked.Stat);
        int rarity = Math.Max(least, Rarity(sim));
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
        float value = gift.Value * sim.CardRules.RarityScale[Rarity(sim)];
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

    /// <summary>An item stops coming when it has as many copies as balance.json allows.</summary>
    public static bool ModuleAtCap(Simulation sim, string id) =>
        sim.Player.Modules.Count(m => m.Id == id) >= sim.Balance.MaxModuleCopies;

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
            List<ModuleDef> can = [.. rarity.Where(m => m.Stat != "revive" && Fits(sim, m.Stat) && !ModuleAtCap(sim, m.Id)).Distinct()];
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
