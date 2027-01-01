using System.Text.Json;
using Game.Core;

namespace Game.Core.Tests;

public sealed class IconTests
{
    /// <summary>The game shows a question mark for content without an icon; what ships must have one. They are drawn in tools/IconGen.</summary>
    [Fact]
    public void EverythingToChooseHasItsIcon()
    {
        string content = SimulationTests.FindContent();
        Content c = Content.Load(content);
        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(Path.Combine(content, "..", "assets", "sprites", "icons.json")));
        JsonElement icons = file.RootElement.GetProperty("sprites");
        IEnumerable<string> wanted =
        [
            .. c.Powers.Select(x => "power_" + x.Id), .. c.Protocols.Select(x => "protocol_" + x.Id), .. c.Modules.Select(x => "module_" + x.Id),
            .. c.Statues.Select(x => "stat_" + x.Stat), .. c.Shop.Select(x => "shop_" + x.Id), .. c.Missions.Select(x => "mission_" + x.Id),
            .. c.Deals.Select(x => "deal_" + x.Id), .. c.Npcs.SelectMany(x => x.Offers).SelectMany(o => new[] { "stat_" + o.Gives, "stat_" + o.Takes }),
            "stat_difficulty", "card_curse", "body_seller", .. c.Ults.Select(x => "ult_" + x.Id), .. c.Difficulties.Select(x => "difficulty_" + x.Id),
            .. c.Maps.SelectMany(x => new[] { "map_" + x.Id, "objective_" + x.Objective }),
            .. c.Monsters.SelectMany(x => Enumerable.Range(0, 5).Select(form => $"body_{x.Id}_{form}")),
            .. c.Npcs.SelectMany(x => x.Offers.Select((_, i) => $"offer_{x.Id}_{i}").Append("body_" + x.Model)),
            .. c.Enemies.Select(x => "body_" + x.Sprite), .. c.Enemies.Select(x => "portrait_" + x.Sprite), "roll", "unknown",
            .. c.Cosmetics.Select(x => $"{x.Type}_{x.Id}"),
        ];
        string missing = string.Join(", ", wanted.Where(name => !icons.TryGetProperty(name, out _)));
        Assert.Equal("", missing);
    }
}
