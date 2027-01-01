using System.Text.Json.Serialization;
using System.Text.Json;

namespace Game.Core;

/// <summary>What a run is allowed to use, decided by the shop and the run setup.</summary>
public sealed record RunRules(int ExtraPowerSlots = 0, int ExtraProtocolSlots = 0,
    bool CanReroll = false, bool CanSkip = false, bool CanBan = false, string[]? Locked = null)
{
    public Dictionary<string, float> Bonus { get; init; } = [];
    /// <summary>Content ids locked by the account level; the run never offers them.</summary>
    public string[] LockedIds { get; init; } = Locked ?? [];
}

[System.Text.Json.Serialization.JsonSourceGenerationOptions(PropertyNamingPolicy = System.Text.Json.Serialization.JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true)]
[System.Text.Json.Serialization.JsonSerializable(typeof(Profile))]
[System.Text.Json.Serialization.JsonSerializable(typeof(Backup))]
internal sealed partial class ProfileJson : System.Text.Json.Serialization.JsonSerializerContext;

/// <summary>How the run is played. Automatic, for who never chose, follows content/controls.json.</summary>
public enum ControlsChoice { Automatic, OneHand, Stick }

/// <summary>The letters of the panel. The first is the one everybody starts with.</summary>
public enum LetterFont { Audiowide, AudiowidePixel, Oxanium, RussoOne, Tektur, LilitaOne }

public enum CameraChoice { Automatic, Behind, Above }

/// <summary>Automatic follows the camera, by content/controls.json.</summary>
public enum StickChoice { Automatic, Fixed, Free }

/// <summary>What the person chose for one way of holding the phone.</summary>
public sealed class Hold
{
    public ControlsChoice Controls { get; set; }
    public CameraChoice Camera { get; set; }
    /// <summary>The life of the bosses at the bottom of the screen instead of the top.</summary>
    public bool BossBarsLow { get; set; }
    /// <summary>Behind the hero becomes through the eyes of the hero, for the fun of it (asked for by Igor). Only sideways and in the test build.</summary>
    public bool FirstPerson { get; set; }
    internal void Mend(bool above)
    {
        if (!Enum.IsDefined(Controls)) Controls = ControlsChoice.Automatic;
        if (!Enum.IsDefined(Camera)) Camera = CameraChoice.Automatic;
        if (above && Camera == CameraChoice.Automatic) Camera = CameraChoice.Above;
    }
}

/// <summary>Changes made in Ajustes, as <see cref="ContentStore.Export"/> writes them, under the name the person gave.</summary>
public sealed record TuneSet(string Name, string Changes);

/// <summary>A remembered extra local player: name and character for one local position beyond seat 1.</summary>
public sealed class CoopSeat
{
    public string Name { get; set; } = "";
    public string Monster { get; set; } = "";
    /// <summary>The build chosen; empty is the one suggested for the character.</summary>
    public string Build { get; set; } = "";
    /// <summary>The weapons that the build looks for first, by their ids with commas between.</summary>
    public string Weapons { get; set; } = "";
}

/// <summary>A build that a person put together: what it looks for, by ids with commas between.</summary>
public sealed class SavedBuild
{
    public string Name { get; set; } = "";
    /// <summary>The name was written by the person: it no longer follows what is chosen.</summary>
    public bool Named { get; set; }
    public string Weapons { get; set; } = "";
    public string Improvements { get; set; } = "";
    public string Focus { get; set; } = "";
    public SavedBuild Copy() => (SavedBuild)MemberwiseClone();
}

/// <summary>Everything kept between runs, as versioned JSON.</summary>
public sealed class Profile
{
    /// <summary>2 since game 0.2.0, which changed everything: progress from before it starts over (asked for by Igor).</summary>
    public const int CurrentVersion = 2, DefaultQuality = 3;

