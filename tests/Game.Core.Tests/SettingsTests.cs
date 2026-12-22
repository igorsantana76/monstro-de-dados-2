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
        Assert.Throws<InvalidDataException>(() => store.Set("balance.json", "xpBase", "0"));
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
        for (int i = 0; i < 60; i++) { if (sim.Decision is not null) sim.Choose(0); sim.Step(default); }
        Assert.True(sim.BossCalled);
    }
}
