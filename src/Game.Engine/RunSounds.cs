using System.Numerics;
using Game.Core;

namespace Game.Engine;

// What the run sounds like. The simulation knows nothing of it: the sounds come from comparing the run before and after the steps of a frame.
public sealed partial class GameApp
{
    private readonly Audio _audio = new();
    /// <summary>For automated checks.</summary>
    public Audio Audio => _audio;

    private static readonly int[] GemSteps = [0, 2, 4, 7, 9, 12, 14, 16, 19]; // a pentatonic scale going up
    private Simulation? _heard;
    private (int Kills, int Level, int Xp, int Bits, int Stage, float Hp, float Roll, float Ult) _was;
    private readonly List<float> _timers = [];
    private int _gems;
    private float _coinWas;
    private double _gemAt;

    private bool _tapHeard;

    private void Play(string name, float step = 0, float strength = 1)
    {
        _tapHeard |= SoundDef.OfPanel.Contains(name);
        // What is worth feeling is also heard. Without sound it is still felt.
        string felt = name switch
        {
            "roll" => "touch", "hurt" => "hit", "boss" => "alert", "roar" or "lose" => "blast",
            "level" or "chest" or "evolve" or "jackpot" => "prize", _ => name.StartsWith("ult_", StringComparison.Ordinal) ? "blast" : "",
        };
        if (felt != "") Vibrate(felt);
        if (_profile.SoundVolume > 0) _audio.Play(_content, name, _now, step, strength);
    }

    /// <summary>Choices side by side sound one step of the scale apart, so going through them makes a little tune.</summary>
    private void PlayChoice(int index) => Play("select", GemSteps[Math.Clamp(index, 0, GemSteps.Length - 1)]);

    private void PlaySwitch(bool on) => Play(on ? "on" : "off");

    /// <summary>No button is mute: one without a sound of its own gets the common one.</summary>
    private void AnswerTap()
    {
        if (_ui.Took && !_tapHeard) Play("tap");
        if (_ui.Took) Vibrate("touch");
    }

    /// <summary>For automated checks: the tune that should be heard.</summary>
    public string MusicWanted { get; private set; } = "";

    /// <summary>One tune per map, looped. The menus have a calm one, then take the tune of the newest map.</summary>
    private void PlayMusic()
    {
        Simulation? own = OwnRun;
        bool inRun = own is not null && (_scene is Scene.Play or Scene.Pause or Scene.Tools || MenuOverRun);
        string wanted = MusicWanted = _profile.MusicVolume <= 0 || Staged ? "" : "music_" + (inRun ? own!.Area.Id : MenuMap == 0 ? "menu" : _content.Maps[MenuMap].Id);
        (_audio.SoundLevel, _audio.MusicLevel) = (_profile.SoundVolume / 100f, _profile.MusicVolume / 100f);
        _audio.Update(_content, wanted, inRun && (_scene != Scene.Play || own!.Decision is not null || own.Entrance is { Waiting: true }), _delta);
    }

    /// <summary>The voice of each kind of power; the ones that never stop, such as the ice orbit, have none.</summary>
    private static string PowerSound(string behavior) => behavior switch
    {
        "arc" => "fire", "chain" or "virus" => "zap", "homing" or "drone" => "shot", "beam" => "beam", "boomerang" or "saw" => "throw",
        "nova" => "wave", "zone" or "vortex" or "compress" => "dark", "mines" or "rain" => "drop", _ => "",
    };