    public int Version { get; set; } = CurrentVersion;
    /// <summary>Ouro: the money kept between runs, spent in the shop. A "$" in a text is drawn as its coin.</summary>
    public int Gold { get; set; }
    /// <summary>All Ouro ever earned, for the account level; spending in the shop does not lower it.</summary>
    public int GoldEarned { get; set; }
    /// <summary>Old saves from before the account progression keep everything they had unlocked.</summary>
    public bool LegacyUnlocked { get; set; }
    /// <summary>Account progression data version; saves without it are migrated to LegacyUnlocked.</summary>
    public int AccountVersion { get; set; } = XpVersion;
    /// <summary>Raises the level of the account and nothing else; read it with <see cref="XpOf"/>.</summary>
    public int AccountXp { get; set; }
    /// <summary>What the levels have opened so far ("type:id"): it stays open even if a later version changes the order (decision 160).</summary>
    public List<string> Opened { get; set; } = [];
    public int Kills { get; set; }
    /// <summary>Beaten challenges, as "map:difficulty" with the difficulty counted from 1.</summary>
    public List<string> Cleared { get; set; } = [];
    public Dictionary<string, int> Bought { get; set; } = [];
    public List<string> Missions { get; set; } = [];
    /// <summary>From older saves only: everything was off.</summary>
    public bool Muted { get; set; }
    /// <summary>Volume of the effects and of the music in percent, on top of content/audio.json; 0 is silence.</summary>
    public int SoundVolume { get; set; } = 100;
    public int MusicVolume { get; set; } = 100;
    public const int VolumeStep = 20;
    public bool HideNumbers { get; set; }
    public LetterFont Font { get; set; }
    /// <summary>The test button and the frame figures in a run. A new name in the save: opening Ajustes used to turn "debug" on by itself, and that is forgotten.</summary>
    public bool TestTools { get; set; }
    /// <summary>From older saves only: the music was off.</summary>
    public bool NoMusic { get; set; }
    public bool NoShake { get; set; }
    /// <summary>The bosses come in without the dark, the flashes and the beating edges.</summary>
    public bool SoftEntrance { get; set; }
    /// <summary>Off by default: the stick appears where the thumb lands. Older saves had the opposite option, which is ignored.</summary>
    public bool FixedStick { get; set; }
    /// <summary>A phone on its side and a computer keep their own: fixed, or invisible until the thumb lands.</summary>
    public StickChoice WideStick { get; set; }
    /// <summary>From older saves only: the invisible stick was chosen for a phone on its side.</summary>
    public bool WideFloating { get; set; }
    /// <summary>The full screen comes with the first touch, the earliest that a browser allows it.</summary>
    public bool FullByDefault { get; set; }
    /// <summary>The choices for a phone held upright, and for one on its side. A computer uses the second.</summary>
    public Hold Upright { get; set; } = new();
    public Hold Sideways { get; set; } = new();
    /// <summary>The field of view in degrees and the zoom from above in percent, for each shape of the screen: upright, 16:9 and 21:9. 0 is what the game starts with.</summary>
    public int[] Fov { get; set; } = [0, 0, 0];
    public int[] Zoom { get; set; } = [0, 0, 0];
    /// <summary>The questions about controls and camera that a phone asks once. A higher number asks everybody again.</summary>
    public const int SetupVersion = 1;
    /// <summary>The questions this person has answered; 0 in saves from before them.</summary>
    public int SetupSeen { get; set; }
    /// <summary>One hand: these two are on by default.</summary>
    public bool NoWallRoll { get; set; }
    public bool NoAutoUlt { get; set; }
    /// <summary>What the person changed in the keys and buttons: "Keys", and one for each kind of controller.</summary>
    public Dictionary<string, InputMap> Maps { get; set; } = [];
    public InputMap Map(string device) => Maps.TryGetValue(device, out InputMap? map) ? map : Maps[device] = new();
    public VibrationLevel PhoneVibration { get; set; }
    public VibrationLevel PadVibration { get; set; }
    /// <summary>The beat of the music during a boss fight, on by default.</summary>
    public bool NoBossRhythm { get; set; }
    /// <summary>From older saves only: the camera above was chosen.</summary>
    public bool TopView { get; set; }
    /// <summary>Nothing chosen yet: the game puts here what the device starts with.</summary>
    public const int NoFps = -2;
    /// <summary>Frames per second; 0 is as many as the device can draw, and -1 as many as the screen shows. A new name in the save, so that everybody starts from the new defaults once.</summary>
    public int MaxFps { get; set; } = NoFps;
    /// <summary>Núcleos: -1 = nunca escolhido (segue graphics.json), 0 = automático, 1 = desligado.</summary>
    public int Threads { get; set; } = -1;
    /// <summary>The game went back to 60 by itself, because more was slower; said in the menu until something is chosen.</summary>
    public bool FpsFell { get; set; }
    /// <summary>Graphics quality: a level of quality.json counted from 1. Older saves have 0, "automatic", and get the default.</summary>
    public int Quality { get; set; } = DefaultQuality;
    /// <summary>Parts of the graphics chosen one by one; a part that is missing follows the quality.</summary>
    public Dictionary<string, int> Looks { get; set; } = [];
    /// <summary>Size of the 3D scene in percent of the window. A new name in the save, so that sizes chosen by the old automatic are forgotten.</summary>
    public int Resolution { get; set; } = 100;
    /// <summary>On a console that has a size of its own for each way of using it: the person chose another.</summary>
    public bool OwnResolution { get; set; }
    /// <summary>How often the fitting of the graphics to this device was begun by the version <see cref="FitVersion"/>, or <see cref="Fitted"/> once it is over.</summary>
    public int FitTries { get; set; }
    public const int Fitted = 102, MostFitTries = 2;
    /// <summary>The version of the game that last fitted the graphics.</summary>
    public string FitVersion { get; set; } = "";
    /// <summary>What the last fitting measured, for the text of the speed test.</summary>
    public string FitReport { get; set; } = "";
    /// <summary>Whether to fit the graphics when the game opens: once for every version (asked for by Igor). A device that stops half way twice is left alone until the next.</summary>
    public bool FitDue(string version) => FitVersion != version || FitTries < MostFitTries;
    /// <summary>Corner that shows the frame rate; 0 is none.</summary>
    public int FpsCorner { get; set; }
    /// <summary>Its size: 0 small, 1 medium, 2 large.</summary>
    public int FpsSize { get; set; } = 1;
    /// <summary>Its opacity in percent.</summary>
    public int FpsOpacity { get; set; } = 100;
    /// <summary>The monster that the first screen shows next; each time it opens, another one.</summary>
    public int NextStar { get; set; }
    /// <summary>The choices of the last run, offered again in the next.</summary>
    public int LastMonster { get; set; }
    public int LastMap { get; set; }
    public int LastDifficulty { get; set; }
    /// <summary>Co-op: the name others see, and a random number that lets this device come back to a run it fell out of.</summary>
    public string Name { get; set; } = "";
    public ulong DeviceId { get; set; }
    /// <summary>Co-op: last name and character of each extra local position (position 2 in index 0), optional in older saves.</summary>
    public List<CoopSeat> ExtraSeats { get; set; } = [];
    /// <summary>The build with friends, by the id of builds.json; empty is the one suggested for the character.</summary>
    public string CoopBuild { get; set; } = "";
    /// <summary>The build alone, on the maps where it is open. Who never chose takes each card.</summary>
    public string SoloBuild { get; set; } = Builds.Manual;
    /// <summary>The builds put together by the person, and which of them is in use.</summary>
    public List<SavedBuild> MyBuilds { get; set; } = [];
    public int MyBuild { get; set; }
    /// <summary>With friends, the weapons that a custom build looks for first, by their ids with commas between.</summary>
    public string CoopWeapons { get; set; } = "";
    /// <summary>Weapons and improvements that each person may have in the rooms opened here; 0 is the first time.</summary>
    public int CoopSlots { get; set; }
    /// <summary>Sets of changes made in Ajustes, kept under a name.</summary>
    public List<TuneSet> TuneSets { get; set; } = [];

