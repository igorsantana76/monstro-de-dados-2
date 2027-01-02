using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Game.Core;
using Game.Core.Net;
using Raylib_cs;

namespace Game.Engine;

public enum Scene { Title, Select, Play, Pause, Result, Shop, Missions, Options, Controls, Setup, FirstFit, Save, Keys, Graphics, Advanced, Lens, Tune, Sets, Others, Tools, MapSelect, Online, Room, Begin, Comics, Comic, Collection }

/// <summary>The whole app. The platform entry point owns the loop and calls <see cref="Frame"/>.</summary>
public sealed partial class GameApp : IDisposable
{
    private const int MaxCatchUpSteps = 5;
    private static readonly Color Background = new(12, 14, 34, 255);

    private readonly FixedStep _clock = new(Simulation.StepSeconds, MaxCatchUpSteps);
    private readonly InputReader _input = new();
    private readonly DebugStats _stats = new();
    private readonly Atlas _atlas;
    private Stage _stage;
    private Stage? _stageB;
    private readonly RenderTexture2D[] _splitFlat = new RenderTexture2D[2];
    private bool _drawingSplitView;
    private int _splitViewLocal = -1;
    private int _drawWorldPass;
    private readonly GameFont _font;
    private readonly Ui _ui;
    private readonly Platform _platform;
    private Content _content = null!;

    /// <summary>For automated checks: the run being played.</summary>
    public Simulation? Run => _sim;
    private bool _simOfRoom; // the co-op room owns it
    private Scene _scene = Scene.Title;
    private RenderTexture2D _target;
    private PixelViewport _view;
    private ulong _seed;
    private bool _debug, _moved;
    private int _monster, _map, _difficulty;
    private double _now, _messageUntil;
    private string _message = "";
    private readonly double[] _decisionOpenedAt = new double[CoopSession.MaxPlayers];
    private readonly bool[] _banningLocal = new bool[CoopSession.MaxPlayers];
    private int _lastHurtSound, _earned, _runGold;
    private float _shake, _delta;
    private ThemeDef _theme = null!;
    private readonly ISaveStore _store;
    private Profile _profile;
    private bool _confirmReset;
    private Workers _workers = null!;
    private ICpuAffinity? _affinity;
    private CpuTopology? _topology;
    private CoreAssignment? _corePlan;
    private bool _pinCores, _mainPinned;

    /// <summary>Threads in the group, counting the main one; 1 disables workers.</summary>
    public int WorkerThreads => _workers.Threads;
    public int[] WorkerCores => _workers.GetWorkerCores();

    /// <summary>Requires an open raylib window.</summary>
    public GameApp(ulong seed, ISaveStore store, Platform? platform = null)
    {
        _platform = platform ?? new Platform();
        _store = store;
        string? saved = store.Load();
        if (Profile.StartsOver(saved)) store.Keep(saved!);
        _profile = Profile.Parse(saved);
        // A console is always the same, so it starts with what is known to be right for it, and the person may change it (asked for by Igor).
        if (_platform.Preset is { } preset && _profile is { FitTries: 0, Quality: Profile.DefaultQuality, Resolution: 100, Looks.Count: 0 })
            (_profile.Quality, _profile.MaxFps, _profile.FitTries) = (preset.Level, preset.Fps, Profile.Fitted);
        if (_profile.MaxFps == Profile.NoFps) _profile.MaxFps = FramePacer.Default(_platform.Touch);
        _seed = seed % 1_000_000;
        OpenContent();
        if (_platform.TouchSide >= _content.Graphics.LargeTablet) _platform.Compact = true;
        UseProfile();
        _pinCores = ResolvePinCores();
        if (_pinCores && _platform.Affinity is { } affinity)
        {
            _affinity = affinity;
            try { _topology = affinity.Topology(); }
            catch (Exception) { _topology = null; }
            if (_topology is null || _topology.PhysicalCount == 0)
            {
                _topology = null;
                _affinity = null;
            }
        }
        int threadCount = ResolveThreads(_topology);
        if (_affinity is not null && _topology is not null)
        {
            _corePlan = CpuPlacement.Assign(_topology, threadCount);
            threadCount = _corePlan.Threads;
        }
        Func<int, bool>? pinCpu = _affinity is null ? null : _affinity.Pin;
        _workers = threadCount <= 1
            ? Workers.None
            : new Workers(threadCount, currentCore: _platform.CurrentCore, pinCpu: pinCpu, workerCpus: _corePlan?.WorkerCpus);
        PinMain();
        _icons = new Atlas(_platform.DataFile("assets/sprites/icons.json"));
        _atlas = new Atlas(_platform.DataFile("assets/sprites/atlas.json"));
        _font = new GameFont();
        _versionFont.Fit(1, VersionScale);
        _ui = new Ui(_font);
        LoadLogo();
        _stage = new Stage(new ModelLibrary(_platform.DataFile("assets/models/models.json")), _workers)
        {
            MinPoses = _platform.ThreadsMinPoses ?? _content.Graphics.ThreadsMinPoses,
        };
        _theme = _content.Themes[0];
        LoadModels();
        UpdateViewport();
        ChooseQuality();
        _invited = _platform.Transport is null ? "" : _platform.InvitedRoom;
        _invitedSecret = _platform.Transport is null ? "" : _platform.InvitedSecret;
        if (_invited == "" && _platform.Transport is not null && _platform.RememberedRoom(out string keptRoom, out string keptSecret, out bool keptHost))
        {
            _pendingRoom = keptRoom;
            _pendingSecret = keptSecret;
            _pendingHost = keptHost;
        }
        if (_invited != "" || _pendingRoom != "") _scene = Scene.Online;
        // Before anything else, also before the room of an invitation.
        if (SetupDue) OpenSetup(_scene);
        _input.Expect(_platform.Touch);
        _input.Over = at => OverPanel(InWindow(at));
        if (_platform.FitsGraphics && FitDue) OpenFirstFit(_scene);
    }

