using System.Globalization;
using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// After the boss: night falls (or it begins to thunder where it was night already) over the survival, or the heroes leave for the next map.
// The rules are in Game.Core/Journey.cs and SurvivalSystem; here it is only drawn and heard.
public sealed partial class GameApp
{
    private const float FadeOut = 0.5f, FadeIn = 0.8f, TitleSeconds = 2.6f;
    private const int NightSteps = 60;
    private int _mapShown, _secured, _missionGold, _lastBeat;
    private double _arrivedAt = -9;
    private float _thunderAt, _boltAge = 9;
    private const float AchievementSeconds = 3;
    private string _achieved = "";
    private float _achievedLeft;
    private Vector2 _boltAt;
    private (ThemeDef? Day, int Step, ThemeDef? Shown) _night;

    private void ResetJourney(Simulation sim)
    {
        (_mapShown, _secured, _missionGold, _lastBeat) = (sim.MapIndex, 0, 0, -1);
        _profile.XpGained = 0;
        (_arrivedAt, _thunderAt, _boltAge) = (-9, 0, 9);
        _achievedLeft = 0;
        _profile.Fresh.Clear();
    }

    /// <summary>Call after the steps of a frame: what a beaten map and a new one change outside the run.</summary>
    private void WatchJourney(Simulation sim)
    {
        if (sim.Beaten.Count > _secured)
        {
            _secured = sim.Beaten.Count;
            _opened = Opens(sim);
            _missionGold += _profile.Secure(sim, _content);
            Persist();
        }
        int achieved = _profile.Achieve(sim, _content);
        if (achieved > 0)
        {
            _missionGold += achieved;
            Persist();
        }
        if (_mapShown != sim.MapIndex)
        {
            (_mapShown, _arrivedAt) = (sim.MapIndex, _now);
            _particles.Clear();
            Array.Clear(_animals);
            foreach (HeroLook look in _looks) (look.Placed, look.Drift) = (false, Vector2.Zero);
            ResetChase();
            ResetTrail();
        }
        if (!sim.Surviving || sim.WorldPaused || _stepTime <= 0) return;

        // The last seconds of each minute beat like a heart.
        float left = 60 - sim.Time % 60;
        int beat = left <= 5 ? (int)sim.Time : -1;
        if (beat != _lastBeat && beat >= 0) Play("heart", 0, 1 - left * 0.1f);
        _lastBeat = beat;

        _boltAge += _stepTime;
        float every = _theme.ThunderEvery;
        if (every <= 0) return;
        if (_thunderAt <= 0) _thunderAt = 1.5f;
        if (sim.Time < _thunderAt) return;
        // More and more often, but never so often that the flashes tire.
        _thunderAt = sim.Time + MathF.Max(3, every * MathF.Pow(0.85f, SurvivalSystem.Minutes(sim))) * _particles.Random(0.7f, 1.3f);
        float turn = _particles.Random(-0.7f, 0.7f);
        // Far away, ahead of the camera: near the hero it would look like an attack.
        Vector2 ahead = _stage.Chasing ? -ChaseBack : -Vector2.UnitY, side = new(-ahead.Y, ahead.X);
        _boltAt = sim.Player.Position + (ahead * MathF.Cos(turn) + side * MathF.Sin(turn)) * 185;
        _boltAge = 0;
        Play("thunder", 0, _particles.Random(0.6f, 1));
    }

    /// <summary>One achievement at a time, under the clock, with what it paid. It waits for cards, messages and the name of a new map.</summary>
    private int DrawAchievement(Simulation sim, int y)
    {
        if (sim.WorldPaused || _now < _messageUntil || _now - _arrivedAt <= TitleSeconds) return y;
        if (_achievedLeft <= 0)
        {
            if (_profile.Fresh.Count == 0) return y;
            MissionDef m = _profile.Fresh[0];
            _profile.Fresh.RemoveAt(0);
            (_achieved, _achievedLeft) = ($"{_content.Text("achieved")} $+{m.Reward} +{m.Xp} XP", AchievementSeconds);
            Play("jackpot");
        }
        if (FirstView) _achievedLeft -= _delta;
        Heading(_achieved, _view.Width / 2, y + 2, Ui.Gold);
        return y + 14;
    }