    public int Owned(string id) => Bought.GetValueOrDefault(id);

    public string Serialize() => JsonSerializer.Serialize(this, ProfileJson.Default.Profile);

    /// <summary>A missing, damaged or newer save starts fresh instead of failing.</summary>
    public static Profile Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Profile();
        try
        {
            bool hadAccount = HasAccountVersion(json);
            Profile? p = JsonSerializer.Deserialize(json, ProfileJson.Default.Profile);
            if (p is null || !p.Usable(hadAccount)) return new Profile();
            return p;
        }
        catch (JsonException) { return new Profile(); }
    }

    /// <summary>The money, what it bought, the achievements and what was opened go; the options stay.</summary>
    private void StartOver()
    {
        (Version, Gold, GoldEarned, Kills, LastMonster, LastMap, LastDifficulty) = (CurrentVersion, 0, 0, 0, 0, 0, 0);
        (Cleared, Bought, Missions) = ([], [], []);
        (LegacyUnlocked, AccountVersion, AccountXp, Opened) = (false, XpVersion, 0, []);
    }

    /// <summary>Whether a serialized save already has the account progression marker.</summary>
    internal static bool HasAccountVersion(string json) => json.Contains("\"accountVersion\"", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a saved text holds progress that reading it will throw away.</summary>
    public static bool StartsOver(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try { return JsonSerializer.Deserialize(json, ProfileJson.Default.Profile) is { Version: >= 1 and < CurrentVersion }; }
        catch (JsonException) { return false; }
    }

    /// <summary>Fills in what an older save lacks. False when it cannot be used.</summary>
    internal bool Usable(bool hadAccount = true)
    {
        if (Version is < 1 or > CurrentVersion) return false;
        bool wasOld = Version < CurrentVersion;
        if (wasOld) StartOver();
        if (Bought is null || Missions is null || Gold < 0 || GoldEarned < 0 || AccountXp < 0 || Kills < 0) return false;
        if (!wasOld && !hadAccount)
        {
            // Saves from before the account refactor had all content and three base slots; keep them.
            LegacyUnlocked = true;
            AccountVersion = 1;
        }
        if (GoldEarned == 0) GoldEarned = Gold;
        Cleared ??= [];
        Opened ??= [];
        Looks ??= [];
        Name ??= "";
        FitReport ??= "";
        CoopBuild ??= "";
        SoloBuild ??= Builds.Manual;
        MyBuilds = [.. (MyBuilds ?? []).Where(b => b is not null)];
        foreach (SavedBuild b in MyBuilds) (b.Name, b.Weapons, b.Improvements, b.Focus) = (b.Name ?? "", b.Weapons ?? "", Builds.MigrateImprovements(b.Improvements ?? ""), b.Focus ?? "");
        MyBuild = Math.Clamp(MyBuild, 0, Math.Max(0, MyBuilds.Count - 1));
        // Until 0.7.4 this word was choosing by hand.
        if (SoloBuild == Builds.Custom && MyBuilds.Count == 0) SoloBuild = Builds.Manual;
        CoopWeapons ??= "";
        FitVersion ??= "";
        ExtraSeats = [.. (ExtraSeats ?? []).Where(s => s is not null).Take(7)];
        foreach (CoopSeat seat in ExtraSeats)
        {
            seat.Name = Game.Core.Net.CoopSession.CleanName(seat.Name ?? "");
            seat.Monster ??= "";
            seat.Build ??= "";
            seat.Weapons ??= "";
        }
        TuneSets = [.. (TuneSets ?? []).Where(s => s is { Name: not null, Changes: not null })];
        if (Quality <= 0) Quality = DefaultQuality;
        if (Threads is < -1 or > 1) Threads = -1;
        // What was off starts at silence (asked for by Igor).
        if (Muted) SoundVolume = 0;
        if (Muted || NoMusic) MusicVolume = 0;
        (Muted, NoMusic) = (false, false);
        (SoundVolume, MusicVolume) = (Math.Clamp(SoundVolume, 0, 100), Math.Clamp(MusicVolume, 0, 100));
        if (!Enum.IsDefined(Font)) Font = LetterFont.Audiowide;
        (Upright ??= new()).Mend(TopView);
        (Sideways ??= new()).Mend(TopView);
        if (Fov is not { Length: 3 }) Fov = [0, 0, 0];
        if (Zoom is not { Length: 3 }) Zoom = [0, 0, 0];
        TopView = false;
        Maps = (Maps ?? []).Where(m => m.Value is not null).ToDictionary();
        foreach (InputMap map in Maps.Values) map.Mend();
        if (!Enum.IsDefined(PhoneVibration)) PhoneVibration = VibrationLevel.Normal;
        if (!Enum.IsDefined(PadVibration)) PadVibration = VibrationLevel.Normal;
        if (WideFloating || !Enum.IsDefined(WideStick)) WideStick = WideFloating ? StickChoice.Free : StickChoice.Automatic;
        WideFloating = false;
        return true;
    }

    /// <summary>Whether what the item asks for ("map:difficulty") was beaten, there or on a harder one; 4th slots also need the 3rd from the account.</summary>
    public bool CanSell(ShopDef item, Content content)
    {
        if (item.Id is "slot_power" or "slot_protocol" && !LegacyUnlocked && !HasThird(content, item.Id)) return false;
        if (item.Needs == "") return true;
        (string map, int difficulty) = item.Need;
        return Cleared.Any(c => c.Split(':') is [var at, var level] && at == map && int.TryParse(level, out int beaten) && beaten >= difficulty);
    }

    public bool Buy(ShopDef item, Content content)
    {
        int owned = Owned(item.Id);
        if (!CanSell(item, content) || owned >= item.Costs.Length || Gold < item.Costs[owned]) return false;
        Gold -= item.Costs[owned];
        Bought[item.Id] = owned + 1;
        return true;
    }

    /// <summary>
    /// The XP of the account. Until 0.8 the level came from all the Ouro ever won: the first time such a save is asked,
    /// it gets the XP of the same level and of the same part of the way to the next.
    /// </summary>
    public int XpOf(Content content)
    {
        if (AccountVersion >= XpVersion) return AccountXp;
        int gold = Math.Max(GoldEarned, Gold + content.Shop.Sum(item => item.Costs.Take(Owned(item.Id)).Sum()));
        int level = 1, cost = OldFirstLevel;
        for (; gold >= cost; cost += OldStep, level++) gold -= cost;
        int from = Account.XpForLevel(content, level);
        AccountXp = Math.Max(AccountXp, from + (int)((long)(Account.XpForLevel(content, level + 1) - from) * gold / cost));
        AccountVersion = XpVersion;
        return AccountXp;
    }

    private const int XpVersion = 2, OldFirstLevel = 10, OldStep = 5;

    private void GainXp(Content content, int xp)
    {
        AccountXp = XpOf(content) + xp;
        XpGained += xp;
    }

    /// <summary>The XP won since it was last set to zero: that of the run on the screen.</summary>
    [JsonIgnore]
    public int XpGained { get; set; }

    /// <summary>The XP of a run, without missions. Every run gives some, won or lost: for the time, the kills, the level and the maps beaten.</summary>
    public static int RunXp(Simulation sim, Content content)
    {
        AccountDef a = content.Account;
        return (int)((sim.TotalTime / 60 * a.XpPerMinute + sim.Player.Kills / a.KillsPerXp + (sim.Player.TotalLevel - 1) * a.XpPerRunLevel + sim.Beaten.Count * a.XpPerMap) * sim.Difficulty.Xp);
    }

    /// <summary>Whether there is nothing left to open: an account with every level, or one from before the levels.</summary>
    public bool AllUnlocked(Content content, int xp) => LegacyUnlocked || Account.Level(content, xp) >= Account.MaxLevel(content);

    public int AccountLevel(Content content) => Account.Level(content, XpOf(content));
    public bool WeaponUnlocked(Content content, string id) => Has(content, "weapon", id);
    public bool UpgradeUnlocked(Content content, string id) => Has(content, "upgrade", id);
    /// <summary>The 3rd place of a kind, by its id in the shop, where the 4th is sold.</summary>
    public bool HasThird(Content content, string shopId) => Has(content, shopId == "slot_power" ? "slot_weapon" : "slot_upgrade", shopId);

    public bool Has(Content content, string type, string id) =>
        LegacyUnlocked || Opened.Contains($"{type}:{id}") || Account.Unlocked(content, AccountLevel(content), type, id);

    /// <summary>Writes down what the level has opened. Called when the save is read and after each run.</summary>
    public void KeepOpened(Content content)
    {
        foreach (AccountReward r in Account.Rewards(content).Take(AccountLevel(content) - 1))
            if (!Opened.Contains(r.Key)) Opened.Add(r.Key);
    }

    public bool IsCleared(string map, int difficulty) => Cleared.Contains($"{map}:{difficulty + 1}");

    /// <summary>A map opens when the one before it is beaten on Desafio (objective included) or harder.</summary>
    public bool MapOpen(Content content, int map) => AllMapsOpen || MapReached(content, map);

    /// <summary>Every map and difficulty can be played, without being saved: set by the host, on the qa page only.</summary>
    [JsonIgnore]
    public bool AllMapsOpen { get; set; }

    /// <summary>Whether the progress itself got to this map.</summary>
    public bool MapReached(Content content, int map) =>
        map == 0 || content.Balance.UnlockMaps != 0 || IsCleared(content.Maps[map - 1].Id, 1) || IsCleared(content.Maps[map - 1].Id, 2);

    /// <summary>Alone, builds put themselves together on the maps where enough difficulties were beaten (asked for by Igor).</summary>
    public bool SoloBuildOpen(Content content, int map) =>
        AllMapsOpen || Enumerable.Range(0, content.Difficulties.Length).Count(d => IsCleared(content.Maps[map].Id, d)) >= content.Builds.SoloDifficulties;

    public bool DifficultyOpen(Content content, int map, int difficulty) =>
        // A run that goes on from map to map can beat one on a difficulty whose turn had not come: that opens it, and those below.
        MapOpen(content, map) && (difficulty == 0 || AllMapsOpen || content.Balance.UnlockMaps != 0 || Enumerable.Range(difficulty - 1, content.Difficulties.Length - difficulty + 1).Any(d => IsCleared(content.Maps[map].Id, d)));

    public bool MonsterOpen(Content content, MonsterDef monster) =>
        content.Balance.UnlockContent != 0 || Has(content, "hero", monster.Id);

    public RunRules Rules(Content content)
    {
        var bonus = new Dictionary<string, float>();
        foreach (ShopDef item in content.Shop)
            if (item.Stat != "" && Owned(item.Id) > 0) bonus[item.Stat] = item.Value * Owned(item.Id);
        int Slots(string id) => Math.Min(2, (HasThird(content, id) ? 1 : 0)
            + Math.Min(Owned(id), content.Shop.FirstOrDefault(s => s.Id == id)?.Costs.Length ?? 0));
        string[] locked = [.. content.Powers.Select(p => p.Id).Where(id => !WeaponUnlocked(content, id)),
            .. content.Protocols.Select(p => p.Id).Where(id => !UpgradeUnlocked(content, id))];
        return new RunRules(Slots("slot_power"), Slots("slot_protocol"),
            CanReroll: true, CanSkip: true, CanBan: true, Locked: locked) { Bonus = bonus };
    }

    /// <summary>The missions completed since the screen last took them, to tell the person.</summary>
    [JsonIgnore]
    public List<MissionDef> Fresh { get; } = [];

    /// <summary>Keeps the maps beaten so far, with their missions, while the run goes on: closing the game no longer loses them. Returns the Ouro of the missions.</summary>
    public int Secure(Simulation sim, Content content)
    {
        foreach (int map in sim.Beaten)
            if (!IsCleared(content.Maps[map].Id, sim.DifficultyIndex)) Cleared.Add($"{content.Maps[map].Id}:{sim.DifficultyIndex + 1}");
        return Achieve(sim, content);
    }

    /// <summary>Pays the missions met at this moment of the run, once each. Returns their Ouro.</summary>
    public int Achieve(Simulation sim, Content content)
    {
        int monster = -1, gold = 0, xp = 0;
        bool won = sim.Beaten.Count > 0;
        foreach (MissionDef m in content.Missions)
        {
            if (Missions.Contains(m.Id)) continue;
            if (monster < 0) monster = Array.IndexOf(content.Monsters, sim.Monster);
            bool met = m.Type switch
            {
                // The kills of this run join the total when it ends.
                "kills" => Kills + sim.Player.Kills >= m.Target,
                "level" => sim.Player.TotalLevel >= m.Target,
                "win" => won && sim.DifficultyIndex + 1 >= m.Target,
                "winMonster" => won && monster == m.Target,
                "winMap" => sim.DifficultyIndex >= 1 && sim.Beaten.Contains(m.Target - 1),
                _ => false,
            };
            if (!met) continue;
            Missions.Add(m.Id);
            Fresh.Add(m);
            gold += m.Reward;
            xp += m.Xp;
        }
        GainXp(content, xp); // before the Ouro, which an older save still counts its level by
        Gold += gold;
        GoldEarned += gold;
        return gold;
    }

    /// <summary>
    /// The Ouro of the run itself, without missions: little for a defeat, and for a win more the better it was played,
    /// never more than <see cref="Economy.MaxRunGold"/>.
    /// </summary>
    public static int RunGold(Simulation sim, Content content)
    {
        Economy e = content.Economy;
        bool won = sim.Beaten.Count > 0;
        float gold = won
            ? e.WinGold + Math.Max(0, sim.Player.Kills - e.BonusKills) / e.KillsPerGold + Math.Max(0, sim.Player.TotalLevel - e.BonusLevel) / e.LevelsPerGold +
              (sim.Beaten.Count - 1) * e.ExtraMapGold + sim.Overtime / 60 * e.GoldPerSurvivalMinute
            : Math.Min(e.LossMaxGold, (int)(sim.TotalTime / 60 / e.LossMinutesPerGold));
        return (int)Math.Min(e.MaxRunGold, gold * sim.Difficulty.Chips * (1 + sim.Stats["chips"]));
    }

    /// <summary>Banks a finished run: its Ouro, unlocks and missions. Returns the Ouro earned.</summary>
    public int Finish(Simulation sim, Content content)
    {
        // Before the kills join the total, or the missions would count them twice.
        int missions = Secure(sim, content), run = RunGold(sim, content);
        Kills += sim.Player.Kills;
        GainXp(content, RunXp(sim, content));
        Gold += run;
        GoldEarned += run;
        KeepOpened(content);
        return run + missions;
    }
}