    /// <summary>CPU affinity feature flag: CLI measurement override, then graphics.json; off on the browser.</summary>
    private bool ResolvePinCores()
    {
        if (OperatingSystem.IsBrowser()) return false;
        if (_platform.PinCoresOverride is { } forced) return forced;
        return _platform.PinCoresByDefault || _content.Graphics.ThreadsPinCores;
    }

    private void PinMain()
    {
        if (_affinity is null || _corePlan is null) return;
        try { _mainPinned = _affinity.Pin(_corePlan.MainCpu); }
        catch (Exception) { _mainPinned = false; }
    }

    /// <summary>How many threads the workers use, counting the main one: CLI/stress override, then settings, then automatic.</summary>
    private int ResolveThreads(CpuTopology? pinnedTopology)
    {
        if (OperatingSystem.IsBrowser()) return 1;
        int max = Math.Max(1, _platform.MaxThreads);
        int automatic = pinnedTopology is null ? _platform.AutomaticThreads : CpuPlacement.AutomaticThreads(pinnedTopology);
        if (_platform.ThreadsOverride is { } forced) return Math.Clamp(forced, 1, max);
        if (_profile.Threads == 1) return 1;
        if (_profile.Threads == 0) return Math.Clamp(automatic, 1, max);
        int setting = _content.Graphics.Threads;
        if (setting == 1) return 1;
        if (setting >= 2) return Math.Clamp(setting, 2, max);
        if (!_platform.AutomaticThreadsByDefault) return 1;
        return Math.Clamp(automatic, 1, max);
    }

    /// <summary>Affinity details for the stress report.</summary>
    public string AffinityReport()
    {
        if (!_pinCores) return "Afinidade: desligada (o sistema escolhe os nucleos)";
        if (_affinity is null || _topology is null || _corePlan is null)
            return "Afinidade: pedida, mas este aparelho nao informou os nucleos; seguiu sem prender";
        int[] seen = _workers.GetWorkerCores();
        int mainNow = _platform.CurrentCore();
        return string.Create(CultureInfo.InvariantCulture,
            $"Afinidade: ligada | topologia: {_topology.PhysicalCount} fisicos / {_topology.LogicalCount} logicos | CPUs permitidas: [{string.Join(", ", _topology.AllowedCpus)}] | principal planejada: {_corePlan.MainCpu} (prendida: {(_mainPinned ? "sim" : "nao")}, vista agora: {mainNow}) | workers planejados: [{string.Join(", ", _corePlan.WorkerCpus)}] | workers vistos: [{string.Join(", ", seen)}]");
    }

    /// <summary>Minimum enemies per step for the parallel push on this platform.</summary>
    private int MinSeparationEnemies => _platform.ThreadsMinEnemies ?? _content.Graphics.ThreadsMinEnemies;

