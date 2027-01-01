using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Core;

public sealed record Branch(string Name, string Text, string Stat, float Value, string Stat2, float Value2);
/// <summary>One innate passive per hero: its own name and effect, with per-level scaling and optional special mechanics.</summary>
public sealed record PassiveDef(string Name, string Text, string Effect, string Trigger, string Stat, float PerLevel, float Cap,
    string Stat2 = "", float PerLevel2 = 0, float Cap2 = 0, float SpeedToDamage = 0, float PoseSeconds = 0, float CoinSeconds = 0);
public sealed record MonsterDef(string Id, string Name, string Text, string Power, float MaxHp, PassiveDef Passive,
    Dictionary<string, float> BaseStats, Branch[] Branches, string Unlock)
{
    [JsonIgnore] public string PassiveStat => Passive.Stat;
    [JsonIgnore] public float PassivePerLevel => Passive.PerLevel;
    [JsonIgnore] public float PassiveCap => Passive.Cap;
    [JsonIgnore] public string PassiveStat2 => Passive.Stat2;
    [JsonIgnore] public float PassivePerLevel2 => Passive.PerLevel2;
    [JsonIgnore] public float PassiveCap2 => Passive.Cap2;
    [JsonIgnore] public float SpeedToDamage => Passive.Effect == "speed_to_damage" ? Passive.SpeedToDamage : 0;
    [JsonIgnore] public float PoseSeconds => Passive.Effect == "pose_coin" ? Passive.PoseSeconds : 0;
    [JsonIgnore] public float CoinSeconds => Passive.Effect == "pose_coin" ? Passive.CoinSeconds : 0;
}
public sealed record StatueDef(string Stat, float Value);
/// <param name="Upgrades">The two own attributes this power can improve, with the names its card shows. Together with damage and attack speed they make the four attributes of its upgrade cards.</param>
/// <param name="UpgradeRank">Those two attributes in synergy order: high synergy (rare) first, medium synergy (uncommon) second.</param>
public sealed record PowerDef(string Id, string Name, string Text, string Behavior, float Damage,
    float Cooldown, float Range, int Count, float Seconds, float Speed, Dictionary<string, string> Upgrades, string[] UpgradeRank)
{
    public static readonly string[] Own = ["range", "seconds", "speed", "push", "count", "size"];
}
internal enum EnemyKind : byte { Walk, Rage, Shoot, Explode, Charger, Thief, Big }

public sealed record EnemyDef(string Id, string Name, string Sprite, float Hp, float Speed, float Damage, int Xp,
    float Radius, string Behavior, float From, int Weight)
{
    /// <summary>A boss of a map or a captain of one of its events: never stunned, frozen, slowed or pushed.</summary>
    public bool IsBig { get; } = Behavior is "boss" or "captain";
    /// <summary>Its attack is only to walk and touch, or needs the others only at the moment it happens: most of its step can be worked out apart.</summary>
    internal EnemyKind Kind { get; } = Behavior switch
    {
        "boss" or "captain" => EnemyKind.Big, "shoot" => EnemyKind.Shoot, "explode" => EnemyKind.Explode, "charger" => EnemyKind.Charger,
        "thief" => EnemyKind.Thief, "rage" => EnemyKind.Rage, _ => EnemyKind.Walk,
    };
}
/// <param name="Family">Those of the same family may come along on its cards; empty = always alone.</param>
public sealed record ProtocolDef(string Id, string Name, string Stat, float Value, string Text, string Family = "", float Weight = 1);
/// <param name="Kind">stat, chance, proc, conditional, aura or passive.</param>
/// <param name="Trigger">When a proc happens: onHit, onKill, onHurt, onRoll, onPickup, onChest, periodic, onDraft, onLevelUp or onAttack.</param>
/// <param name="Effect">What the item does; when it feeds an existing attribute it names that attribute.</param>
/// <param name="Stack">linear, hyperbolic or unique.</param>
/// <param name="Condition">When a conditional applies, such as elite.</param>
public sealed record ModuleDef(string Id, string Name, int Rarity, string Stat, float Value, string Text,
    string? Stat2 = null, float Value2 = 0, string Kind = "stat", string Trigger = "", string Effect = "", string Stack = "linear", string Condition = "");

/// <summary>The trigger each item effect is consumed by in the rules.</summary>
public static class ItemRules
{
    public static bool TriggerMatches(string effect, string trigger) => effect switch
    {
        "shock" or "freeze" or "fatal" => trigger == "onHit",
        "deathBlast" or "killCooldown" => trigger == "onKill",
        "doubleAttack" => trigger == "onAttack",
        "freeZip" => trigger == "onChest",
        "revive" => trigger == "onHurt",
        _ => true,
    };
}

public sealed record ShopDef(string Id, string Name, string Text, string Needs, int[] Costs, string Stat, float Value)
{
    /// <summary>The map and the difficulty (1 to 3) to beat before it is sold.</summary>
    public (string Map, int Difficulty) Need => Needs.Split(':') is [var map, var level] && int.TryParse(level, out int difficulty) ? (map, difficulty) : ("", 0);
}
public sealed record MissionDef(string Id, string Name, string Type, int Target, int Reward);
/// <summary>One world. The order in the file is the order they unlock.</summary>
public sealed record MapDef(string Id, string Name, string Text, int CableRuns, int WallMin, int WallMax, int ShockPatches, int ShockSize, int SandPatches, int SandSize, int IcePatches,
    int FanPatches, int ExtraZips, string[] Enemies, string Miniboss, string Boss1, string Boss2, string Objective, int ObjectiveCount,
    float ObjectiveSeconds, string ObjectiveName, float EnemyHp, float EnemyDamage, string Entrance, float EntranceSeconds, string[] MinibossNames, string PawnName, int[] PawnColor);
public sealed record DifficultyDef(string Id, string Name, string Text, float EnemyHp, float EnemyDamage, float EnemySpeed, float SpawnRate,
    float BossHp, float Chips, float Xp, float HealDrops, int CanRevive, int Objective, int Boss1, int Boss2, int NextMap);
/// <param name="Hitbox">How close to the middle it hurts to be, for those without boxes.</param>
/// <param name="Boxes">The parts of its body, one row each: see <see cref="Box"/>.</param>
public sealed record BossDef(string Id, float Hitbox, float[][] Boxes, string[] Attacks, float Tempo, string Summon, float EnrageAt, float EnrageTempo,
    float Reach, float Warning, string[] Elements)
{
    public const int MostBoxes = 5;
    private Box[]? _body;
    [JsonIgnore] public Box[] Body => _body ??= [.. Boxes.Select(row => new Box(row))];
}
/// <summary>One event on the clock of a map: a horde, the captains that come with it, or both.</summary>
public sealed record WaveDef(string Id, string Map, string Name, float At, string Shape, string[] Horde, int Count, float Seconds, int Alive,
    float HordeHp, float HordeDamage, float HordeSpeed, string[] Captains, string[] CaptainsHard, float CaptainHp, int Chests,
    string[] Weak, float WeakHp, float WeakDamage, float WeakSize, bool Random = false, bool Loot = true, int ChestLevels = 0, float ClumpGap = 0);
/// <summary>What someone living on a map offers: always a trade of one attribute for part of another. Shares, 0.1 being 10%; of the maximum health too.</summary>
public sealed record NpcOffer(string Title, string Gives, float Value, string Takes, float Cost);
public sealed record NpcDef(string Id, string Map, string Model, string Name, string Hello, string Thanks, NpcOffer[] Offers);
/// <summary>Something that happens on a map at set times. Its look is for the screen only.</summary>
public sealed record EventDef(string Id, string Map, string Name, string Look, float[] Times, float Seconds, float Every, int Strikes, float Spread,
    float Radius, float Delay, float Damage, float EnemyDamage, float EnemySpeed, float PlayerSpeed, int Gifts, int GiftValue);
/// <summary>One sound or tune: assets/audio/{Id}.ogg and how it is played. The rules never read it.</summary>
public sealed record SoundDef(string Id, float Volume, float Pitch, float Gap)
{
    /// <summary>The answers of the panel to a touch.</summary>
    public static readonly string[] OfPanel = ["tap", "back", "select", "on", "off", "start", "buy", "deny", "pick"];
    /// <summary>What the game plays by name.</summary>
    public static readonly string[] Used =
    [
        .. OfPanel, "cards", "level", "hurt", "roll", "heal", "evolve", "gem", "coin", "power", "fire", "zap", "shot", "beam", "throw", "wave", "dark", "drop",
        "kill", "blast", "bossfell", "warn", "boss", "heart", "rumble", "lightsout", "plunge", "roar", "gift", "ultready", "thunder", "pillar", "crash", "cleave", "pose", "flip", "chop", "tick", "reveal", "jackpot", "chest", "win", "lose", "music_menu",
    ];
    public bool IsMusic => Id.StartsWith("music_", StringComparison.Ordinal);
}
/// <summary>Levels of everything that is heard, from 0 to 1.</summary>
public sealed record AudioDef(float Music, float Sounds, float Low, float Fade);
public sealed record UltDef(string Id, string Name, string Text, string Kind, float Damage, float DamagePerRank, float Radius, int Count,
    int CountPerRank, float Seconds, float Cooldown, float SecondsPerKill, float LeapInvulnerable = 0);
