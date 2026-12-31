using Game.Core;
using Xunit;

namespace Game.Core.Tests;

public sealed class SettingsTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), file));

    [Fact]
    public void EveryValueOfEveryContentFileHasAComment()
    {
        foreach (string file in Content.Files)
        {
            List<Setting> settings = Settings.Parse(Read(file));
            Assert.NotEmpty(settings);
            foreach (Setting s in settings) Assert.True(s.Comment.Length > 0, $"{file}: {s.Path} has no comment");
            Assert.Equal(settings.Count, settings.Select(s => s.Path).Distinct().Count());
        }
    }

    [Fact]
    public void TheTestPanelOffersEverySpeedAndTheAcceleratedSkip()
    {
        Content data = Content.Load(SimulationTests.FindContent());
        Assert.Equal(1, data.Tools.Speeds[0]);
        Assert.Contains(4, data.Tools.Speeds);
        Assert.Contains(8, data.Tools.Speeds);
        Assert.Contains(16, data.Tools.Speeds);
        Assert.InRange(data.Tools.SkipMinutes, 1, 60);
        Assert.InRange(data.Tools.SkipSpeed, 1, 200);
        Assert.InRange(data.Tools.SkipFps, 5, 60);
    }

    [Fact]
    public void EveryMonsterCanStartWithAnyAttribute()
    {
        var paths = Settings.Parse(Read("monsters.json")).Select(s => s.Path).ToHashSet();
        foreach (MonsterDef m in Content.Load(SimulationTests.FindContent()).Monsters)
            foreach (string stat in Stats.All) Assert.Contains($"{m.Id}.baseStats.{stat}", paths);
    }

    [Fact]
    public void ApplyingChangesOnlyTouchesTheValue()
    {
        string text = Read("enemies.json");
        string changed = Settings.Apply(text, new Dictionary<string, string> { ["tank.hp"] = "999", ["no.such"] = "1" });
        Assert.Equal("999", Settings.Parse(changed).Single(s => s.Path == "tank.hp").Value);
        Assert.Equal(text.Split('\n').Length, changed.Split('\n').Length);
        Assert.Equal(1, text.Split('\n').Zip(changed.Split('\n')).Count(p => p.First != p.Second));
    }

    [Fact]
    public void TheStoreKeepsGoodChangesAndRejectsBadOnes()
    {
        var store = new ContentStore(Read);
        Content content = store.Set("balance.json", "playerSpeed", "90");
        Assert.Equal(90, content.Balance.PlayerSpeed);
        Assert.Throws<InvalidDataException>(() => store.Set("balance.json", "maxPowerLevel", "0"));
        Assert.Throws<InvalidDataException>(() => store.Set("balance.json", "powerSlots", "1.5"));
        Assert.Equal(1, store.ChangeCount);

        var other = new ContentStore(Read);
        other.Import(store.Export());
        Assert.Equal(90, other.Load().Balance.PlayerSpeed);
    }

    [Fact]
    public void ARunTakesNewNumbersWithoutRestarting()
    {
        var store = new ContentStore(Read);
        Content content = store.Load();
        using var sim = new Simulation(content, content.Monsters[0], 7) { Idle = true };
        for (int i = 0; i < 600; i++) sim.Step(default);
        float before = sim.MaxHp;
        sim.Reload(store.Set("monsters.json", "brasito.maxHp", "500"));
        Assert.True(sim.MaxHp > before);
        sim.CheatKillAll();
        sim.CheatLevelUp();
        sim.CheatBoss();
        for (int i = 0; i < 60; i++) { sim.Answer(); sim.Step(default); }
        Assert.True(sim.BossCalled);
    }

    /// <summary>One entry of a list or one file goes back to the defaults, and the rest of the changes stay.</summary>
    [Fact]
    public void A_section_goes_back_to_the_defaults_alone()
    {
        string folder = SimulationTests.FindContent();
        var store = new ContentStore(f => File.ReadAllText(Path.Combine(folder, f)));
        store.Set("enemies.json", "tank.hp", "77");
        store.Set("enemies.json", "chaser.hp", "78");
        store.Set("graphics.json", "fallSeconds", "3");
        Assert.Equal(3, store.ChangeCount);
        Assert.Equal((2, 1), (store.ChangesIn("enemies.json", null), store.ChangesIn("enemies.json", "tank")));
        Content after = store.ResetSection("enemies.json", "tank");
        Assert.NotEqual(77, after.Enemies.First(e => e.Id == "tank").Hp);
        Assert.Equal(78, after.Enemies.First(e => e.Id == "chaser").Hp);
        after = store.ResetSection("enemies.json", null);
        Assert.NotEqual(78, after.Enemies.First(e => e.Id == "chaser").Hp);
        Assert.Equal(3, after.Graphics.FallSeconds);
        store.ResetAll();
        Assert.Equal(0, store.ChangeCount);
    }

    /// <summary>What is left of the changes may not work without the ones thrown away: then nothing changes.</summary>
    [Fact]
    public void A_section_that_cannot_go_back_alone_stays()
    {
        string folder = SimulationTests.FindContent();
        var store = new ContentStore(f => File.ReadAllText(Path.Combine(folder, f)));
        store.Set("graphics.json", "chasePitchMin", "2");
        store.Set("graphics.json", "chasePitch", "4");
        Assert.Throws<InvalidDataException>(() => store.Reset("graphics.json", "chasePitchMin"));
        Assert.Equal(2, store.ChangeCount);
    }

    /// <summary>The JSON goes out and comes back the same, whole or with only the changes, and an edited value becomes a change.</summary>
    [Fact]
    public void AjustesTravelAsJson()
    {
        ContentStore New() => new(Read);
        ContentStore store = New();
        Assert.Equal("", New().ReadJson(store.ExportJson(true)));
        string text = store.Text("monsters.json"), path = Settings.Parse(text).First(s => s.Key == "maxHp").Path;
        store.Set("monsters.json", path, "77");
        store.Set("strings.json", "play", Settings.Quote("Jogar \"já\""));
        foreach (bool everything in (bool[])[true, false])
        {
            string? changes = New().ReadJson(store.ExportJson(everything));
            Assert.NotNull(changes);
            Assert.Equal(2, ContentStore.CountIn(changes));
            ContentStore other = New();
            Assert.NotNull(other.TryImport(changes));
            Assert.Equal(store.Text("monsters.json"), other.Text("monsters.json"));
            Assert.Equal("Jogar \"já\"", other.Load().Text("play"));
        }
        Assert.True(ContentStore.Same("a\nb", "b\na"));
        Assert.Contains("\t78", New().ReadJson(store.ExportJson(true).Replace("\"maxHp\": 77", "\"maxHp\": 78")));
        foreach (string bad in (string[])["", "[]", "{}", "{\"game\":\"monstro-de-dados-2-ajustes\"}", "{\"game\":1}", "{\"game\":\"monstro-de-dados-2-ajustes\",\"changes\":{\"balance.json\":3}}"])
            Assert.Null(New().ReadJson(bad));
    }

    [Fact]
    public void SetsOfChangesStayInTheSave()
    {
        var profile = new Profile();
        profile.TuneSets.Add(new TuneSet("Difícil", "a.json\tb\t1"));
        Assert.Equal(profile.TuneSets, Profile.Parse(profile.Serialize()).TuneSets);
        Assert.Empty(Profile.Parse("""{"version":1,"tuneSets":[null,{"name":"x"}]}""").TuneSets);
        // "On" from a save of before was not a choice.
        Assert.False(Profile.Parse("""{"version":1,"debug":true}""").TestTools);
        // Extra local seats are optional and tolerate older saves and junk entries.
        Assert.Empty(Profile.Parse("""{"version":1}""").ExtraSeats);
        Profile seats = Profile.Parse("""{"version":2,"extraSeats":[null,{"name":"Bia Lorem Ipsum","monster":"voltik"},{"monster":null}]}""");
        Assert.Equal(2, seats.ExtraSeats.Count);
        Assert.Equal("Bia Lorem", seats.ExtraSeats[0].Name);
        Assert.Equal("voltik", seats.ExtraSeats[0].Monster);
        Assert.Equal("", seats.ExtraSeats[1].Name);
        Assert.Equal("", seats.ExtraSeats[1].Monster);
        Profile again = Profile.Parse(seats.Serialize());
        Assert.Equal(("Bia Lorem", "voltik"), (again.ExtraSeats[0].Name, again.ExtraSeats[0].Monster));
    }

    /// <summary>Asked for by Igor: ten phrases of at most four words for the defeat, and jokes for the corner.</summary>
    [Fact]
    public void TheDefeatHasItsWords()
    {
        Dictionary<string, string> texts = Content.Load(SimulationTests.FindContent()).Strings;
        string[] phrases = [.. texts.Where(t => t.Key.StartsWith("fallPhrase", StringComparison.Ordinal)).Select(t => t.Value)];
        Assert.Equal(10, phrases.Distinct().Count());
        Assert.All(phrases, p => Assert.InRange(p.Split(' ').Length, 1, 4));
        for (int i = 1; i <= texts.Keys.Count(k => k.StartsWith("fallJoke", StringComparison.Ordinal)); i++) Assert.True(texts.ContainsKey($"fallJoke{i}"));
    }
}
