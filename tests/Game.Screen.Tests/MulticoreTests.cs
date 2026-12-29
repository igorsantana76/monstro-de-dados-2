using Game.Engine;

namespace Game.Screen.Tests;

/// <summary>The Advanced video page offers Automatic / Off and remembers the choice in the save.</summary>
[Collection("window")]
public class MulticoreTests(GameWindow window)
{
    [Theory]
    [InlineData(360, 640)]
    [InlineData(640, 400)]
    [Trait("Group", "menus")]
    public void SeveralCoresOptionTogglesAndPersists(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Advanced");
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Automático");
        p.Tap("Núcleos");
        Assert.Contains("\"threads\":1", p.Save.Text ?? "");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Desligado");
        p.Tap("Núcleos");
        Assert.Contains("\"threads\":0", p.Save.Text ?? "");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Automático");
    });
}