/// <summary>Shortcuts of the Test panel: speeds of the time button and the fast jump of some minutes.</summary>
public sealed record ToolsDef(int[] Speeds, int SkipMinutes, int SkipSpeed, int SkipFps);
/// <summary>The XP of a run, which only opens panels of the comics, and what is open from the start.</summary>
public sealed record AccountDef(int FirstPanelXp, int PanelXp, float XpPerMinute, float KillsPerXp, float XpPerRunLevel, float XpPerMap, int FirstMinibossXp, int FirstWinXp,
    int SlotPowerPanels, int SlotProtocolPanels, int OldSaveXpMax, int OldGoldXp, string[] StarterWeapons, string[] StarterUpgrades, string[] StarterItems);
/// <summary>The comic of a hero: each panel is a list of rewards, "type:id", opened in order.</summary>
public sealed record ComicDef(string Id, string[][] Panels);
/// <summary>Something that only changes the looks: a colour, a hat, the effect of the weapon, a total look, or a pet.</summary>
public sealed record CosmeticDef(string Id, string Type, string Hero, string Name, string Text, string Color);

/// <summary>How the pets behave. They are only drawn: the run knows nothing about them.</summary>
public sealed record PetRules(float Radius, float Near, float Leash, float Lost, float RestMin, float RestMax, float HabitMin, float HabitMax, float Turn, float Cheer, int Crowd, float CrowdRadius, float CrowdOpacity, float Size, PetKind[] Kinds);
public sealed record PetKind(string Id, float Walk, float Run, float Nap, float Sniff, float Dash, int Flies);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true,
    // Comments document every value; an unknown field is a typo and is reported.
    ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Balance))]
[JsonSerializable(typeof(Combat))]
[JsonSerializable(typeof(Drops))]
[JsonSerializable(typeof(WorldConfig))]
[JsonSerializable(typeof(Cards))]
[JsonSerializable(typeof(LuckChance[]))]
[JsonSerializable(typeof(Pilot))]
[JsonSerializable(typeof(Economy))]
[JsonSerializable(typeof(StatueDef[]))]
[JsonSerializable(typeof(MonsterDef[]))]
[JsonSerializable(typeof(PowerDef[]))]
[JsonSerializable(typeof(PassiveDef))]
[JsonSerializable(typeof(EnemyDef[]))]
[JsonSerializable(typeof(SkeletonRules))]
[JsonSerializable(typeof(ProtocolDef[]))]
[JsonSerializable(typeof(ModuleDef[]))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(ShopDef[]))]
[JsonSerializable(typeof(MissionDef[]))]
[JsonSerializable(typeof(PetRules))]
[JsonSerializable(typeof(ComicDef[]))]
[JsonSerializable(typeof(CosmeticDef[]))]
[JsonSerializable(typeof(MapDef[]))]
[JsonSerializable(typeof(DifficultyDef[]))]
[JsonSerializable(typeof(BossDef[]))]
[JsonSerializable(typeof(WaveDef[]))]
[JsonSerializable(typeof(UltDef[]))]
[JsonSerializable(typeof(NpcDef[]))]
[JsonSerializable(typeof(DealDef[]))]
[JsonSerializable(typeof(EventDef[]))]
[JsonSerializable(typeof(Survival))]
[JsonSerializable(typeof(Finale))]
[JsonSerializable(typeof(Coop))]
[JsonSerializable(typeof(Network))]
[JsonSerializable(typeof(Controls))]
[JsonSerializable(typeof(VibrationDef[]))]
[JsonSerializable(typeof(Beats))]
[JsonSerializable(typeof(Graphics))]
[JsonSerializable(typeof(ViewRules))]
[JsonSerializable(typeof(ToolsDef))]
[JsonSerializable(typeof(AccountDef))]
[JsonSerializable(typeof(QualityDef[]))]
[JsonSerializable(typeof(ThemeDef[]))]
[JsonSerializable(typeof(StartDef[]))]
[JsonSerializable(typeof(BuildRules))]
[JsonSerializable(typeof(AudioDef))]
[JsonSerializable(typeof(SoundDef[]))]
internal sealed partial class ContentJson : JsonSerializerContext;

/// <summary>Everything read from content/*.json, checked once at start-up.</summary>
public sealed class Content
{
    public static readonly string[] Behaviors =
        ["arc", "chain", "orbit", "homing", "zone", "beam", "boomerang", "saw", "nova", "trail", "rain", "vortex", "mines", "virus", "drone", "compress", "cleave"];
    public static readonly string[] BossAttacks = ["ring", "charge", "strikes", "summon", "spiral", "cross", "cone", "slam", "halo", "petals", "square", "plus", "spears", "fan", "rain"];
    /// <summary>How a horde arrives: packed together, from all around, or from two opposite sides.</summary>
    public static readonly string[] WaveShapes = ["clump", "ring", "sides", "circle"];
    public static readonly string[] ElementNames = ["none", "fire", "water", "earth", "air"];
    /// <summary>How the bosses of a map come in: from the sky, from under the ground, or in the dark.</summary>
    public static readonly string[] Entrances = ["fall", "dig", "dark"];
    public static readonly string[] UltKinds = ["meteor", "storm", "blizzard", "singularity", "swarm", "guillotine"];
    public static readonly string[] Objectives = ["charge", "collect", "hunt"];
    public static readonly string[] EventLooks = ["storm", "stars", "judgement", "gods", "debris", "gravity"];
    public static readonly string[] MissionTypes = ["kills", "level", "win", "winMonster", "winMap"];
    public static readonly string[] EnemyBehaviors = ["chase", "explode", "split", "shoot", "popup", "charger", "thief", "rage", "zombie", "skeleton", "boss", "captain"];

    public required Balance Balance { get; init; }
    public required Combat Combat { get; init; }
    public required Drops Drops { get; init; }
    public required WorldConfig World { get; init; }
    public required Cards Cards { get; init; }
    public required Pilot Autopilot { get; init; }
    public required Economy Economy { get; init; }
    public required StatueDef[] Statues { get; init; }
    public required MonsterDef[] Monsters { get; init; }
    public required PowerDef[] Powers { get; init; }
    public required EnemyDef[] Enemies { get; init; }
    public required SkeletonRules Skeletons { get; init; }
    public required ProtocolDef[] Protocols { get; init; }
    public required ModuleDef[] Modules { get; init; }
    public required ComicDef[] Comics { get; init; }
    public required CosmeticDef[] Cosmetics { get; init; }
    public required PetRules Pets { get; init; }
    public static readonly string[] CosmeticTypes = ["color", "hat", "effect", "look", "pet"];
    public required Dictionary<string, string> Strings { get; init; }
    public required ShopDef[] Shop { get; init; }
    public required MissionDef[] Missions { get; init; }
    public required Survival Survival { get; init; }
    public required Finale Finale { get; init; }
    public required MapDef[] Maps { get; init; }
    public required DifficultyDef[] Difficulties { get; init; }
    public required BossDef[] Bosses { get; init; }
    public required UltDef[] Ults { get; init; }
    public required NpcDef[] Npcs { get; init; }
    public required DealDef[] Deals { get; init; }
    public required WaveDef[] Waves { get; init; }
    public required EventDef[] Events { get; init; }
    public required Coop Coop { get; init; }
    public required Network Network { get; init; }
    public required Controls Controls { get; init; }
    public required VibrationDef[] Vibrations { get; init; }
    /// <summary>The low beats of the tune of each map, in the order of the maps.</summary>
    public required Beats[] Beats { get; init; }
    public VibrationDef Vibration(string id) => Vibrations.First(v => v.Id == id);
    public required Graphics Graphics { get; init; }
    public required ViewRules View { get; init; }
    public required ToolsDef Tools { get; init; }
    public required AccountDef Account { get; init; }
    public required QualityDef[] Quality { get; init; }
    public required ThemeDef[] Themes { get; init; }
    public required StartDef[] Starts { get; init; }
    public required BuildRules Builds { get; init; }
    public required AudioDef Audio { get; init; }
    public required SoundDef[] Sounds { get; init; }

