using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Plays the sounds and the tunes of assets/audio at the levels of content/sounds.json and content/audio.json.</summary>
public sealed class Audio : IDisposable
{
    /// <summary>How many times one sound can overlap itself.</summary>
    private const int Voices = 3;
    /// <summary>Decoding takes a moment, so the sounds are loaded over a few frames.</summary>
    private const int LoadsPerFrame = 3;

    private sealed class Clip
    {
        public readonly Sound[] Voices = new Sound[Audio.Voices];
        public int Next;
    }

    private readonly Dictionary<string, Clip> _clips = [];
    private readonly Dictionary<string, Music> _tunes = [];
    private readonly Dictionary<string, double> _last = [];
    private readonly HashSet<string> _lent = []; // tunes that the speaker has
    private readonly Queue<string> _toLoad = new();
    private ISpeaker? _speaker;
    private readonly Random _random = new(1);
    private bool _open, _silent;
    private string _tune = "";
    private float _level;

    /// <summary>For automated checks: what the game asked to play, whether or not there is a device.</summary>
    public Action<string>? Asked { get; set; }
    /// <summary>The tune now playing, or about to.</summary>
    public string Tune => _tune;

    /// <summary>Seconds into the tune now playing, from the sound itself, or -1 when nothing is heard.</summary>
    public double Position => !_open || _silent || _tune == "" || _level <= 0 ? -1 : _speaker is { } s ? s.PositionOf(_tune)
        : _tunes.TryGetValue(_tune, out Music music) && Raylib.IsMusicStreamPlaying(music) ? Raylib.GetMusicTimePlayed(music) : -1;

    /// <summary>The volumes that the person chose, from 0 to 1.</summary>
    public float SoundLevel { get; set; } = 1;
    public float MusicLevel { get; set; } = 1;

    /// <summary>For the speed test: how the sound is played, and what was lost of it so far (-1 when it is not known).</summary>
    public string About => !_open ? "fechado" : _speaker is { } s ? $"separado do jogo, {s.About}" : _silent ? "sem aparelho" : "junto com o jogo";
    public double Lost => _speaker?.Lost ?? -1;
    public double Clock => _speaker?.Clock ?? -1;

    /// <summary>Opens the device. A browser allows it only after a gesture.</summary>
    /// <param name="speaker">What the host has in place of raylib.</param>
    public void Open(Content content, ISpeaker? speaker = null)
    {
        if (_open) return;
        _open = true;
        if (speaker?.Open() == true) { _speaker = speaker; LoadAll(content); return; }
        OpenRaylib(content);
    }

    private void OpenRaylib(Content content)
    {
        // Room for a slow frame: the tunes are fed once per drawn frame.
        Raylib.SetAudioStreamBufferSizeDefault(8192);
        Raylib.InitAudioDevice();
        if (_silent = !Raylib.IsAudioDeviceReady()) return; // raylib crashes on sounds without a device
        LoadAll(content);
    }

    private void LoadAll(Content content)
    {
        // The touch that opened the device wants its answer now; the rest can wait.
        foreach (string id in SoundDef.OfPanel) Load(id);
        foreach (SoundDef s in content.Sounds) if (!s.IsMusic && !_clips.ContainsKey(s.Id)) _toLoad.Enqueue(s.Id);
    }

    private void Load(string id)
    {
        if (_speaker is not null) { Lend(id); return; }
        Sound sound = Raylib.LoadSound($"assets/audio/{id}.ogg");
        if (!Raylib.IsSoundValid(sound)) return; // the page puts an empty file where one did not arrive
        var clip = new Clip();
        clip.Voices[0] = sound;
        for (int v = 1; v < Voices; v++) clip.Voices[v] = Raylib.LoadSoundAlias(clip.Voices[0]);
        _clips[id] = clip;
    }

    private void Lend(string id)
    {
        string path = $"assets/audio/{id}.ogg";
        byte[] file = File.Exists(path) ? File.ReadAllBytes(path) : [];
        if (file.Length > 0) _speaker!.Load(id, file); // the page puts an empty file where one did not arrive
    }