    /// <summary>0 = Automático, 1 = Desligado, for the menu and the current setting.</summary>
    private int ThreadsChoice => _profile.Threads >= 0 ? _profile.Threads : (_content.Graphics.Threads == 1 ? 1 : 0);

    /// <summary>Pointer events from a host that does not rely on raylib for them. Phase: 0 down, 1 move, 2 up, 3 the mouse passing with no button down.</summary>
    /// <param name="mouse">It is the mouse and not a finger.</param>
    public void Pointer(int phase, float x, float y, double nowSeconds, int id = 0, bool mouse = false)
    {
        _input.External = true;
        _input.Hover = mouse ? new Vector2(x, y) : null;
        if (phase == 3) return;
        if (phase == 0) _input.Down(id, new Vector2(x, y), nowSeconds, mouse);
        else if (phase == 1) _input.Drag(id, new Vector2(x, y));
        else _input.Up(id, nowSeconds);
    }

    /// <summary>Lets the host send every touch and mouse event itself, instead of raylib's mouse.</summary>
    public void UseExternalPointer() => _input.External = true;

    /// <summary>Starts a run at once, for automated checks.</summary>
    public void AutoStart(int monster, bool autopilot, int map = 0, int difficulty = 0)
    {
        _monster = monster;
        _map = map;
        _difficulty = difficulty;
        StartRun(autopilot);
    }

    private string[]? _gallery;
    private string _galleryAction = "move";
    private float _galleryYaw, _gallerySize;

    /// <summary>For checking art: shows only the named models, in rows, playing one action.</summary>
    public void Gallery(string[] models, string action, float yaw, float size) => (_gallery, _galleryAction, _galleryYaw, _gallerySize) = (models, action, yaw, size);

    private void DrawGallery(string[] models)
    {
        int columns = Math.Max(1, (int)(_view.Width / (_gallerySize * 1.1f)));
        float step = _view.Width / (float)columns;
        _stage.Camera(Vector3.Zero, _view.Width, 38, 0, 20);
        for (int i = 0; i < models.Length; i++)
        {
            string[] name = models[i].Replace('+', ',').Split(':');
            Model3D body = _stage.Models.Get(name[0]);
            Matrix4x4 world = Matrix4x4.CreateRotationY(_galleryYaw);
            world.Translation = _stage.OnScreen(new((i % columns + 0.5f) * step, (i / columns + 0.85f) * _gallerySize), 40);
            // e_skeleton:Arms+Head:Vest+Boots:3 is one without arms and head, in vest and boots of level 3.
            if (name.Length == 4 && Enum.TryParse(name[1], out Lost lost) && Enum.TryParse(name[2], out Worn worn))
            {
                _bones.Draw(_stage, new Frame { Lost = lost, Worn = worn, Level = byte.Parse(name[3]), Size = 2 }, world, Held + i * 0.13f, Look.Plain);
                continue;
            }
            Play play = new(body.Clip(_galleryAction, body.Clips.ContainsKey("move") ? "move" : "idle"), Held + i * 0.13f, 1);
            _stage.Add(body, world, [play, new Play(body.Clips.GetValueOrDefault("always"), Held, 1, true)], Look.Plain);
        }
    }

    private float AnimationStep => _content.Graphics.AnimationStep / 1000f;

    /// <summary>The animation frame that bodies outside a run are showing.</summary>
    private float Held => AnimationClock.Hold((float)_now, AnimationStep);

    /// <summary>For automated checks: opens a menu screen.</summary>
    public void Open(string scene)
    {
        // "Comic:nevi", "Collection:looks" or "Collection:pet" say also what is open in it.
        string[] parts = scene.Split(':');
        (_optionsOverRun, _scene, _controlsWide) = (false, Enum.Parse<Scene>(parts[0], ignoreCase: true), HeldWide);
        if (_scene == Scene.Comic && parts.Length > 1) _comic = parts[1];
        if (_scene == Scene.Collection) (_dressing, _collectionTab) = (_content.Monsters[_monster].Id, Math.Max(0, Array.IndexOf(CollectionTabs, parts[^1])));
        // The end of the run that is being played, as it is now.
        if (_scene == Scene.Result && _sim is { } sim) FinishRun(sim);
    }