    public SoundDef Sound(string id)
    {
        foreach (SoundDef s in Sounds) if (s.Id == id) return s;
        throw new InvalidDataException($"content/sounds.json: missing sound '{id}'");
    }

    public string Text(string key) => Strings.TryGetValue(key, out string? value)
        ? value : throw new InvalidDataException($"content/strings.json: missing field '{key}'");

    public string Text(string key, object argument) => Text(key).Replace("{0}", argument.ToString());

    public BossDef? BossOf(EnemyDef enemy) => Array.Find(Bosses, b => b.Id == enemy.Id);

    public int EnemyIndex(string id) => Array.FindIndex(Enemies, e => e.Id == id);

    /// <summary>The files that make up the content, all inside one folder.</summary>
    public static readonly string[] Files =
    [
        "balance.json", "combat.json", "drops.json", "world.json", "cards.json", "autopilot.json", "economy.json", "statue.json",
        "maps.json", "difficulties.json", "bosses.json", "ults.json", "monsters.json", "powers.json", "enemies.json", "skeletons.json", "protocols.json", "modules.json", "shop.json", "missions.json", "strings.json",
        "builds.json", "account.json", "comics.json", "cosmetics.json", "pets.json", "npcs.json", "deals.json", "events.json", "waves.json", "survival.json", "finale.json", "graphics.json", "view.json", "tools.json", "quality.json", "themes.json", "starts.json", "audio.json", "sounds.json", "coop.json", "network.json", "controls.json", "vibration.json",
        "beats_cabos.json", "beats_deserto.json", "beats_nucleo.json",
    ];

    public static Content Load(string directory) => Load(file => File.ReadAllText(Path.Combine(directory, file)));

    public static Content Load(Func<string, string> read)
    {
        T Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        {
            try
            {
                return JsonSerializer.Deserialize(read(file), type)
                    ?? throw new InvalidDataException($"{file}: file is empty");
            }
            catch (JsonException error) { throw new InvalidDataException($"{file}: {error.Message}", error); }
        }

        var content = new Content
        {
            Balance = Read("balance.json", ContentJson.Default.Balance),
            Combat = Read("combat.json", ContentJson.Default.Combat),
            Drops = Read("drops.json", ContentJson.Default.Drops),
            World = Read("world.json", ContentJson.Default.WorldConfig),
            Cards = Read("cards.json", ContentJson.Default.Cards),
            Autopilot = Read("autopilot.json", ContentJson.Default.Pilot),
            Economy = Read("economy.json", ContentJson.Default.Economy),
            Statues = Read("statue.json", ContentJson.Default.StatueDefArray),
            Monsters = Read("monsters.json", ContentJson.Default.MonsterDefArray),
            Powers = Read("powers.json", ContentJson.Default.PowerDefArray),
            Enemies = Read("enemies.json", ContentJson.Default.EnemyDefArray),
            Skeletons = Read("skeletons.json", ContentJson.Default.SkeletonRules),
            Protocols = Read("protocols.json", ContentJson.Default.ProtocolDefArray),
            Modules = Read("modules.json", ContentJson.Default.ModuleDefArray),
            Strings = Read("strings.json", ContentJson.Default.DictionaryStringString),
            Shop = Read("shop.json", ContentJson.Default.ShopDefArray),
            Missions = Read("missions.json", ContentJson.Default.MissionDefArray),
            Maps = Read("maps.json", ContentJson.Default.MapDefArray),
            Difficulties = Read("difficulties.json", ContentJson.Default.DifficultyDefArray),
            Bosses = Read("bosses.json", ContentJson.Default.BossDefArray),
            Ults = Read("ults.json", ContentJson.Default.UltDefArray),
            Npcs = Read("npcs.json", ContentJson.Default.NpcDefArray),
            Deals = Read("deals.json", ContentJson.Default.DealDefArray),
            Events = Read("events.json", ContentJson.Default.EventDefArray),
            Survival = Read("survival.json", ContentJson.Default.Survival),
            Finale = Read("finale.json", ContentJson.Default.Finale),
            Waves = Read("waves.json", ContentJson.Default.WaveDefArray),
            Coop = Read("coop.json", ContentJson.Default.Coop),
            Network = Read("network.json", ContentJson.Default.Network),
            Controls = Read("controls.json", ContentJson.Default.Controls),
            Vibrations = Read("vibration.json", ContentJson.Default.VibrationDefArray),
            Beats = [.. Files.Where(f => f.StartsWith("beats_", StringComparison.Ordinal)).Select(f => Read(f, ContentJson.Default.Beats))],
            Graphics = Read("graphics.json", ContentJson.Default.Graphics),
            View = Read("view.json", ContentJson.Default.ViewRules),
            Tools = Read("tools.json", ContentJson.Default.ToolsDef),
            Account = Read("account.json", ContentJson.Default.AccountDef),
            Comics = Read("comics.json", ContentJson.Default.ComicDefArray),
            Cosmetics = Read("cosmetics.json", ContentJson.Default.CosmeticDefArray),
            Pets = Read("pets.json", ContentJson.Default.PetRules),
            Quality = Read("quality.json", ContentJson.Default.QualityDefArray),
            Themes = Read("themes.json", ContentJson.Default.ThemeDefArray),
            Starts = Read("starts.json", ContentJson.Default.StartDefArray),
            Builds = Read("builds.json", ContentJson.Default.BuildRules),
            Audio = Read("audio.json", ContentJson.Default.AudioDef),
            Sounds = Read("sounds.json", ContentJson.Default.SoundDefArray),
        };
        content.Validate();
        return content;
    }