    private float NightOf(Simulation sim) => Ease(Math.Clamp(sim.Time / MathF.Max(0.1f, _content.Graphics.NightSeconds), 0, 1));

    /// <summary>The colours of the map at this moment: its own, or on the way to those of the night.</summary>
    private ThemeDef Dusk(ThemeDef day, Simulation sim)
    {
        if (!sim.Surviving) return day;
        int step = (int)(NightOf(sim) * NightSteps);
        if (_night.Day == day && _night.Step == step) return _night.Shown!;
        float t = step / (float)NightSteps;
        ThemeDef shown = day with
        {
            Sun = Blend(day.Sun, day.NightSun), SunPower = Between(day.SunPower, day.NightSunPower), Sky = Blend(day.Sky, day.NightSky), Ground = Blend(day.Ground, day.NightGround),
            AmbientPower = Between(day.AmbientPower, day.NightAmbientPower), Shade = Blend(day.Shade, day.NightShade), Fog = Blend(day.Fog, day.NightFog),
            SkyTop = Blend(day.SkyTop, day.NightSkyTop), Lamps = Between(day.Lamps, day.NightLamps), Clouds = day.Clouds * (1 - t),
        };
        _night = (day, step, shown);
        return shown;

        float Between(float a, float b) => a + (b - a) * t;
        string Blend(string a, string b)
        {
            Color c = Mix(Shade(a), Shade(b), t);
            return $"#{c.R:x2}{c.G:x2}{c.B:x2}";
        }
    }

    /// <summary>The light of the survival: redder with the minutes, and lightning far away. Marks on the ground are never covered.</summary>
    private void SurvivalMood(Simulation sim, float ahead)
    {
        if (!sim.Surviving) return;
        _stage.Night = NightOf(sim);
        if (Staged) return;
        float time = sim.Time + ahead, tense = _content.Graphics.NightTension * MathF.Min(1, time / 360), left = 60 - time % 60;
        if (left < 5 && !_profile.SoftEntrance) tense += 0.35f * MathF.Exp(-4 * (1 - left % 1));
        _stage.Mood *= Vector3.Lerp(Vector3.One, new Vector3(1.12f, 0.74f, 0.76f), Math.Clamp(tense, 0, 1));
        if (_boltAge > 0.4f || _theme.ThunderEvery <= 0) return;
        float shine = 1 - _boltAge / 0.4f;
        if (!_profile.SoftEntrance && !_profile.NoShake) _stage.Flash = MathF.Max(_stage.Flash, 0.13f * shine);
        _stage.InAir = true;
        Vector3 last = At(_boltAt, 4);
        for (int i = 1; i <= 9; i++)
        {
            Vector3 next = At(_boltAt, 4 + i * 20) + new Vector3(MathF.Sin(i * 2.7f + _boltAt.X) * 11, 0, MathF.Cos(i * 1.9f + _boltAt.Y) * 7);
            _stage.Rod(last, next, 3, Cold, shine);
            if (i % 3 == 0) _stage.Rod(next, next + new Vector3(MathF.Sin(i) * 22, -17, 5), 1.6f, Cold, shine);
            last = next;
        }
        _stage.InAir = false;
    }

    /// <summary>Light gathers around the heroes who are about to leave.</summary>
    private void DrawTravel(Simulation sim, float time)
    {
        if (sim.TravelLeft <= 0) return;
        float near = 1 - Math.Clamp(sim.TravelLeft / MathF.Max(1, sim.Content.Survival.TravelSeconds), 0, 1);
        foreach (PlayerState p in sim.Players)
        {
            Vector2 at = _looks[p.Index].Shown;
            if (!Seen(at, 40)) continue;
            for (int i = 0; i < 3; i++) _stage.Ring(At(at, (time * 24 + i * 16) % 48), 11 + 3 * near, Glitch, 1.2f, time, 0.35f + 0.5f * near);
            _stage.Rod(At(at, 2), At(at, 200), 2 + 9 * near * near, Glitch, 0.12f + 0.2f * near);
        }
        _stage.Lamp(At(_looks[sim.Local].Shown, 20), 100, Glitch, 0.4f + near);
    }

