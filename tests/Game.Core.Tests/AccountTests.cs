using Game.Core;

namespace Game.Core.Tests;

/// <summary>The comics of the heroes, which open the whole game (decision 162).</summary>
public sealed class AccountTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static int First => Data.Account.FirstPanelXp;
    private static int Each => Data.Account.PanelXp;

    private static Profile Started(string hero = "brasito")
    {
        var p = new Profile();
        p.Begin(Data, hero);
        return p;
    }

    private static void Win(Profile p, int xp)
    {
        // By the way of any run: the free XP of who follows a comic.
        p.SpareXp += xp;
        p.Follow(Data, p.Comic);
    }

    [Fact]
    public void Everything_starts_shut_but_the_first_hero_and_a_small_kit()
    {
        var p = new Profile();
        Assert.True(p.NeedsHero);
        Assert.All(Data.Monsters, m => Assert.False(p.MonsterOpen(Data, m)));
        p.Begin(Data, "glub");
        Assert.False(p.NeedsHero);
        Assert.Equal("glub", Assert.Single(Data.Monsters, m => p.MonsterOpen(Data, m)).Id);
        Assert.Equal(["boomerang", "homing"], Data.Powers.Select(w => w.Id).Where(id => p.WeaponUnlocked(Data, id)).Order());
        Assert.Equal(["memory", "potency"], Data.Protocols.Select(w => w.Id).Where(id => p.UpgradeUnlocked(Data, id)).Order());
        Assert.Equal(["battery", "cooler", "ram"], Data.Modules.Select(w => w.Id).Where(id => p.Has(Data, "item", id)).Order());
        RunRules rules = p.Rules(Data);
        Assert.Equal((0, 0), (rules.ExtraPowerSlots, rules.ExtraProtocolSlots));
        Assert.Contains("fire_arc", rules.LockedIds);
        Assert.DoesNotContain("homing", rules.LockedIds);
    }

    [Fact]
    public void A_run_only_offers_what_is_open()
    {
        RunRules rules = Started().Rules(Data);
        for (ulong seed = 1; seed <= 30; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed, rules);
            for (int i = 0; i < 6; i++) Offers.FreeModule(sim);
            Assert.All(sim.Player.Modules, m => Assert.DoesNotContain(m.Id, rules.LockedIds));
        }
    }

    [Fact]
    public void Every_comic_has_six_panels_with_the_hero_first_and_the_look_and_the_pet_last()
    {
        foreach (MonsterDef m in Data.Monsters)
        {
            ComicDef k = Comics.Of(Data, m.Id);
            Assert.Equal(6, k.Panels.Length);
            Assert.Equal(["hero:" + m.Id, "weapon:" + m.Power], k.Panels[0]);
            string[] Types(int panel) => [.. Comics.Panel(Data, m.Id, panel).Select(r => r.Type)];
            Assert.Contains("color", Types(2));
            Assert.Contains("hat", Types(3));
            Assert.Contains("effect", Types(4));
            Assert.Equal(["look", "pet"], Types(5)[^2..]);
        }
    }

    [Fact]
    public void Xp_goes_to_one_comic_and_the_rest_of_it_to_the_next_panel()
    {
        Profile p = Started();
        int gold = p.Gold;
        Win(p, First + 40);
        Assert.Equal((2, 40), (p.PanelsOf("brasito"), p.ComicXp["brasito"]));
        Assert.True(p.WeaponUnlocked(Data, "firewall") && p.Has(Data, "item", "coffee"));
        Assert.Equal(gold + 5, p.Gold);
        // Another comic is a hero to open; the first one keeps its XP.
        p.Follow(Data, "voltik");
        Win(p, Each - 1);
        Assert.False(p.Has(Data, "hero", "voltik"));
        Win(p, 1);
        Assert.True(p.Has(Data, "hero", "voltik") && p.WeaponUnlocked(Data, "chain"));
        Assert.Equal(40, p.ComicXp["brasito"]);
        Profile read = Profile.Parse(p.Serialize());
        Assert.Equal((2, 1, "voltik", 40), (read.PanelsOf("brasito"), read.PanelsOf("voltik"), read.Comic, read.ComicXp["brasito"]));
    }

    [Fact]
    public void A_whole_comic_asks_for_the_next_and_loses_no_xp()
    {
        Profile p = Started();
        Win(p, First + 4 * Each + 90);
        Assert.True(p.ComicDone(Data, "brasito") && p.NeedsComic(Data));
        Assert.Equal(90, p.SpareXp);
        Assert.Equal(0, p.Follow(Data, "nevi"));
        Assert.Equal((90, 0), (p.ComicXp["nevi"], p.SpareXp));
        Assert.False(p.NeedsComic(Data));
        foreach (ComicDef k in Data.Comics) { p.Follow(Data, k.Id); Win(p, 6 * Each); }
        Assert.True(p.AllComicsDone(Data));
        Assert.False(p.NeedsComic(Data));
        Assert.All(Comics.Everything(Data), key => Assert.True(p.Has(Data, Reward.Of(key).Type, Reward.Of(key).Id)));
        Assert.Empty(p.Rules(Data).LockedIds);
    }

    [Theory]
    [InlineData("""{"version":2,"gold":25,"cleared":["cabos:1"]}""", 200)]
    [InlineData("""{"version":2,"gold":5000}""", 3500)]
    public void A_save_from_before_the_unlocks_keeps_the_game_and_wins_the_looks(string json, int spare)
    {
        Profile p = Profile.Parse(json);
        p.KeepOpened(Data);
        Assert.False(p.NeedsHero);
        Assert.True(p.NeedsComic(Data));
        Assert.Equal(spare, p.SpareXp);
        foreach (string key in Comics.Everything(Data))
            Assert.Equal(!Content.CosmeticTypes.Contains(Reward.Of(key).Type), p.Has(Data, Reward.Of(key).Type, Reward.Of(key).Id));
        Assert.Empty(p.Rules(Data).LockedIds);
        string once = p.Serialize();
        Profile again = Profile.Parse(once);
        again.KeepOpened(Data);
        Assert.Equal(once, again.Serialize());
    }

    [Fact]
    public void A_save_from_the_levels_keeps_what_they_had_opened()
    {
        // 4 levels of XP: two slots, Brasito and a weapon.
        Profile p = Profile.Parse("""{"version":2,"accountVersion":2,"accountXp":860}""");
        p.KeepOpened(Data);
        Assert.Equal(["brasito", "nevi", "voltik"], Data.Monsters.Where(m => p.MonsterOpen(Data, m)).Select(m => m.Id).Order());
        Assert.True(p.HasThird(Data, "slot_power") && p.HasThird(Data, "slot_protocol") && p.WeaponUnlocked(Data, "glitch_zone") && p.WeaponUnlocked(Data, "mines"));
        Assert.False(p.WeaponUnlocked(Data, "beam"));
        Assert.Equal((860, 3), (p.SpareXp, p.TotalPanels));
    }

    private static Content With(Func<string, string, string> change)
    {
        string folder = SimulationTests.FindContent(), copy = Directory.CreateTempSubdirectory().FullName;
        foreach (string file in Directory.GetFiles(folder))
            File.WriteAllText(Path.Combine(copy, Path.GetFileName(file)), change(Path.GetFileName(file), File.ReadAllText(file)));
        try { return Content.Load(copy); }
        finally { Directory.Delete(copy, true); }
    }

    /// <summary>Asked for by Igor: what arrives or moves later never shuts a thing.</summary>
    [Fact]
    public void What_was_opened_stays_open_when_the_comics_change()
    {
        Profile p = Started();
        Win(p, First);
        Content moved = With((name, text) => name == "comics.json" ? text.Replace("\"weapon:firewall\", ", "").Replace("\"item:fatal\",", "\"item:fatal\", \"weapon:firewall\",") : text);
        Profile read = Profile.Parse(p.Serialize());
        read.KeepOpened(moved);
        Assert.Equal(("brasito", 5), Comics.Place(moved, "weapon", "firewall"));
        Assert.True(read.WeaponUnlocked(moved, "firewall"));
        // And nothing can be left without a place.
        Assert.Throws<InvalidDataException>(() => With((name, text) => name == "comics.json" ? text.Replace("\"weapon:firewall\", ", "") : text));
    }

    [Fact]
    public void The_first_miniboss_and_the_first_win_pay_once()
    {
        int Of(Profile p, bool miniboss, bool won, int difficulty = 0)
        {
            using var sim = new Simulation(Data, Data.Monsters[1], 7, p.Rules(Data), 0, difficulty);
            sim.Player.Kills = 1000;
            for (int i = 0; i < 60 * 30; i++) sim.Step(default);
            if (miniboss) sim.MinibossesBeaten = 1;
            if (won) sim.Beaten.Add(0);
            p.XpGained = 0;
            p.Finish(sim, Data);
            Assert.Equal(Profile.RunXp(sim, Data) + p.XpBonus.Sum(b => b.Xp), p.XpGained);
            return p.XpGained;
        }
        Profile p = Started("voltik");
        int plain = Of(Started("voltik"), false, false), first = Of(p, true, false), second = Of(p, true, true), third = Of(p, true, true);
        Assert.InRange(plain, 5, 60);
        Assert.Equal(plain + Data.Account.FirstMinibossXp, first);
        Assert.Equal(plain + Data.Account.XpPerMap + Data.Account.FirstWinXp, second);
        Assert.Equal(second - Data.Account.FirstWinXp, third);
        Assert.True(Of(p, true, true, 1) > third && Of(p, true, true, 2) > Of(p, true, true, 1));
    }

    [Fact]
    public void Clothes_are_only_worn_by_their_owner_and_once_open()
    {
        Profile p = Started();
        p.Wear("brasito", new Outfit(Hat: "brasito_leather", Pet: "owl"));
        Assert.Equal(Outfit.None, p.Wears(Data, "brasito"));
        p.Panels["brasito"] = p.Panels["zunzo"] = 6;
        p.KeepOpened(Data);
        Assert.Equal(new Outfit(Hat: "brasito_leather", Pet: "owl"), p.Wears(Data, "brasito"));
        Assert.Equal(new Outfit(Pet: "owl"), Outfit.Read(Data, "glub", p.Worn["brasito"]));
        Assert.Equal(Outfit.None, Outfit.Read(Data, "glub", "what,is,this"));
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules(), Outfit: p.Worn["brasito"])], 3);
        using var bare = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 3);
        Assert.Equal("owl", sim.Player.Outfit.Pet);
        for (int i = 0; i < 300; i++) { sim.Step(default); bare.Step(default); }
        Assert.Equal(bare.Checksum(), sim.Checksum());
    }
}