    /// <summary>For automated checks: runs the simulation ahead, taking the first card each time.</summary>
    public void FastForward(float seconds, bool stopAtDecision = false)
    {
        if (_sim is null) return;
        for (int i = 0; i < seconds * 60 && _sim.Outcome == Outcome.Running; i++)
        {
            if (_sim.Decision is not null) { if (stopAtDecision) return; _sim.Choose(0); }
            _sim.GoOnPlaying();
            _sim.Step(default);
        }
    }

    /// <summary>For automated checks: takes the hero to the first structure of a kind, or with "kind:120" to a free place this far from it.</summary>
    public void Visit(string kind)
    {
        if (kind.Split(':') is [var name, var far] && _sim is { } run && run.Map.Structures.Find(s => s.Kind == Enum.Parse<StructureKind>(name, true)) is { } goal)
        {
            for (int k = 0; k < 64; k++)
            {
                float a = MathF.PI / 2 + k * MathF.Tau / 64;
                Vector2 at = goal.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * float.Parse(far, System.Globalization.CultureInfo.InvariantCulture);
                if (at.X < 40 || at.Y < 40 || at.X > Map.Pixels - 40 || at.Y > Map.Pixels - 40 || run.Map.Blocked(at, 8)) continue;
                run.Player.Position = run.Player.Previous = at;
                run.Player.Field.Build(run.Map, at);
                return;
            }
        }
        if (_sim is { } sim && !kind.Contains(':') && sim.Map.Structures.Find(s => s.Kind == Enum.Parse<StructureKind>(kind, true)) is { } there)
            sim.Player.Position = sim.Player.Previous = there.Position + new System.Numerics.Vector2(4, 30);
    }

    /// <summary>For automated checks: the bosses of the map, and some minibosses.</summary>
    public void CallBosses(int minibosses)
    {
        if (_sim is not { } sim) return;
        sim.CheatBoss();
        for (int i = 0; i < minibosses; i++) Game.Core.Systems.SpawnSystem.SpawnNear(sim, _content.EnemyIndex(sim.Area.Miniboss), miniboss: true);
        sim.Commands.Playback(sim.World);
    }

    /// <summary>For automated checks: calls the bosses as the portal does, this long ago.</summary>
    public void BringBosses(float seconds)
    {
        _sim?.CheatBoss(now: false);
        FastForward(seconds);
    }

    /// <summary>For automated checks: how many triangles the last picture of the scene had.</summary>
    public int Triangles => _stage.Triangles;