    /// <summary>Call after the steps of a frame.</summary>
    private void ListenToRun(Simulation sim)
    {
        PlayerState p = sim.Player;
        int kills = 0;
        foreach (PlayerState each in sim.Players) kills += each.Kills;
        bool same = _heard == sim;
        if (same && _stepTime > 0)
        {
            if (kills > _was.Kills) Play("kill");
            if ((p.Level, p.Xp) != (_was.Level, _was.Xp))
            {
                // Fragments picked up in a row climb the scale.
                _gems = _now - _gemAt < 0.7 ? Math.Min(_gems + 1, GemSteps.Length - 1) : 0;
                _gemAt = _now;
                Play("gem", GemSteps[_gems]);
            }
            if (p.Bits > _was.Bits) Play("coin");
            float low = (p.Monster.MaxHp + p.Stats["maxHp"]) * _content.Controls.VibrateLowLife;
            if (p.Hp < low && _was.Hp >= low && p.Hp > 0) Vibrate("alert");
            if (p.Hp > _was.Hp + 3 && _was.Hp > 0) Play("heal");
            if (p.Stage > _was.Stage) Play("evolve");
            if (p.RollTime > _was.Roll) Play("roll");
            if (p.UltCooldown > _was.Ult + 1) Play("ult_" + sim.Ult.Kind);
            for (int i = 0; i < Math.Min(p.Powers.Count, _timers.Count); i++)
                if (p.Powers[i].Timer > _timers[i] + 0.02f && PowerSound(p.Powers[i].Def.Behavior) is { Length: > 0 } voice) Play(voice);
            if (p.Coin != CoinSide.None && p.CoinTime > _coinWas) Play("flip");
            foreach (Area area in sim.Areas)
            {
                // Heard twice: when the floor is marked and when the blow falls.
                float whole = area.Struck ? Game.Core.Systems.AreaSystem.ShownSeconds : area.Warning;
                if (area.Life < whole - _stepTime - 0.001f) continue;
                if (!area.Struck && area.Damage > 0 && area.Covers(p.Position)) Vibrate("alert");
                Play(area.Struck ? "blast" : "warn", 0, Math.Clamp(1.3f - Vector2.Distance(area.Position, p.Position) / 200, 0.3f, 1));
                if (area.Struck && !_profile.NoShake) _shake = MathF.Max(_shake, 0.2f);
            }
            foreach (Effect e in sim.Effects)
            {
                if (e.Kind is not (EffectKind.Blast or EffectKind.Cleave or EffectKind.Pose or EffectKind.Chop) || e.Life < e.Duration - _stepTime - 0.001f) continue;
                float far = Vector2.Distance(e.From, p.Position);
                if (e.Kind == EffectKind.Blast && far < 6 && e.Size < sim.Drops.BombRadius) continue; // the hero's own wave, which has its voice
                float strength = Math.Clamp(1.2f - far / 160, 0.15f, 1);
                if (e.Kind != EffectKind.Blast)
                {
                    Play(e.Kind switch { EffectKind.Cleave => "cleave", EffectKind.Pose => "pose", _ => "chop" }, 0, strength);
                    continue;
                }
                // A strike of the sky sounds like the sky of its map.
                bool sky = sim.Event is { } happening && MathF.Abs(e.Size - happening.Radius) < 0.01f;
                Play(sky ? sim.Event!.Look switch { "storm" => "thunder", "judgement" => "pillar", "debris" => "crash", _ => "heal" } : "blast", 0, strength);
            }
        }
        _heard = sim;
        _was = (kills, p.Level, p.Xp, p.Bits, p.Stage, p.Hp, p.RollTime, p.UltCooldown);
        _coinWas = p.CoinTime;
        _timers.Clear();
        foreach (PowerSlot slot in p.Powers) _timers.Add(slot.Timer);
    }

    /// <summary>The sound of a message of the run, if it has one.</summary>
    private void PlayMessage(Simulation sim, string key)
    {
        string name = key switch
        {
            "bossComing" => "boss",
            "format" or "survivalUp" or "challenge" or "siegeSoon" => "warn",
            "survival" or "siege" => "roar",
            "travel" => "level",
            "arrived" => "start",
            "bossFell" => "bossfell",
            "event" => sim.Event is { Strikes: > 0 } ? "warn" : "gift",
            "ultReady" or "ultUp" => "ultready",
            "objectiveDone" or "chestMsg" or "cleared" or "revived" or "rescued" => "gift",
            "node" or "backup" or "syncDone" or "overclockMsg" or "proxyMsg" or "stonksMsg" or "magnetMsg" or "turboMsg" or "frozenMsg" => "power",
            _ => "",
        };
        if (name != "") Play(name);
        if (key == "challenge") Vibrate("miniboss");
    }
}
