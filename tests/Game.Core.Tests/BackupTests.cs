namespace Game.Core.Tests;

public sealed class BackupTests
{
    private static ContentStore Files() => new(file => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), file)));

    [Fact]
    public void EverythingComesBack()
    {
        var save = new Profile { Chips = 321, Kills = 9, Muted = true, Quality = 5, Resolution = 200, FrameLimit = 144, FpsCorner = 2, LastMap = 1, Name = "Zé \"o\" 1" };
        save.Cleared.Add("cabos:2");
        save.Bought["reroll"] = 1;
        save.Missions.Add("m1");
        save.Looks["glow"] = 0;
        const string changes = "graphics.json\tglow\t0.5\nstrings.json\tplay\t\"Vai, \\\"já\\\"\"";
        Backup back = Assert.IsType<Backup>(Backup.Read(" " + Backup.Write(save, changes) + "\n"));
        Assert.Equal(save.Serialize(), back.Save!.Serialize());
        Assert.Equal(changes, back.Changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("oi")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("""{"version":1,"chips":5}""")]
    [InlineData("""{"game":"outro","save":{"version":1}}""")]
    [InlineData("""{"game":"monstro-de-dados-2","save":null}""")]
    [InlineData("""{"game":"monstro-de-dados-2","save":{"version":99}}""")]
    [InlineData("""{"game":"monstro-de-dados-2","save":{"version":1,"chips":-5}}""")]
    [InlineData("""{"game":"monstro-de-dados-2","save":{"version":1,"chips":"muitos"}}""")]
    public void AnythingElseIsRefused(string text) => Assert.Null(Backup.Read(text));

    [Fact]
    public void ACutFileIsRefused()
    {
        string whole = Backup.Write(new Profile { Chips = 5 }, "");
        for (int i = 0; i < whole.Length; i++) Assert.Null(Backup.Read(whole[..i]));
    }

    [Fact]
    public void AnOlderBackupGetsTheNewOptions()
    {
        Profile p = Backup.Read("""{"game":"monstro-de-dados-2","save":{"version":1,"chips":7,"looks":null,"cleared":null}}""")!.Save!;
        Assert.Equal((7, 100, Profile.DefaultQuality), (p.Chips, p.Resolution, p.Quality));
        Assert.Empty(p.Looks);
    }

    /// <summary>What the automatic graphics had chosen is forgotten once; what the person has done is not.</summary>
    [Fact]
    public void ASaveFromTheAutomaticStartsAtFullResolution()
    {
        Profile p = Profile.Parse("""{"version":1,"chips":7,"quality":0,"autoQuality":1,"autoQualityFor":"1x1","sceneScale":0,"sceneTarget":60}""");
        Assert.Equal((7, Profile.DefaultQuality, 100, Profile.DefaultFrameLimit), (p.Chips, p.Quality, p.Resolution, p.FrameLimit));
        Assert.Equal(1, Profile.Parse("""{"version":1,"quality":1}""").Quality);
    }

    [Theory]
    [InlineData("balance.json\tformatStart\t\"x\"")]
    [InlineData("quality.json\tlow.trialFrom\t-1")]
    [InlineData("quality.json\tlow.trialFrom\t}{")]
    public void BadChangesLeaveTheOldOnes(string bad)
    {
        ContentStore files = Files();
        Assert.NotNull(files.TryImport("graphics.json\tglow\t0.5"));
        string before = files.Export();
        Assert.Contains("glow", before);
        // Values that name nothing are harmless and let through.
        if (files.TryImport(bad) is null) Assert.Equal(before, files.Export());
        else Assert.DoesNotContain("quality", bad);
    }
}