    /// <summary>Out of one map and into the other, through black, with the name of the new one.</summary>
    private void DrawJourneyPanel(Simulation sim)
    {
        int w = _view.Width, h = _view.Height;
        float since = (float)(_now - _arrivedAt), dark = sim.TravelLeft > 0 ? 1 - sim.TravelLeft / FadeOut : 1 - since / FadeIn;
        if (dark > 0) Raylib.DrawRectangle(0, 0, w, h, Color.Black with { A = (byte)(255 * Ease(Math.Clamp(dark, 0, 1))) });
        if (since > TitleSeconds || sim.WorldPaused) return;
        string name = sim.Area.Name;
        float shown = Part(since, 0.1f, 0.5f) * (1 - Part(since, TitleSeconds - 0.5f, TitleSeconds)), times = MathF.Min(_view.Wide ? 2.4f : 1.9f, (w - 24f) / GameFont.Width(name)), middle = h * 0.3f;
        _titleFont.Fit(_view.Scale, times);
        Color band = Color.Black with { A = (byte)(180 * shown) }, none = Color.Black with { A = 0 };
        Raylib.DrawRectangleGradientH(0, (int)middle - 4, w / 2, (int)(10 * times) + 8, none, band);
        Raylib.DrawRectangleGradientH(w / 2, (int)middle - 4, w - w / 2, (int)(10 * times) + 8, band, none);
        _titleFont.Draw(name, (w - GameFont.Width(name) * times) / 2, middle, Ui.Gold with { A = (byte)(255 * shown) });
    }

    /// <summary>For automated checks: what is kept between runs.</summary>
    public Profile Saved => _profile;