    private void Validate()
    {
        static void Check(bool ok, string where)
        {
            if (!ok) throw new InvalidDataException($"invalid content: {where}");
        }
        static void Stat(string? stat, string where) => Check(stat is null || Stats.Exists(stat), $"{where}: unknown stat '{stat}'");

        Check(Balance.CommonSize is >= 0.3f and <= 3 && Balance.EliteSize is >= 0.3f and <= 3, "balance.json: commonSize/eliteSize must be from 0.3 to 3");
        Graphics g = Graphics;
        Check(g.CameraWidth is >= 60 and <= 400 && g.CameraWideHeight is >= 60 and <= 400 && g.CameraWideMax is >= 100 and <= 600 && g.CameraPitch is >= 20 and <= 89 && g.CameraFov is >= 5 and <= 100,
            "graphics.json: camera values");
        Check(g.ChaseDistance is >= 30 and <= 300 && g.ChaseDistanceTall is >= 30 and <= 300 && g.ChaseHeight is >= 0 and <= 80 && g.ChasePitchMin is >= 2 and <= 85 && g.ChasePitchMax is >= 2 and <= 85
            && g.ChasePitch >= g.ChasePitchMin && g.ChasePitch <= g.ChasePitchMax && g.FovMin >= 20 && g.FovMax is <= 140 && g.FovMin < g.FovMax && g.FovStep > 0
            && g.FovWide >= g.FovMin && g.FovWide <= g.FovMax && g.FovUltra >= g.FovMin && g.FovUltra <= g.FovMax && g.FovTall >= g.FovMin && g.FovTall <= g.FovMax
            && g.ZoomMin is >= 40 and <= 100 && g.ZoomMax is >= 100 and <= 400 && g.ZoomStep > 0
            && g.FirstFov is >= 40 and <= 140 && g.FirstPitchMin > -89 && g.FirstPitchMax < 89 && g.FirstPitch >= g.FirstPitchMin && g.FirstPitch <= g.FirstPitchMax
            && g.ChaseFollow >= 0 && g.ChaseMouseDelay is >= 0 and <= 1, "graphics.json: chase camera out of range");
        Check(g.FallSeconds is 0 or (>= 1 and <= 20) && g.FallGray is >= 0 and <= 20 && g.FallZoom is >= 0.2f and <= 2 && g.FallSkip >= 0 && g.FeastBoss is >= 0 and <= 10 && g.FeastZoom is >= 0.2f and <= 2 && g.FeastRays is >= 0 and <= 1 && g.FeastConfetti is >= 0 and <= 400
            && g.PortalSize is >= 0.3f and <= 4 && g.BalloonWidth is >= 30 and <= 300 && g.PauseText is >= 0.3f and <= 1 && g.TrailOpacity is >= 0 and <= 1 && g.TrailWidth is >= 0 and <= 30
            && g.TrailStart >= 0 && g.TrailReach is >= 20 and <= 1000 && g.TrailFar is >= 0 and <= 1 && g.TrailNearAt >= 0 && g.TrailFarAt > g.TrailNearAt && g.TrailSpeed is >= 0 and <= 500 && g.TrailGap is >= 20 and <= 1000, "graphics.json: fall values");
        Check(g.RevealMin is >= 0 and <= 10 && g.RevealMax >= g.RevealMin && g.RevealMax <= 10 && g.RevealHold is >= 0.05f and <= 0.9f && g.RevealTap >= 0 && g.RevealSpeed is >= 1 and <= 100 && g.RevealRays is >= 0 and <= 1 && g.RevealDim is >= 0 and <= 1, "graphics.json: reveal values");
        Check(g.TouchPixels is 0 or (>= 360 and <= 4320), "graphics.json: touchPixels must be 0 or from 360 to 4320");
        Check(g.TrialRoom is >= 0.2f and <= 1 && g.TrialLate is >= 0 and <= 0.5f && g.TrialSeconds is >= 0.3f and <= 10 && g.TrialConfirm is >= 0.3f and <= 30
            && g.TrialFps is >= 15 and <= 240 && g.TrialLow is >= 33 and <= 200 && g.TrialLowTouch is >= 33 and <= 200 && g.TrialTopTouch >= g.TrialLowTouch && g.TrialTopTouch <= 200 && g.TrialTopDesk >= g.TrialLow && g.TrialTopDesk <= 200 && g.TrialLevelTouch is >= 1 and <= 10 && g.TrialSightMap >= 1 && g.TrialSightMap <= Maps.Length && g.TrialTimes is >= 1 and <= 10 && g.TrialMost is >= 5 and <= 300 && g.TrialEnemies is >= 0 and <= 1000 && g.TrialPowers is >= 1 and <= 20 && g.TrialMap >= 1 && g.TrialMap <= Maps.Length, "graphics.json: trial values");
        Check(g.ComicFill is >= 0 and <= 10, "graphics.json: comicFill must be from 0 to 10");
        Check(g.LightEdge is >= -1 and <= 1 && g.OutlineWidth is >= 0 and <= 6 && g.OutlineDepth > 0 && g.FogEnd > g.FogStart
            && g.BlendSeconds > 0 && g.SpawnFade > 0, "graphics.json: light values");
        Check(g.BossBarWide is >= 0.2f and <= 1 && g.BossBarTall is >= 0.3f and <= 1 && g.BossBarHeight is >= 9 and <= 24 && g.BossMiniWide is >= 24 and <= 200 && g.BossMiniHeight is >= 3 and <= 16
            && g.BossBarLow is >= 0 and <= 200 && g.BossBarThumbs is >= 0 and <= 300 && g.BossBarOpacity is >= 0 and <= 1, "graphics.json: boss bar values");
        Check(g.AirAmount is >= 0 and <= 1 && g.AirOpacity is >= 0 and <= 1 && g.AirSize is >= 0.1f and <= 3, "graphics.json: air values");
        Check(g.Threads is >= 0 and <= 8 && g.ThreadsMinPoses is >= 0 and <= 100000 && g.ThreadsMinEnemies is >= 0 and <= 100000, "graphics.json: threads values");
        Check(g.SplitDistance is >= 0.5f and <= 2.5f && g.SplitFov is >= 30 and <= 110 && g.SplitDivider is >= 0 and <= 8 && g.SplitScale is >= 33 and <= 200, "graphics.json: split screen values");
        ToolsDef tools = Tools;
        Check(tools.Speeds.Length > 0 && tools.Speeds[0] == 1 && tools.Speeds.All(s => s is >= 1 and <= 200) && tools.Speeds.Zip(tools.Speeds.Skip(1)).All(pair => pair.First < pair.Second),
            "tools.json: speeds must start at 1 and only go up (1 to 200)");
        Check(tools.SkipMinutes is >= 1 and <= 60 && tools.SkipSpeed is >= 1 and <= 200 && tools.SkipFps is >= 5 and <= 60,
            "tools.json: skipMinutes (1 to 60), skipSpeed (1 to 200) and skipFps (5 to 60)");
        Check(View.Levels.Select(l => l.Id).SequenceEqual(["low", "normal", "high", "ultra", "max"]), "view.json: the levels are low, normal, high, ultra and max, in this order");
        foreach (ViewLevel l in View.Levels)
            Check(l.Name != "" && l.Sight is 0 or (>= 100 and <= 1500) && l.FogStart >= 0 && (l.FogEnd == 0 ? l.Sight == 0 : l.FogEnd > l.FogStart && (l.Sight == 0 || l.FogEnd <= l.Sight))
                && l.Full >= 0 && (l.Full == 0 || l.Simple >= l.Full) && l.Ground is 0 or >= 60 && l.Rows is >= 0 and <= 20, $"view.json: {l.Id}");
        Check(View.Swap is >= 0 and <= 200 && View.Labels >= 0 && View.Lights >= 0 && View.InkEnd >= 100 && View.RiseSeconds is >= 0 and <= 5
            && View.RimInside is >= 0 and <= 400 && View.RimOutside is >= 0 and <= 300 && View.RimGrow is >= 0 and <= 1 && View.RimInside + View.RimOutside > 0 && View.RimNear >= 0 && View.RimFar > View.RimNear, "view.json: values");
        Check(Quality.Length > 0, "quality.json: no levels");
        foreach (QualityDef q in Quality)
            Check(q.Sight >= 1 && q.Sight <= View.Levels.Length && q.Shadows is >= 512 and <= 4096 && q.Lights is >= 0 and <= 6
                && q.Particles is >= 0 and <= 4000 && q.Details is >= 0 and <= 2, $"quality.json: {q.Id}");
        foreach (MapDef m in Maps) Check(Themes.Any(t => t.Id == m.Id), $"themes.json: no colours for map {m.Id}");
        foreach (ThemeDef t in Themes) foreach (string colour in (string[])[t.Sun, t.Sky, t.Ground, t.Fog, t.Motes, t.SkyTop, t.Patch, t.Path, t.Panel, t.Border, t.NightSun, t.NightSky, t.NightGround, t.NightShade, t.NightFog, t.NightSkyTop]) ThemeDef.Color(colour);
        foreach (MonsterDef m in Monsters) Check(Starts.Any(s => s.Id == m.Id), $"starts.json: no first screen for {m.Id}");
        foreach (MonsterDef m in Monsters)
            Check(Builds.Suggested.TryGetValue(m.Id, out string? build) && Game.Core.Builds.Find(this, build) is not null, $"builds.json suggested: no build for {m.Id}");
        foreach (BuildDef b in Builds.Builds) foreach (string stat in b.Stats.Keys)
            Check(Stats.Exists(stat) || PowerDef.Own.Contains(stat), $"builds.json {b.Id}: unknown attribute '{stat}'");
        foreach (StartDef s in Starts) Check(StartDef.Powers.Contains(s.Power), $"starts.json {s.Id}: unknown power '{s.Power}'");
        foreach (StartDef s in Starts) foreach (string colour in (string[])[s.Rays, s.Light, s.Lamp, s.LogoTop, s.LogoBottom, s.LogoSide, s.Panel, s.Border]) ThemeDef.Color(colour);
        foreach (ThemeDef t in Themes) Check(ThemeDef.Airs.Contains(t.Air), $"themes.json {t.Id}: unknown air '{t.Air}'");

        Check(Audio.Music is >= 0 and <= 1 && Audio.Sounds is >= 0 and <= 1 && Audio.Low is >= 0 and <= 1 && Audio.Fade >= 0, "audio.json: values from 0 to 1");
        foreach (SoundDef s in Sounds) Check(s.Volume is >= 0 and <= 1 && s.Pitch is >= 0 and <= 12 && s.Gap >= 0, $"sounds.json {s.Id}: volume/pitch/gap");
        foreach (string id in SoundDef.Used.Concat(UltKinds.Select(k => "ult_" + k)).Concat(Maps.Select(m => "music_" + m.Id)))
            Check(Sounds.Any(s => s.Id == id), $"sounds.json: missing '{id}'");

        Check(Coop.DecisionSeconds > 0 && Coop.IdleDecisionSeconds >= 0 && Coop.ReviveSeconds > 0 && Coop.ReviveRadius > 0
            && Coop.ReviveHealth is > 0 and <= 1 && Coop.TowersPerPlayer is >= 0 and <= 1 && Coop.XpPerPlayer >= 0
            && Coop.DecisionSafetySeconds is >= 0 and <= 10 && Coop.TeamMaxDistance >= 0 && Coop.TeamSpawnClear >= 0
            && Coop.JoinHoldSeconds is >= 0.1f and <= 5 && Coop.SlotChoices.Length > 0 && Coop.SlotChoices.All(n => n >= Math.Max(Balance.PowerSlots, Balance.ProtocolSlots) && n <= 8),
            "coop.json: values");
        Check(Network.BufferSteps is >= 0 and <= 30 && Network.AwaySeconds > 0 && Network.LostSeconds > Network.AwaySeconds && Network.ConnectSeconds > Network.RelayAfterSeconds && Network.RelayAfterSeconds >= 0,
            "network.json: times");
        Check(Network.HostRateDirect is >= 1 and <= 120 && Network.HostRateRelay is >= 1 and <= 120 && Network.GuestRateDirect is >= 1 and <= 120 && Network.GuestRateRelay is >= 1 and <= 120,
            "network.json: send rates from 1 to 120 packets per second");
        Check(Network.TurnEndpoint == "" || Network.TurnEndpoint.StartsWith("https://") || Network.TurnEndpoint.StartsWith("http://") || Network.TurnEndpoint.StartsWith("/"),
            "network.json: turnEndpoint is empty, a path or a URL");
        Controls h = Controls;
        // A tap may move up to 6 pixels, so a slide starts there.
        Check(h.SlideStart is >= 6 and <= 40 && h.HoldSeconds is >= 0 and <= 1 && h.SlideLeash >= h.SlideStart && h.SlideLeash <= 80 
            && h.DoubleTapSeconds is >= 0 and <= 1 && h.WallSeconds >= 0 && h.WallRollMin >= 0 && h.UltHealth is >= 0 and <= 1 && h.UltClose > 0
            && h.UltCrowd is > 0 and <= 128 && h.UltCloseRange >= 0 && h.UltCrowdRange >= h.UltCloseRange, "controls.json: values");
        Check(h.HoldForUlt is > 0.05f and <= 2 && h.PadEcho is >= 0 and <= 2 && h.PadTurn > 0 && h.PadDeadZone is >= 0 and <= 0.6f && h.PadRepeatFirst > 0 && h.PadRepeat > 0.02f && h.CornerIconOpacity is >= 0 and <= 1 && h.CornerIconSize is >= 6 and <= 48 && h.CornerIconGap is >= 0 and <= 40
            && h.VibrateNormal is >= 0 and <= 1 && h.VibrateLow is >= 0 and <= 1 && h.VibrateVeryLow is >= 0 and <= 1 && h.VibratePhoneMin is >= 0 and <= 0.2f && h.VibrateLowLife is >= 0 and <= 1, "controls.json: values");
        Check(VibrationDef.Used.Concat(VibrationDef.Behind).All(id => Vibrations.Count(v => v.Id == id) == 1), "vibration.json: ids");
        Check(Vibrations.All(v => v.Seconds.Length is > 0 and <= 4 && v.Heavy.Length == v.Seconds.Length && v.Light.Length == v.Seconds.Length && v.Rest is >= 0 and <= 1 && v.Gap >= 0
            && v.Seconds.All(x => x is > 0 and <= 1) && v.Heavy.Concat(v.Light).All(x => x is >= 0 and <= 1)), "vibration.json: values");

        Check(Beats.Length == Maps.Length && Maps.All(m => Files.Contains($"beats_{m.Id}.json")) && Beats.All(b => b.Bpm is >= 20 and <= 300 && b.Bars > 0
            && b.Parts.All(p => p.Bar >= 0 && p.Bars > 0 && p.Bar + p.Bars <= b.Bars && p.Pattern.Length > 0 && p.Pattern.Length % 16 == 0)), "beats_*.json: one for each map, bpm 20 to 300, parts inside the bars, patterns of 16 letters");
        foreach (PowerDef p in Powers)
        {
            Check(Behaviors.Contains(p.Behavior), $"powers.json {p.Id}: behavior");
            Check(p.Cooldown > 0, $"powers.json {p.Id}: cooldown");
            Check(p.Upgrades.Count == 2 && p.Upgrades.Keys.All(PowerDef.Own.Contains), $"powers.json {p.Id}: upgrades must be 2 of {string.Join(", ", PowerDef.Own)}");
            Check(p.UpgradeRank.Length == 2 && p.UpgradeRank.Distinct().Count() == 2 && p.UpgradeRank.All(p.Upgrades.ContainsKey), $"powers.json {p.Id}: upgradeRank must name both upgrades in synergy order");
        }
        foreach (MonsterDef m in Monsters)
        {
            Check(Powers.Any(p => p.Id == m.Power), $"monsters.json {m.Id}: power");
            Check(m.Branches.Length == 4, $"monsters.json {m.Id}: branches must have 4 entries");
            Check(m.PoseSeconds >= 0 && m.CoinSeconds >= 0, $"monsters.json {m.Id}: poseSeconds/coinSeconds");
            Check(m.Passive.Name != "" && m.Passive.Text != "" && m.Passive.Effect != "", $"monsters.json {m.Id}: passive name/text/effect");
            Check(m.Passive.Effect is "crit_fire" or "speed_to_damage" or "freeze" or "double_attack" or "kill_cooldown" or "pose_coin", $"monsters.json {m.Id}: passive effect");
            Check(m.Passive.Trigger is "onHit" or "onAttack" or "onKill" or "onHurt" or "periodic", $"monsters.json {m.Id}: passive trigger");
            if (m.Passive.Effect is "speed_to_damage") Check(m.Passive.SpeedToDamage > 0, $"monsters.json {m.Id}: speedToDamage");
            if (m.Passive.Effect is "pose_coin") Check(m.Passive.PoseSeconds >= 0 && m.Passive.CoinSeconds >= 0, $"monsters.json {m.Id}: pose/coin");
            Stat(m.PassiveStat, $"monsters.json {m.Id}");
            Check(m.PassivePerLevel2 >= 0 && (m.PassiveStat2 == "" ? m.PassivePerLevel2 == 0 : m.PassivePerLevel2 > 0)
                && m.PassiveCap >= 0 && m.PassiveCap2 >= 0 && (m.PassiveCap == 0 || m.PassiveCap >= m.PassivePerLevel)
                && (m.PassiveCap2 == 0 || m.PassiveCap2 >= m.PassivePerLevel2), $"monsters.json {m.Id}: passiveStat2/passivePerLevel2/passiveCap");
            if (m.PassiveStat2 != "") Stat(m.PassiveStat2, $"monsters.json {m.Id}");
            foreach (Branch b in m.Branches) { Stat(b.Stat, $"monsters.json {m.Id}"); Stat(b.Stat2, $"monsters.json {m.Id}"); }
        }
        foreach (EnemyDef e in Enemies)
        {
            Check(EnemyBehaviors.Contains(e.Behavior), $"enemies.json {e.Id}: behavior");
            Check(e.Hp > 0 && e.Radius > 0, $"enemies.json {e.Id}: hp/radius");
        }
        SkeletonRules k = Skeletons;
        static bool Share(float v) => v is >= 0 and <= 1;
        static bool Weights(params int[] all) => all.All(w => w >= 0) && all.Sum() > 0;
        Check(Weights(k.TwoLegsWeight, k.OneLegWeight, k.CrawlerWeight) && Weights(k.TwoArmsWeight, k.OneArmWeight, k.NoArmsWeight), "skeletons.json: leg/arm weights must be 0 or more, and not all 0");
        Check(k.OneLegSpeed is > 0 and <= 3 && k.CrawlerSpeed is > 0 and <= 3, "skeletons.json: oneLegSpeed/crawlerSpeed must be above 0, up to 3");
        Check(Share(k.HeadlessChance) && Share(k.ArmorChance) && Share(k.HelmetChance) && Share(k.VestChance) && Share(k.PantsChance) && Share(k.BootsChance), "skeletons.json: chances go from 0 to 1");
        Check(k.HelmetHp >= 0 && k.VestHp >= 0 && k.PantsHp >= 0 && k.BootsHp >= 0, "skeletons.json: the extra life of a piece cannot be negative");
        Check(k.LevelFrom.Length == 3 && k.LevelWeights.Length == 3 && k.LevelHp.Length == 3 && Weights(k.LevelWeights) && k.LevelHp.All(v => v >= 0), "skeletons.json: levelFrom, levelWeights and levelHp need 3 entries");
        Check(k.SizeWeights.Length == 3 && k.SizeScale.Length == 3 && k.SizeHp.Length == 3 && Weights(k.SizeWeights) && k.SizeScale.All(v => v is >= 0.3f and <= 3) && k.SizeHp.All(v => v > 0),
            "skeletons.json: sizeWeights, sizeScale (0.3 to 3) and sizeHp need 3 entries");
        foreach (ProtocolDef p in Protocols)
        {
            if (p.Stat != "random") Stat(p.Stat, $"protocols.json {p.Id}");
            Check(p.Weight > 0, $"protocols.json {p.Id}: weight must be above 0");
        }
        string[] kinds = ["stat", "chance", "proc", "conditional", "aura", "passive"];
        string[] triggers = ["", "onHit", "onKill", "onHurt", "onRoll", "onPickup", "onChest", "periodic", "onDraft", "onLevelUp", "onAttack"];
        string[] stacks = ["linear", "hyperbolic", "unique"];
        foreach (ModuleDef m in Modules)
        {
            Stat(m.Stat, $"modules.json {m.Id}");
            Stat(m.Stat2, $"modules.json {m.Id}");
            Check(m.Rarity is >= 0 and <= 3, $"modules.json {m.Id}: rarity");
            Check(kinds.Contains(m.Kind), $"modules.json {m.Id}: kind");
            Check(triggers.Contains(m.Trigger), $"modules.json {m.Id}: trigger");
            Check(stacks.Contains(m.Stack), $"modules.json {m.Id}: stack");
            Check(m.Kind == "stat" || m.Effect != "" || m.Stat != "", $"modules.json {m.Id}: effect");
            Check(m.Value >= 0 || m.Kind == "stat", $"modules.json {m.Id}: only a stat penalty may be negative");
            Check(m.Kind != "conditional" || (m.Condition != "" && m.Effect == "damage"), $"modules.json {m.Id}: conditional needs condition and damage effect");
            Check(m.Condition is "" or "elite", $"modules.json {m.Id}: condition");
            if (m.Stack == "hyperbolic") Check(Stats.Exists(m.Effect != "" ? m.Effect : m.Stat), $"modules.json {m.Id}: hyperbolic effect");
            if (m.Kind == "proc") Check(m.Trigger != "" && ItemRules.TriggerMatches(m.Effect, m.Trigger), $"modules.json {m.Id}: proc trigger does not match effect");
            if (m.Effect == "damagePerLevel") Check(m.Kind == "passive" && m.Stat == "damage" && m.Value > 0 && m.Trigger == "onLevelUp", $"modules.json {m.Id}: damagePerLevel needs passive/onLevelUp/damage/value above 0");
        }
        Check(Balance.ZipPrices.Length > 0, "balance.json: zipPrices");
        Check(Balance.MaxPowerLevel >= 1 && Balance.MaxProtocolLevel >= 1, "balance.json: maxPowerLevel and maxProtocolLevel must be at least 1");
        Check(Balance.MaxLevel >= 2 && Balance.XpPerLevel.Length == Balance.MaxLevel, "balance.json: xpPerLevel needs one entry for each level up to maxLevel");
        Check(Balance.XpPerLevel.All(v => v >= 1) && Enumerable.Range(1, Balance.XpPerLevel.Length - 1).All(i => Balance.XpPerLevel[i] >= Balance.XpPerLevel[i - 1]),
            "balance.json: xpPerLevel must be positive and never go down");
        Check(Balance.EvolutionLevels.Length == 2 && Balance.EvolutionLevels[0] >= 1 && Balance.EvolutionLevels[0] < Balance.EvolutionLevels[1] && Balance.EvolutionLevels[1] <= Balance.MaxLevel,
            "balance.json: evolutionLevels needs 2 levels inside the cap, the first before the second");
        Check(Balance.RunSeconds > 0 && Balance.BossGraceSeconds >= 0, "balance.json: runSeconds/bossGraceSeconds");
        Check(Combat.EnemyLane is >= 0 and <= 40 && Combat.EnemySeparation is >= 0 and <= 2 && Combat.EnemySpace is >= 0 and <= 3 && Combat.EnemyLookSteps is >= 1 and <= 60 && Combat.EnemySight is >= 0 and <= 600,
            "combat.json: enemyLane (0 to 40), enemySeparation (0 to 2), enemySpace (0 to 3), enemyLookSteps (1 to 60), enemySight (0 to 600)");
        Check(Balance.CaptainDistance is >= 40 and <= 400 && Balance.ClumpGap is >= 1 and <= 30, "balance.json: captainDistance (40 to 400) and clumpGap (1 to 30)");
        Check(Combat.CaptainFar > 0 && Combat.CaptainFarSpeed > 0 && Combat.SquareWarning > 0 && Combat.SquareReach > 0 && Combat.PlusWarning > 0 && Combat.PlusReach > 0 && Combat.PlusWidth > 0
            && Combat.SpearWarning > 0 && Combat.SpearReach > 0 && Combat.SpearWidth > 0 && Combat.SpearVolleys >= 1 && Combat.SpearFanAngle is >= 0 and <= 90, "combat.json: attacks of the captains");
        Check(Balance.RollSeconds > 0 && Balance.RollDistance >= 0 && Balance.RollWallPixels is >= 0 and <= 64, "balance.json: roll values");
        Check(Balance.UltLevels.Length >= 1, "balance.json: ultLevels");
        Check(Balance.SpawnMaxDistance >= Balance.SpawnMinDistance, "balance.json: spawn distances");
        Check(Balance.HpPerLevel >= 0 && Balance.NormalHp > 0 && Balance.HpPerMinute >= 0, "balance.json: hpPerLevel/normalHp/hpPerMinute");
        Check(Combat.CritMultipliers.Length >= 1, "combat.json: critMultipliers");
        Check(Combat.ArmorMax > 0 && Combat.ArmorMax < 1, "combat.json: armorMax must be above 0 and below 1");
        Check(Combat.RangeScale > 0 && Combat.RangeScale <= 1 && Combat.AreaRangeScale is >= 0 and <= 1, "combat.json: rangeScale (0 to 1) and areaRangeScale (0 to 1)");
        Check(Combat.ChainJumpRange > 0 && Combat.ChainReach >= Combat.ChainJumpRange, "combat.json: chainJumpRange/chainReach");
        Check(Cards.RangeUpgradeScale > 0 && Cards.RangeUpgradeScale <= 1, "cards.json: rangeUpgradeScale must be above 0 and at most 1");
        Check(Combat.BossEntranceSafe >= 0 && Combat.BossEntranceRoar >= 0 && Combat.BossEntranceGap >= 0 && Combat.BossEntranceFlee >= 0, "combat.json: bossEntrance*");
        Check(Combat.BossRingShots >= 0 && Combat.ZoneTick > 0, "combat.json: bossRingShots/zoneTick");
        Check(Combat.BossRest >= 0 && Combat.BossChargeWarning > 0 && Combat.BossChargeNotice >= 0 && Combat.BossChargeWalk > 0 && Combat.BossConeWarning > 0 && Combat.BossSlamWarning > 0 && Combat.BossHaloWarning > 0 && Combat.BossPetalWarning > 0
            && Combat.BossConeReach > 0 && Combat.BossConeAngle is > 0 and < 360 && Combat.BossEnragedCones >= 1 && Combat.BossSlamReach > 0
            && Combat.BossHaloInner >= 0 && Combat.BossHaloReach > Combat.BossHaloInner && Combat.BossPetalReach > 0 && Combat.BossPetals is >= 1 and <= 12
            && Combat.BossPetalAngle > 0 && Combat.BossPetalAngle * Combat.BossPetals < 360 && Combat.BossPetalVolleys >= 1, "combat.json: marked attacks of the bosses");
        Check(Cards.RarityScale.Length == 5 && Cards.RarityScale.All(v => v > 0), "cards.json: rarityScale needs 5 positive entries");
        Check(Cards.LuckTable.Length >= 2 && Cards.LuckTable[0].Luck == 0 && Cards.LuckTable.Zip(Cards.LuckTable.Skip(1)).All(p => p.First.Luck < p.Second.Luck)
            && Cards.LuckTable.All(l => l.Common >= 0 && l.Rare >= 0 && l.Epic >= 0 && l.Legendary >= 0 && MathF.Abs(l.Common + l.Rare + l.Epic + l.Legendary - 1) < 0.001f),
            "cards.json: luckTable needs increasing luck points with chances summing to 1");
        Check(Cards.UpgradeMin > 0, "cards.json: upgradeMin must be above 0");
        Check(Cards.UpgradeQuantityMax >= 1, "cards.json: upgradeQuantityMax");
        Check(Cards.NewPowerRarity is >= 0 and <= 4 && Cards.EvolutionRarity is >= 0 and <= 4, "cards.json: newPowerRarity and evolutionRarity from 0 to 4");
        Check(Drops.ChestOptions is >= 1 and <= 6 && Drops.ChestReach >= 4 && Drops.BossChestWait >= 0, "drops.json: chest values");
        Check(Autopilot.Fear.Length == 3 && Autopilot.StatueMinHealth.Length == 3 && Autopilot.PortalTime.Length == 3,
            "autopilot.json: fear, statueMinHealth and portalTime need 3 entries");
        Check(Economy is { LossMinutesPerGold: > 0, KillsPerGold: > 0, LevelsPerGold: > 0, MaxRunGold: >= 0 }, "economy.json: gold values");
        foreach (MapDef m in Maps)
        {
            Check(new[] { m.CableRuns, m.ShockPatches, m.SandPatches }.All(n => n is >= 0 and <= 1000), $"maps.json {m.Id}: cableRuns, shockPatches and sandPatches from 0 to 1000");
            Check(m.WallMin >= 1 && m.WallMax >= m.WallMin && m.WallMax <= 30, $"maps.json {m.Id}: wallMin and wallMax from 1 to 30, the first no larger than the second");
            Check(m.ShockSize is >= 1 and <= 20 && m.SandSize is >= 1 and <= 20, $"maps.json {m.Id}: shockSize and sandSize from 1 to 20");
        }
        Check(World.SandSpeed is > 0 and <= 1 && World.SandTick is >= 0 and <= 30 && World.SandSlowSeconds is >= 0 and <= 30 && World.ShockTick is >= 0 and <= 30 && Combat.ShockTileDamage >= 0,
            "world.json: sandSpeed above 0, up to 1; sandTick, sandSlowSeconds and shockTick from 0 to 30");
        Check(World.PortalReach is >= 5 and <= 200, "world.json: portalReach must be 5 to 200");
        Check(World.ClearStartTiles is >= 1 and <= 20, "world.json: clearStartTiles must be 1 to 20");
        Check(new[] { World.StatueSeconds, World.MiningSeconds, World.SyncSeconds, World.DownloadSeconds, World.QuarantineSeconds, World.PirateSeconds }
            .All(s => s is >= 0 and <= 60), "world.json: a tower charges in 0 to 60 seconds");
        Check(World.QuarantineEnemies > 0 && World.ArenaRadius > 20, "world.json: quarantine");
        Check(Statues.Count(u => u.Stat != "count") >= 3, "statue.json: at least 3 attributes besides count");
        Check(Combat.QuantityMax is >= 0 and <= 20 && Combat.QuantityDamage is >= 0 and <= 5 && Combat.QuantityUlt is >= 0 and <= 5, "combat.json: quantity");
        Check(Combat.NovaEcho > 0 && Combat.CleaveSpinFastest > 0 && Combat.CleaveSpinFastest <= Combat.CleaveSpinSeconds, "combat.json: novaEcho/cleaveSpinFastest");
        Check(Combat.KnockbackPixels is >= 0 and <= 120 && Combat.KnockbackMaxPixels >= Combat.KnockbackPixels && Combat.KnockbackMaxPixels <= 600
            && Combat.KnockbackSpeedFrom > 0 && Combat.KnockbackSeconds > 0 && Combat.KnockbackShove >= 0 && Share(Combat.HitSlow) && Combat.HitSlowSeconds >= 0
            && Combat.HitRecoverSeconds > 0 && Share(Combat.HitSlowBig), "combat.json: knockback/hitSlow");
        foreach (StatueDef u in Statues)
        {
            Stat(u.Stat, "statue.json");
            Check(Strings.ContainsKey("st_" + u.Stat), $"strings.json: st_{u.Stat}");
        }
        foreach (MonsterDef m in Monsters)
            foreach (string stat in m.BaseStats.Keys) Stat(stat, $"monsters.json {m.Id} baseStats");
        Check(Monsters.Length >= 1 && Monsters[0].Unlock == "", "monsters.json: the first monster must be unlocked");
        Check(Maps.Length >= 1, "maps.json: at least one map");
        Check(Difficulties.Length == 3, "difficulties.json: 3 difficulties");
        foreach (MonsterDef m in Monsters)
        {
            Check(m.Unlock == "" || Missions.Any(x => x.Id == m.Unlock), $"monsters.json {m.Id}: unlock");
            Check(Ults.Any(u => u.Id == m.Id), $"ults.json: missing the ult of {m.Id}");
        }
        foreach (string id in Game.Core.Deals.Ids) Check(Deals.Any(d => d.Id == id && d.Price > 0), $"deals.json: missing '{id}', or its price is not above 0");
        Check(Deals.Length == Game.Core.Deals.Ids.Length, "deals.json: an item that the code does not know");
        foreach (int[] range in (int[][])[World.StatueCount, World.MiningCount, World.DownloadCount, World.SyncCount, World.PirateCount, World.QuarantineCount, World.SellerCount, World.NpcCount])
            Check(range is [>= 0 and var least, var most] && most >= least && most <= 12, "world.json: the counts that luck changes need the least and the most, up to 12");
        foreach (UltDef u in Ults)
            Check(UltKinds.Contains(u.Kind) && u.Cooldown > 0 && u.Seconds > 0 && u.Count >= 0 && u.LeapInvulnerable >= 0 && u.LeapInvulnerable <= u.Seconds, $"ults.json {u.Id}: kind/cooldown/seconds/leapInvulnerable");
        foreach (MapDef m in Maps)
        {
            Check(m.Enemies.Length > 0 && m.Enemies.All(id => EnemyIndex(id) >= 0), $"maps.json {m.Id}: enemies");
            Check(m.Enemies.Any(id => Enemies[EnemyIndex(id)] is { From: <= 0, Weight: > 0 }), $"maps.json {m.Id}: one enemy must appear from second 0");
            Check(EnemyIndex(m.Miniboss) >= 0, $"maps.json {m.Id}: miniboss");
            foreach (string boss in (string[])[m.Boss1, m.Boss2])
                Check(EnemyIndex(boss) >= 0 && Enemies[EnemyIndex(boss)].Behavior == "boss" && Bosses.Any(b => b.Id == boss), $"maps.json {m.Id}: boss '{boss}'");
            Check(Objectives.Contains(m.Objective) && m.ObjectiveCount is >= 1 and <= 8, $"maps.json {m.Id}: objective");
            Check(Entrances.Contains(m.Entrance) && m.EntranceSeconds is 0 or (>= 2 and <= 20), $"maps.json {m.Id}: entrance/entranceSeconds (0, or 2 to 20)");
        }
        foreach (NpcDef n in Npcs)
        {
            Check(Maps.Any(m => m.Id == n.Map), $"npcs.json {n.Id}: map");
            Check(n.Offers.Length is >= 1 and <= 3 && n.Offers.All(o => o.Title.Length > 0), $"npcs.json {n.Id}: offers");
            foreach (NpcOffer o in n.Offers)
            {
                Stat(o.Gives, $"npcs.json {n.Id}");
                Stat(o.Takes, $"npcs.json {n.Id}");
                Check(o.Value is > 0 and <= 1 && o.Cost is > 0 and < 1, $"npcs.json {n.Id}: an offer gives and takes, so value and cost are shares above 0");
            }
        }
        foreach (EventDef e in Events)
            Check(Maps.Any(m => m.Id == e.Map) && EventLooks.Contains(e.Look) && e.Seconds > 0 && e.Every >= 0.1f && e.Delay > 0 && e.Strikes is >= 0 and <= 12
                && e.Gifts is >= 0 and <= 20 && e.EnemySpeed >= 0 && e.PlayerSpeed > 0 && e.Radius > 0, $"events.json {e.Id}: map/look/values");
        Survival v = Survival;
        Finale f = Finale;
        Check(f.BossHpBase > 0 && f.BossMomentStart > 0 && f.BossMomentEnd >= f.BossMomentStart && f.BossMomentStep >= 1 && f.BossMomentRampSeconds >= f.BossMomentStep && f.MinibossMomentDivisor > 0 && f.MinibossHpBonus > 0
            && f.SiegeBossHp > 0 && f.SiegeWarningSeconds >= 0
            && f.SiegeDistance is >= 20 and <= 500 && f.TravelFadeSeconds >= 0
            && new[] { f.TravelHp, f.TravelHpEnd, f.TravelDamage, f.TravelDamageEnd, f.TravelBossHp }.All(l => l.Length >= 1 && l.All(x => x > 0)), "finale.json: values");
        Check(v.Kinds >= 1 && v.StepSeconds >= 1 && v.FreezeSeconds >= 0 && v.BossFreezeSeconds >= 0 && v.HpStart > 0 && v.BossHpStart > 0 && v.HpCurve > 0 && v.DamageStart > 0 && v.BossDamageStart > 0 && v.DamageCurve > 0
            && v.SpeedSecondsStart > 0 && v.SpeedSecondsEnd > 0 && v.SpeedSecondsEnd <= v.SpeedSecondsStart
            && v.SpeedStepSeconds >= 1 && v.SpeedRampSeconds >= v.SpeedStepSeconds && v.SpeedRampSeconds <= 3600
            && v.SpawnStart >= 0 && v.SpawnPerMinute >= 0 && v.SpawnMax is >= 0 and <= 60 && v.BlockColumns is >= 1 and <= 12 && v.BlockGap > 0 && Share(v.EliteStart) && v.ElitePerMinute >= 0 && Share(v.EliteMax)
            && v.MinibossMinutes >= 0 && v.MinibossMax is >= 0 and <= 12 && v.MinibossRiseSeconds is >= 0 and <= 5 && v.MinibossRiseDistance is >= 20 and <= 150
            && v.MinibossRiseAngle is >= -180 and <= 180 && v.MinibossRiseSpread is >= 0 and <= 120
            && v.TravelSeconds is >= 0 and <= 60 && v.ArriveSafety is >= 0 and <= 30 && v.CheerSlow is >= 0.05f and <= 2 && v.CheerSafety is >= 0 and <= 30 && Coop.CheerSeconds is >= 1 and <= 120, "survival.json: values");
        foreach (BossDef b in Bosses)
            Check(b.Attacks.Length > 0 && b.Attacks.All(BossAttacks.Contains) && (b.Boxes.Length > 0 || b.Hitbox is >= 1 and <= 40) && b.Tempo > 0 && b.EnrageTempo > 0 && EnemyIndex(b.Summon) >= 0,
                $"bosses.json {b.Id}: hitbox/attacks/tempo/summon");
        foreach (BossDef b in Bosses)
            Check(b.Boxes.Length <= BossDef.MostBoxes && b.Boxes.All(r => r is [>= -80 and <= 80, >= -80 and <= 80, >= 1 and <= 120, >= 1 and <= 120, >= -180 and <= 180]),
                $"bosses.json {b.Id}: boxes (at most {BossDef.MostBoxes}, each with 5 values)");
        foreach (BossDef b in Bosses)
            Check(b.Reach is >= 0.2f and <= 3 && b.Warning is >= 0.5f and <= 4 && b.Elements.All(ElementNames.Contains), $"bosses.json {b.Id}: reach (0.2 to 3), warning (0.5 to 4) or elements");
        foreach (MapDef m in Maps)
            Check(m.MinibossNames is { Length: > 0 } && m.PawnName is { Length: > 0 } && m.PawnColor is [>= 0 and <= 255, >= 0 and <= 255, >= 0 and <= 255], $"maps.json {m.Id}: minibossNames/pawnName/pawnColor");
        bool Captains(string[] ids) => ids.All(id => EnemyIndex(id) >= 0 && Enemies[EnemyIndex(id)].Behavior == "captain");
        foreach (EnemyDef e in Enemies) Check(!e.IsBig || BossOf(e) is not null, $"bosses.json: no attacks for {e.Id}");
        foreach (WaveDef w in Waves)
            Check(Maps.Any(m => m.Id == w.Map) && WaveShapes.Contains(w.Shape) && w.At >= 0 && w.Count is >= 0 and <= 2000 && w.Seconds > 0 && w.Alive >= 0
                && (w.Count == 0 || w.Horde.Length > 0) && w.Horde.All(id => EnemyIndex(id) >= 0 && !Enemies[EnemyIndex(id)].IsBig) && w.HordeHp > 0 && w.HordeDamage >= 0 && w.HordeSpeed > 0
                && Captains(w.Captains) && Captains(w.CaptainsHard) && Captains(w.Weak) && w.CaptainHp > 0 && w.Chests >= 0 && w.WeakHp > 0 && w.WeakDamage >= 0 && w.WeakSize is >= 0.2f and <= 3 && w.ChestLevels is >= 0 and <= 10
                && w.ClumpGap is >= 0 and <= 50,
                $"waves.json {w.Id}: map/shape/horde/captains/weak/values");
        foreach (DifficultyDef d in Difficulties)
            Check(d.Boss1 + d.Boss2 > 0, $"difficulties.json {d.Id}: at least one boss");
        foreach (MissionDef m in Missions) Check(MissionTypes.Contains(m.Type), $"missions.json {m.Id}: type");
        Check(Modules.Count(m => m.Rarity == 0) >= 3, "modules.json: at least 3 common modules");
        Check(Powers.Length >= 1 && Enemies.Any(e => e.From <= 0 && e.Weight > 0), "enemies.json: one enemy must appear from second 0");
        foreach (string id in (string[])["chaser", "swarm", "tank"]) Check(EnemyIndex(id) >= 0, $"enemies.json: '{id}' is required");
        AccountDef ac = Account;
        Check(ac is { FirstPanelXp: >= 1, PanelXp: >= 1, XpPerMinute: >= 0, KillsPerXp: > 0, XpPerRunLevel: >= 0, XpPerMap: >= 0, FirstMinibossXp: >= 0, FirstWinXp: >= 0, SlotPowerPanels: >= 1, SlotProtocolPanels: >= 1, OldSaveXpMax: >= 0, OldGoldXp: >= 0 }, "account.json: values");
        Check(ac.StarterItems.Count(id => Modules.Any(m => m.Id == id && m.Rarity == 0)) >= 3, "account.json: at least 3 common items from the start");
        foreach (CosmeticDef o in Cosmetics)
            Check(CosmeticTypes.Contains(o.Type) && Monsters.Any(m => m.Id == o.Hero) && o.Color.Length == 7 && o.Color[0] == '#' && o.Color[1..].All(Uri.IsHexDigit) && Cosmetics.Count(x => x.Id == o.Id) == 1, $"cosmetics.json {o.Id}: type/hero/color, or twice");
        PetRules pr = Pets;
        Check(pr is { Near: >= 0, RestMin: >= 0, HabitMin: >= 0, Turn: > 0, Cheer: >= 0, CrowdOpacity: >= 0 and <= 1, Size: > 0 } && pr.Radius > pr.Near && pr.Leash >= pr.Radius && pr.Lost > pr.Leash && pr.RestMax >= pr.RestMin && pr.HabitMax >= pr.HabitMin, "pets.json: values");
        foreach (CosmeticDef o in Cosmetics.Where(o => o.Type == "pet")) Check(pr.Kinds.Count(k => k.Id == o.Id) == 1, $"pets.json: '{o.Id}' has to be there once");
        foreach (PetKind kind in pr.Kinds) Check(kind is { Walk: > 0, Run: > 0, Nap: >= 0, Sniff: >= 0, Dash: >= 0 } && Cosmetics.Any(o => o.Type == "pet" && o.Id == kind.Id), $"pets.json {kind.Id}: values, or no such pet in cosmetics.json");
        foreach (ComicDef book in Comics)
            Check(Comics.Count(x => x.Id == book.Id) == 1 && book.Panels.Length > 1 && book.Panels.All(p => p.Length > 0) && book.Panels[0].Contains("hero:" + book.Id), $"comics.json {book.Id}: twice, an empty panel, or the hero is not on the cover");
        // Everything has exactly one place: open from the start, or in one panel.
        HashSet<string> places = [.. Game.Core.Comics.Everything(this)];
        foreach (string key in ac.StarterWeapons.Select(id => "weapon:" + id).Concat(ac.StarterUpgrades.Select(id => "upgrade:" + id)).Concat(ac.StarterItems.Select(id => "item:" + id)))
            Check(places.Remove(key), $"account.json: '{key}' is unknown or twice");
        foreach (string key in Comics.SelectMany(b => b.Panels).SelectMany(p => p))
            Check(key.StartsWith("gold:", StringComparison.Ordinal) ? int.TryParse(key[5..], out int ouro) && ouro > 0 : places.Remove(key), $"comics.json: '{key}' is unknown, twice, or open from the start");
        Check(places.Count == 0, $"comics.json: no panel opens {string.Join(", ", places)}");
        foreach (ShopDef s in Shop)
        {
            Check(s.Costs.Length > 0, $"shop.json {s.Id}: costs");
            Check(s.Needs == "" || Maps.Any(m => m.Id == s.Need.Map) && s.Need.Difficulty >= 1 && s.Need.Difficulty <= Difficulties.Length, $"shop.json {s.Id}: needs");
            if (s.Stat != "") Stat(s.Stat, $"shop.json {s.Id}");
        }
    }
}