    /// <summary>For pictures and automated checks: the hero at this place of the map, "x,y".</summary>
    public void PutHero(string place)
    {
        float[] at = [.. place.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture))];
        if (_sim is { } sim) sim.Player.Position = sim.Player.Previous = new System.Numerics.Vector2(at[0], at[1]);
    }

    /// <summary>For automated checks: begins an event of the timeline (waves.json), some seconds ago.</summary>
    public void StartWave(string id, float seconds)
    {
        if (_sim is not { } sim) return;
        sim.Immortal = true;
        Game.Core.Systems.WaveSystem.Begin(sim, _content.Waves.First(w => w.Id == id));
        FastForward(seconds);
    }

    /// <summary>For automated checks: begins an event of the map, well into its course.</summary>
    public void StartEvent(string id)
    {
        if (_sim is not { } sim) return;
        Game.Core.Systems.EventSystem.Begin(sim, _content.Events.First(e => e.Id == id));
        FastForward(5.6f);
    }

    /// <summary>Browsers only allow sound after a user gesture, so audio opens on demand.</summary>
    public void StartAudio() => _audio.Open(_content, _platform.Speaker);

    /// <summary>Call when the window or tab loses or regains attention.</summary>
    public void ClearInput()
    {
        _input.Clear();
        _clock.Reset();
        // Friends do not stop because this phone looked away.
        if (_scene == Scene.Play && !InCoop && !Staged) _scene = Scene.Pause;
    }

    private void StartRun(bool autopilot = false)
    {
        _map = Math.Clamp(_map, 0, _content.Maps.Length - 1);
        _monster = Math.Clamp(_monster, 0, _content.Monsters.Length - 1);
        (_profile.LastMonster, _profile.LastMap, _profile.LastDifficulty) = (_monster, _map, _difficulty);
        Persist();
        Begin(new Simulation(_content, [Alone()], _seed, _map, _difficulty, 0, _workers, MinSeparationEnemies) { Idle = autopilot, Cheers = true });
        if (!_platform.DevTools) NewSeed(); // with no seed to choose, the next run must not be the same map
    }

    private void NewSeed() => _seed = (_seed * 7919 + (ulong)(_now * 1000) + 1) % 1_000_000;

    private void Persist() => _store.Save(_profile.Serialize());

    private void Begin(Simulation sim)
    {
        LeaveRoom();
        _sim?.Dispose();
        _simOfRoom = false;
        Show(sim);
    }

    /// <summary>Puts a run on the screen.</summary>
    private void Show(Simulation sim)
    {
        _sim = sim;
        (_asked, _played) = (null, null);
        Array.Clear(_banningLocal);
        Array.Clear(_decisionOpenedAt);
        ResetAllReveals();
        _scene = Scene.Play;
        _moved = _falling = _feasting = _leaving = false;
        _message = "";
        Array.Fill(_answeredSeat, -1);
        _shake = 0;
        _runLog.Clear();
        ResetJourney(sim);
        _particles.Clear();
        Array.Clear(_animals);
        ResetChase();
        ResetThumb();
        ResetGoal();
        ResetTrail();
        _looks = [.. sim.Players.Select(_ => new HeroLook())];
        _clock.Reset();
        StopSkip();
    }

    private readonly FramePacer _pacer = new();
    private int _limit = -1;

    /// <summary>The chosen frame rate; the speed test and the trial of graphics run without one.</summary>
    private int Rate => _speedTest.Running ? _speedTest.Fps ?? FramePacer.Unlimited : _pilot.Testing ? FramePacer.Unlimited
        : Skipping && _scene == Scene.Play ? Math.Clamp(_content.Tools.SkipFps, 5, 60) : _profile.MaxFps;
    private readonly ClockGuard _guard = new();

    /// <summary>Someone chose a frame rate, or a test did.</summary>
    private void SetFps(int choice)
    {
        (_profile.MaxFps, _profile.FpsFell) = (choice, false);
        _guard.Reset();
        Persist();
    }

    /// <summary>A clock that does worse than the usual one gives way to it (decision 84).</summary>
    private void WatchClock(float seconds)
    {
        if (_scene != Scene.Play || Staged || _speedTest.Running || _pilot.Testing || Skipping || !_guard.Trying && Pace == ClockKind.Page) return;
        int choice = _profile.MaxFps;
        if (!_guard.Update(seconds, FramePacer.Limit(choice, Refresh) is var most && most < 60 ? most : 60)) return;
        _profile.MaxFps = 60;
        _profile.FpsFell = true;
        Persist();
    }

    /// <summary>What the page should draw by, for the chosen frame rate.</summary>
    public ClockKind Pace => _guard.Trying ? ClockKind.Page : FramePacer.Clock(Rate, _platform.HoldsClock && _platform.ScreenClock);

    /// <summary>The most pixels for the short side of the picture, 0 for all that the screen has. A phone's screen has more than an eye can tell apart, and an upright one pays for them in every frame.</summary>
    public int MostPixels => _platform.Touch ? _content.Graphics.TouchPixels : 0;

    /// <summary>The page calls this at every refresh of the screen, whether or not it draws.</summary>
    public void Refreshed(double nowSeconds) => _meter.Tick(nowSeconds);

    /// <summary>Draws one frame, unless the chosen frame rate says it is too soon. False when nothing was drawn.</summary>
    public bool Frame(double nowSeconds)
    {
        if (_stress is not null) return StressFrame(nowSeconds);
        _workers.Join();
        int limit = FramePacer.Limit(Rate, Refresh);
        if (OperatingSystem.IsBrowser())
        {
            // A new size clears the canvas, so that frame is always drawn. With the most of the screen every call is a refresh of the screen.
            bool resized = Fit() != _view;
            if (!_pacer.Due(nowSeconds, Rate == FramePacer.Screen ? int.MaxValue : limit) && !resized) return false;
        }
        else if (limit != _limit) Raylib.SetTargetFPS((_limit = limit) == int.MaxValue ? 0 : limit);
        long started = Stopwatch.GetTimestamp();
        float took = (float)Math.Max(0, nowSeconds - _now);
        _delta = MathF.Min(took, 0.1f);
        _now = nowSeconds;
        _stepTime = 0;
        UpdateViewport();
        WatchFiles();
        InputSnapshot rawInput = ReadInput(nowSeconds);
        BeginCoopFrame();
        // Who joins the room does it before the menu sees the button, or the one that joins would also press what is lit, or go back.
        if (_scene == Scene.Room && _coop is { Stage: CoopStage.Lobby } lobby) { SyncLocalRoom(lobby); PickSeats(lobby); }
        if (InCoop)
        {
            SyncLocalRoom(_coop!);
            UpdateSplitCameras();
            // Alone on the device, everything in the hands is of the same person.
            int owner = LocalSeatSource(0);
            if (_coop!.LocalCount == 1) { }
            else if (owner < 0) rawInput = _input.LocalInput;
            else if (_padSwallow.Contains(owner) || PadFor(owner) is null) rawInput = default;
        }
        InputSnapshot input = Steer(rawInput);
        BeginDevices();
        _tapHeard = false;

        AdvanceCoop(input);
        int elapsed = _clock.Advance(nowSeconds);
        int steps = elapsed * (_scene == Scene.Play ? _speed : 1);
        if (_scene == Scene.Play && Skipping && _sim is { } skipping)
        {
            long left = _skipUntil - skipping.StepCount;
            if (left <= 0) { StopSkip(); steps = elapsed * _speed; }
            else steps = (int)Math.Min(left, (long)elapsed * Math.Clamp(_content.Tools.SkipSpeed, 1, 200));
        }
        if (InCoop) steps = _coopSteps;
        _stage.AnimationStep = AnimationStep;
        CalibrateGraphics();
        if (Probe is { } probe) { probe.Clear(); (probe.View, probe.Gamepad, probe.Scene, probe.Panel, probe.World) = (_view, _input.Gamepad, _scene, _target.Texture, _stage.Image); }
        _drawWorldPass = 0;
        if (SplitPlayNow)
        {
            DrawSplitFrame(started, took, nowSeconds, input, steps);
            return true;
        }
        bool covered = _scene == Scene.FirstFit;
        // The flat layer is drawn first, over nothing; bodies are only collected and drawn afterwards.
        Raylib.BeginTextureMode(_target);
        Raylib.ClearBackground(Color.Blank);
        // Soft letter edges need the layer to keep true opacity: colours are stored multiplied by it.
        Rlgl.SetBlendFactorsSeparate(Rlgl.SRC_ALPHA, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.ONE, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.FUNC_ADD, Rlgl.FUNC_ADD);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        // A camera and not Rlgl.Scalef, which the web build cannot call.
        Raylib.BeginMode2D(new Camera2D { Zoom = _view.Scale });
        if (_scene != Scene.Title) _star = -1;
        if (_gallery is { } models) DrawGallery(models);
        else if (_writing is { } typing) DrawTyping(typing);
        else switch (_scene)
        {
            case Scene.Title: DrawTitle(); break;
            case Scene.Select: DrawSelect(); break;
            case Scene.Play: PlayFrame(input, steps); break;
            case Scene.Pause: DrawPause(); break;
            case Scene.Result: DrawResult(); break;
            case Scene.Shop: DrawShop(); break;
            case Scene.Missions: DrawMissions(); break;
            case Scene.Options: DrawOptions(); break;
            case Scene.Controls: DrawControls(); break;
            case Scene.Setup: DrawSetup(); break;
            case Scene.FirstFit: DrawFirstFit(); break;
            case Scene.Save: DrawSave(); break;
            case Scene.Keys: DrawKeys(); break;
            case Scene.Graphics: DrawGraphics(); break;
            case Scene.Advanced: DrawAdvanced(); break;
            case Scene.Lens: DrawLens(); break;
            case Scene.Tune: DrawTune(); break;
            case Scene.Sets: DrawSets(); break;
            case Scene.Others: DrawOthers(); break;
            case Scene.Tools: DrawTools(); break;
            case Scene.MapSelect: DrawMapSelect(); break;
            case Scene.Online: DrawOnline(); break;
            case Scene.Room: DrawRoom(); break;
            case Scene.Begin: DrawBegin(); break;
            case Scene.Comics: DrawComics(); break;
            case Scene.Comic: DrawComic(); break;
            case Scene.Collection: DrawCollection(); break;
        }
        if (_scene == Scene.Play && !Staged || _platform.ShowsFps) DrawFps();
        AnswerTap();
        EndDevices();
        FillAtFirstTouch();
        PlayMusic();
        if (_debug && _scene == Scene.Play && !Staged)
        {
            _font.Draw(_stats.Line1, 4, _view.Height - (_view.Wide ? 24 : 90), Ui.Soft);
            _font.Draw(_stats.Line2, 4, _view.Height - (_view.Wide ? 13 : 79), Ui.Soft);
            _font.Draw(_stats.Line3, 4, _view.Height - (_view.Wide ? 35 : 68), Ui.Soft);
            DrawNetUsage();
        }
        Raylib.EndMode2D();
        Raylib.EndBlendMode();
        Raylib.EndTextureMode();
        _stage.Finish();
        int bodies = _sim?.World.Size ?? 0;
        PlayAhead(); // from here to the end of the frame nothing may look at the run
        double played = Stopwatch.GetElapsedTime(started).TotalSeconds;
        if (Probe is not { FlatOnly: true } && _speedTest.Load > 0) _stage.Render(_content.Graphics, _quality, _theme);

        Raylib.BeginDrawing();
        // The speed test makes the work heavier by drawing the same picture again.
        for (int again = Probe is { FlatOnly: true } ? 1 : _speedTest.Load; again > 1; again--)
        {
            PutOnScreen();
            Rlgl.DrawRenderBatchActive();
            _stage.Render(_content.Graphics, _quality, _theme);
        }
        PutOnScreen();
        TimeTrial(started);
        // Only now, when the frame was timed: what hides the test must not weigh on it.
        if (covered) DrawLoading();
        double cpu = Stopwatch.GetElapsedTime(started).TotalSeconds, chip = 0;
        if (_speedTest.Wait)
        {
            Rlgl.DrawRenderBatchActive();
            WaitForChip();
            chip = Stopwatch.GetElapsedTime(started).TotalSeconds - cpu;
        }
        DrawVersion();
        Raylib.EndDrawing();
        if (_speedTest.Update(_view, _stage.Size, _stage.Triangles, took, new FrameCost(played, cpu - played, chip), _trial is null == !_speedTest.Fight && (_trial is null || _warm <= 0),
            (_audio.Lost, _audio.Clock), () => $"{_platform.ScreenState}, atualiza {Refresh} Hz", nowSeconds) is { } report)
            _platform.Show(_content.Text("slowDone"), report);
        LogRun(took);
        WatchClock(took);
        _stats.Frame(nowSeconds, cpu, bodies, _view, _stage.Triangles, _stage.Size);
        return true;
    }

    /// <summary>The scene, then the panel over it.</summary>
    private void PutOnScreen()
    {
        Raylib.ClearBackground(Color.Black);
        Raylib.BeginScissorMode(_view.OffsetX, _view.OffsetY, _view.Width * _view.Scale, _view.Height * _view.Scale);
        (int width, int height) = _stage.Size;
        _stage.Show(new Rectangle(_view.OffsetX, _view.OffsetY, width * 100f / _stage.Percent, height * 100f / _stage.Percent), _quality.Smooth != 0);
        if (!_speedTest.Panel || PictureOnly) { Raylib.EndScissorMode(); return; }
        // Render textures are stored bottom-up, hence the negative source height.
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.DrawTexturePro(_target.Texture,
            new Rectangle(0, 0, _target.Texture.Width, -_target.Texture.Height),
            new Rectangle(_view.OffsetX, _view.OffsetY, _view.Width * _view.Scale, _view.Height * _view.Scale),
            Vector2.Zero, 0, Color.White);
        Raylib.EndBlendMode();
        Raylib.EndScissorMode();
    }

    /// <summary>Leaves words and buttons out, for the pictures of the first opening (assets/loading).</summary>
    public bool PictureOnly { get; set; }

    /// <summary>For previews: always takes the first card when a decision opens, so the run does not stop on it.</summary>
    public bool AutoChoose { get; set; }

    /// <summary>For HUD mockups: draws the scene without the flat HUD or the on-screen controls.</summary>
    public bool NoHud { get; set; }

    /// <summary>Saves the 3D scene without the panel over it, for the pictures of the first questions (assets/setup).</summary>
    public void SaveScene(string path)
    {
        Image picture = Raylib.LoadImageFromTexture(_stage.Image);
        Raylib.ImageFlipVertical(ref picture);
        Raylib.ExportImage(picture, path);
        Raylib.UnloadImage(picture);
    }

    /// <summary>For automated checks: where the hero is in the run on the screen, and whether cards wait for an answer.</summary>
    public Vector2? Hero => _sim?.Player.Position;
    /// <summary>For automated checks: as after a hit.</summary>
    public void Shake() => _shake = 0.9f;
    /// <summary>Where the bar under the hero is, in virtual pixels.</summary>
    public Vector2 HeroBar => _looks[_sim!.Local].BarAt;
    public bool ChaseShown => _stage.Chasing;
    public uint Checksum => _sim?.Checksum() ?? 0;
    /// <summary>The monster on the first screen, or -1 on any other.</summary>
    public int Star => _star;
    public bool CardsShown
    {
        get
        {
            if (_scene != Scene.Play || _sim is not { } sim) return false;
            int count = InCoop ? _coop!.LocalCount : 1;
            for (int local = 0; local < count; local++)
                if (SeatDecisionOpen(sim, local, out Decision decision) && RevealOf(local).Shown == decision && !RevealingAt(local)) return true;
            return false;
        }
    }

    /// <summary>For checks: one local seat's panel is past its draw and waiting for this seat.</summary>
    public bool CardsShownFor(int local)
    {
        if (_scene != Scene.Play || _sim is not { } sim) return false;
        return SeatDecisionOpen(sim, local, out Decision decision) && RevealOf(local).Shown == decision && !RevealingAt(local);
    }

    /// <summary>For automated checks: draws as if the window had this size.</summary>
    public (int Width, int Height)? PretendSize { get; set; }

    /// <summary>For automated checks: notes what each frame puts on the panel.</summary>
    public ScreenProbe? Probe { get => _ui.Probe; set => _ui.Probe = _font.Probe = _smallFont.Probe = _fpsFont.Probe = _titleFont.Probe = _jokeFont.Probe = value; }

    private PixelViewport Fit() => PretendSize is var (w, h) ? PixelViewport.Fit(w, h, InterfaceRoom) : PixelViewport.Fit(Raylib.GetRenderWidth(), Raylib.GetRenderHeight(), InterfaceRoom);

    /// <summary>A phone is held near and touched with a finger, so there everything is larger (asked for by Igor).</summary>
    private float InterfaceRoom => _platform.PretendRoom > 0 ? _platform.PretendRoom : _platform.Compact ? Math.Clamp(_content.Graphics.InterfaceRoom, 1, 3) : 1;

    private void UpdateViewport()
    {
        PixelViewport view = Fit();
        if (view == _view) return;
        bool newSize = view.Width != _view.Width || view.Height != _view.Height || view.Scale != _view.Scale;
        // The phone was turned: a finger still down belongs to the old layout.
        bool turned = view.Wide != _view.Wide, behind = ChaseView;
        _view = view;
        if (turned)
        {
            _input.Clear();
            _page = 0;
            // Each way up may have its own camera.
            if (ChaseView != behind) { ResetChase(); ResetThumb(); SendSplit(); }
        }
        if (!newSize) return;
        _font.Fit(view.Scale);
        GlyphSheet.Fit(view.Scale);
        if (_target.Id != 0) Raylib.UnloadRenderTexture(_target);
        _target = Raylib.LoadRenderTexture(view.Width * view.Scale, view.Height * view.Scale);
        Raylib.SetTextureFilter(_target.Texture, TextureFilter.Point);
    }

    public void Dispose()
    {
        _workers.Join();
        _audio.Dispose();
        Raylib.UnloadRenderTexture(_target);
        _stageB?.Dispose(false);
        _stage.Dispose();
        foreach (RenderTexture2D flat in _splitFlat) if (flat.Id != 0) Raylib.UnloadRenderTexture(flat);
        _atlas.Dispose();
        _icons.Dispose();
        foreach (Texture2D view in _setupViews) if (view.Id != 0) Raylib.UnloadTexture(view);
        DropSlides();
        Raylib.UnloadTexture(_logo);
        Raylib.UnloadShader(_logoShader);
        _font.Dispose();
        _versionFont.Dispose();
        _fpsFont.Dispose();
        _smallFont.Dispose();
        _titleFont.Dispose();
        _jokeFont.Dispose();
        LeaveRoom();
        CloseTrial();
        _sim?.Dispose();
        _workers.Dispose();
    }
}