    /// <summary>For automated checks: the bosses are beaten, and the run goes on this many seconds with a hero that cannot fall.</summary>
    public void WinMap(float seconds)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        sim.CheatWin();
        FastForward(0.1f);
        FastForward(seconds);
    }

    /// <summary>
    /// For test builds: starts a run at once with 3 powers and 3 protocols at level 10 at 7:15.
    /// The preset is either "1" (the default) or "clock,powers,powerLevel,protocols,protocolLevel", clock as m:ss.
    /// </summary>
    public void StartTestPreset(string preset)
    {
        float clock = 7 * 60 + 15;
        int powers = 3, powerLevel = 10, protocols = 3, protocolLevel = 10;
        if (preset is not ("" or "1"))
        {
            string[] parts = preset.Split(',');
            if (parts[0] is { Length: > 0 } time)
            {
                string[] hm = time.Split(':');
                clock = hm.Length == 2
                    ? int.Parse(hm[0], CultureInfo.InvariantCulture) * 60 + int.Parse(hm[1], CultureInfo.InvariantCulture)
                    : float.Parse(time, CultureInfo.InvariantCulture);
            }
            if (parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) powers = n;
            if (parts.Length > 2 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) powerLevel = n;
            if (parts.Length > 3 && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) protocols = n;
            if (parts.Length > 4 && int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) protocolLevel = n;
        }
        AutoStart(0, autopilot: false, 0, 0);
        _sim!.CheatPreset(powers, powerLevel, protocols, protocolLevel, clock);
    }

    /// <summary>For the previews: a clean survival at this minute, with the map's enemies all around the hero at the spawn ring.</summary>
    public void SpeedDemo(int minute)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        sim.CheatWin();
        FastForward(0.1f);
        if (!sim.Surviving) return;
        sim.CheatSkipTime(minute * 60);
        sim.SurvivedMinutes = (int)(sim.Time / 60);
        ClearEnemies(sim);
        List<string> kinds = [];
        foreach (string id in sim.Area.Enemies)
        {
            EnemyDef def = _content.Enemies[_content.EnemyIndex(id)];
            if (def.Weight > 0 && def.Behavior != "popup") kinds.Add(id);
        }
        if (kinds.Count == 0) return;
        float ring = (sim.Balance.SpawnMinDistance + sim.Balance.SpawnMaxDistance) / 2;
        for (int i = 0; i < 6; i++)
        {
            Vector2 at = WaveSystem.Place(sim, i * MathF.Tau / 6, ring);
            Spawning.At(sim, at, Spawning.Make(sim, _content.EnemyIndex(kinds[i % kinds.Count])));
        }
        sim.Commands.Playback(sim.World);
        sim.Messages.Clear();
    }

    /// <summary>For the previews: clears the field and raises the map's survival miniboss in front of the hero.</summary>
    public void EmergePreview()
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        if (!sim.Surviving)
        {
            sim.CheatWin();
            FastForward(0.1f);
        }
        if (!sim.Surviving) return;
        sim.SurvivedMinutes = (int)(sim.Time / 60);
        ClearEnemies(sim);
        sim.Player.Facing = new Vector2(0, -1);
        sim.Player.Yaw = MathF.Atan2(sim.Player.Facing.X, sim.Player.Facing.Y);
        SpawnSystem.SpawnEmerging(sim, _content.EnemyIndex(sim.Area.Miniboss), 0, 1);
        sim.Commands.Playback(sim.World);
        sim.Messages.Clear();
    }

    /// <summary>For HUD prints: survival with a huge hero life and a chosen number of frozen bosses with large lives.</summary>
    public void HudDemo(int count)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        sim.SpawnsPaused = true;
        sim.CheatWin();
        FastForward(0.1f);
        if (!sim.Surviving) return;
        sim.CheatSkipTime(120);
        sim.SurvivedMinutes = (int)(sim.Time / 60);
        ClearEnemies(sim);
        sim.Player.Powers.Clear();
        sim.RecomputeStats();
        sim.Player.Bonus.Add("maxHp", 1_500_000f);
        sim.RecomputeStats();
        sim.Player.Hp = 900_100f;
        (string Id, float Max, float Hp)[] specs =
        [
            ("shooter", 2_500_000f, 1_800_000f),
            ("exploder", 1_500_000f, 900_100f),
            ("tank", 900_100f, 900_100f),
            ("charger", 750_000f, 450_000f),
            ("rage", 450_000f, 300_000f),
            ("swarm", 300_000f, 150_000f),
        ];
        for (int i = 0; i < Math.Min(count, specs.Length); i++)
        {
            (string id, float max, float hp) = specs[i];
            Enemy body = Spawning.Make(sim, _content.EnemyIndex(id), miniboss: true);
            (body.Hp, body.MaxHp, body.Nick) = (hp, max, i);
            Spawning.At(sim, sim.Map.Start + new Vector2(-120 + i * 40, -100), body);
        }
        sim.Commands.Playback(sim.World);
        sim.FreezeAll = 999f;
        sim.Messages.Clear();
        _goalShown = Goal(sim);
        _goalLeft = 0;
        _messageUntil = 0;
    }

    /// <summary>
    /// For previews: clears the field, stops the hero's powers and lets one common enemy walk in and hit once,
    /// so the knockback can be seen. Without a minute it is a normal run; with one it is survival at that minute.
    /// </summary>
    public void KnockDemo(int? minute)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        if (minute is { } at)
        {
            sim.CheatWin();
            FastForward(0.1f);
            if (!sim.Surviving) return;
            sim.CheatSkipTime(at * 60);
            sim.SurvivedMinutes = (int)(sim.Time / 60);
        }
        sim.SpawnsPaused = true;
        ClearEnemies(sim);
        sim.Player.Powers.Clear();
        sim.RecomputeStats();
        sim.Immortal = false;
        sim.Player.Hp = sim.MaxHp;
        sim.Player.Invulnerable = 0;
        Vector2 start = sim.Map.Start + new Vector2(-16, 0);
        sim.Player.Position = sim.Player.Previous = start;
        sim.Player.Field.Build(sim.Map, start);
        sim.Player.Facing = Vector2.UnitX;
        sim.Effect(EffectKind.Warning, start, start, 6, 99f);
        string kind = sim.Area.Enemies.Contains("chaser") ? "chaser" : sim.Area.Enemies[0];
        Enemy attacker = Spawning.Make(sim, _content.EnemyIndex(kind));
        attacker.Damage = 1; // so a strong survival punch only shows the knockback
        Spawning.At(sim, start - new Vector2(minute is null ? 24 : 48, 0), attacker);
        sim.Commands.Playback(sim.World);
        sim.Messages.Clear();
    }

    /// <summary>Removes every enemy from the field in one go, for the previews.</summary>
    private static void ClearEnemies(Simulation sim)
    {
        List<Entity> gone = [];
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            foreach (int i in chunk) gone.Add(chunk.Entity(i));
        foreach (Entity e in gone) sim.World.Destroy(e);
    }
}
