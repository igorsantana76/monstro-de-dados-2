using System.Text.Json;
using Game.Engine;
using Xunit;

namespace Game.Core.Tests;

public sealed class AnimationTests
{
    private static JsonElement Models() => JsonDocument.Parse(
        File.ReadAllText(Path.Combine(SimulationTests.FindContent(), "..", "assets", "models", "models.json"))).RootElement;

    [Fact]
    public void EveryContentFileHasANameInTheTuneScreen()
    {
        Content content = Content.Load(SimulationTests.FindContent());
        foreach (string file in Content.Files) Assert.NotEmpty(content.Text("file_" + Path.GetFileNameWithoutExtension(file)));
    }

    [Fact]
    public void CurvePassesThroughItsKeysAndFillsTheFramesBetween()
    {
        var curve = new Curve([[0, 0, 0, 0], [0.25f, 10, 0, 0], [0.5f, 0, 0, 0], [0.75f, -10, 0, 0], [1, 0, 0, 0]], true);
        Assert.Equal(10, curve.Sample(0.25f).X, 3);
        Assert.Equal(-10, curve.Sample(0.75f).X, 3);
        float previous = curve.Sample(0).X;
        for (int i = 1; i <= 240; i++)
        {
            float now = curve.Sample(i / 240f).X;
            Assert.True(MathF.Abs(now - previous) < 0.4f, $"jump at frame {i}");
            Assert.True(i == 240 || now != previous, $"held frame at {i}");
            previous = now;
        }
    }

    [Fact]
    public void LoopingClipsEndWhereTheyBegin()
    {
        foreach (JsonProperty clip in Models().EnumerateObject().Single(p => p.Name.Equals("clips", StringComparison.OrdinalIgnoreCase)).Value.EnumerateObject())
        {
            if (!clip.Value.GetProperty("loop").GetBoolean()) continue;
            foreach (JsonProperty track in clip.Value.GetProperty("tracks").EnumerateObject())
                foreach (JsonProperty curve in track.Value.EnumerateObject())
                {
                    if (curve.Value.ValueKind != JsonValueKind.Array) continue;
                    float[][] keys = curve.Value.Deserialize<float[][]>()!;
                    for (int axis = 1; axis <= 3; axis++)
                    {
                        // The spinning parts look the same after half a turn.
                        float gap = MathF.Abs(keys[^1][axis] - keys[0][axis]);
                        Assert.True((curve.Name == "turn" ? gap % 180 : gap) < 0.001f, $"{clip.Name}.{track.Name}.{curve.Name} jumps at the seam");
                    }
                }
        }
    }
}