    /// <param name="step">Semitones up or down.</param>
    /// <param name="strength">A share of the usual volume.</param>
    public void Play(Content content, string id, double now, float step = 0, float strength = 1)
    {
        SoundDef def = content.Sound(id);
        if (_last.TryGetValue(id, out double last) && now - last < def.Gap && now >= last) return;
        _last[id] = now;
        Asked?.Invoke(id);
        float volume = Math.Clamp(def.Volume * content.Audio.Sounds * SoundLevel * strength, 0, 1), rate = MathF.Pow(2, (step + (_random.NextSingle() * 2 - 1) * def.Pitch) / 12);
        if (_speaker is { } speaker) { speaker.Play(id, volume, rate); return; }
        if (!_clips.TryGetValue(id, out Clip? clip)) return;
        Sound voice = clip.Voices[clip.Next = (clip.Next + 1) % Voices];
        Raylib.SetSoundVolume(voice, volume);
        Raylib.SetSoundPitch(voice, rate);
        Raylib.PlaySound(voice);
    }

    /// <summary>Once per frame: loads what is missing, feeds the tune and fades from one to the next. Empty means silence.</summary>
    /// <param name="low">Something is open over the run, so the tune steps back.</param>
    public void Update(Content content, string wanted, bool low, float seconds)
    {
        if (_speaker is { Broken: true }) { _speaker = null; _lent.Clear(); _toLoad.Clear(); OpenRaylib(content); }
        if (!_open || _silent) { _tune = wanted; return; }
        for (int i = 0; i < LoadsPerFrame && _toLoad.TryDequeue(out string? id); i++) Load(id);

        float fade = seconds / Math.Max(0.05f, content.Audio.Fade);
        if (_tune != wanted && (_lent.Contains(_tune) || _tunes.ContainsKey(_tune)) && _level > 0)
        {
            _level = Math.Max(0, _level - fade * 2);
            Set(_tune);
            if (_level > 0) return;
            if (_speaker is { } speaker) { speaker.Drop(_tune); _lent.Remove(_tune); }
            else Raylib.StopMusicStream(_tunes[_tune]);
        }
        if (_tune != wanted) (_tune, _level) = (wanted, 0);
        if (wanted == "") return;
        if (_speaker is not null) { if (_lent.Add(wanted)) Lend(wanted); }
        else
        {
            if (!_tunes.TryGetValue(wanted, out Music music)) _tunes[wanted] = music = Raylib.LoadMusicStream($"assets/audio/{wanted}.ogg");
            if (!Raylib.IsMusicValid(music)) return;
            if (!Raylib.IsMusicStreamPlaying(music)) Raylib.PlayMusicStream(music);
        }
        float goal = low ? Math.Clamp(content.Audio.Low, 0, 1) : 1;
        _level = _level < goal ? Math.Min(goal, _level + fade) : Math.Max(goal, _level - fade);
        Set(wanted);

        void Set(string id)
        {
            float volume = Math.Clamp(_level * content.Sound(id).Volume * content.Audio.Music * MusicLevel, 0, 1);
            if (_speaker is { } speaker) { speaker.Tune(id, volume); return; }
            Raylib.SetMusicVolume(_tunes[id], volume);
            Raylib.UpdateMusicStream(_tunes[id]);
        }
    }

    public void Dispose()
    {
        if (!_open || _speaker is not null) return;
        foreach (Clip clip in _clips.Values)
        {
            for (int v = 1; v < Voices; v++) Raylib.UnloadSoundAlias(clip.Voices[v]);
            Raylib.UnloadSound(clip.Voices[0]);
        }
        foreach (Music music in _tunes.Values) if (Raylib.IsMusicValid(music)) Raylib.UnloadMusicStream(music);
        Raylib.CloseAudioDevice();
        _open = false;
    }
}
