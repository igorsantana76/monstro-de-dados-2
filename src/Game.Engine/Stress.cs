using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

/// <summary>What the stress measurement runs: the busiest scene, with the number of enemies and limits chosen by the caller.</summary>
public sealed class StressOptions
{
    public int Enemies { get; init; } = 1000;
    public double WarmupSeconds { get; init; } = 2;
    public double Seconds { get; init; } = 5;
    /// <summary>Fixed number of measured frames/steps; 0 uses <see cref="Seconds"/>.</summary>
    public int Steps { get; init; }
    /// <summary>Rule steps in each frame: a console at 15 to 20 frames a second plays 3 or 4.</summary>
    public int RulesPerFrame { get; init; } = 1;
    /// <summary>Fixed warmup frames/steps before measuring; 0 uses <see cref="WarmupSeconds"/>.</summary>
    public int WarmupSteps { get; init; }
    /// <summary>Multiplier of the life of the enemies that the scene brings, to hold the crowd together.</summary>
    public float Health { get; init; } = 1000;
    public int Scale { get; init; } = 33;
    public int Quality { get; init; } = 1;
    public bool FreezeRules { get; init; }
    public bool WaitForChip { get; init; }
    /// <summary>Runs the rules and builds the scene in CPU, without OpenGL, to isolate the CPU cost.</summary>
    public bool NoRender { get; init; }
}

public sealed partial class GameApp
{
    private LoadScene? _stress;
    private StressOptions? _stressOptions;
    private readonly Stopwatch _stressClock = new();
    private readonly List<double> _stressFrames = [], _stressSim = [], _stressBegin = [], _stressWorld = [], _stressPose = [], _stressRender = [],
        _stressScreen = [], _stressChip = [], _stressSwap = [];
    private bool _stressMeasuring, _stressDone, _stressNoRender;
    private long _stressMeasureStart;
    private int _stressWarmFrames, _stressSteps, _stressQuality;
    private long _stressAllocStart;
    private int _stressGc0, _stressGc1, _stressGc2;
    private TimeSpan? _stressCpuStart;
    private double _stressLoadMs;

    public bool StressDone => _stressDone;
    public string StressReport { get; private set; } = "";

    public void StartStress(StressOptions options)
    {
        if (_stress is not null) throw new InvalidOperationException("stress already running");
        _stressOptions = options;
        _stressNoRender = options.NoRender;
        _stressQuality = Math.Clamp(options.Quality, 1, _content.Quality.Length);
        _profile.Quality = _stressQuality;
        _profile.Looks.Clear();
        _profile.Resolution = SceneScale.Nearest(options.Scale);
        _profile.MaxFps = FramePacer.Unlimited;
        _profile.FpsCorner = 0;
        (_profile.FitTries, _profile.FitVersion) = (Profile.Fitted, FitVersion);
        _scene = Scene.Play;
        _sim = null;
        long started = Stopwatch.GetTimestamp();
        MonsterDef monster = _content.Monsters[Math.Clamp(_profile.LastMonster, 0, _content.Monsters.Length - 1)];
        _stress = new LoadScene(_content, monster, options.Enemies, options.Health, _workers, MinSeparationEnemies);
        _stressLoadMs = Stopwatch.GetElapsedTime(started).TotalSeconds * 1000;
        _sim = _stress.Sim;
        _sim.ProfileSteps = true;
        if (options.NoRender) _profile.HideNumbers = true;
        _sim.ResetStepProfile();
        _looks = [.. _sim.Players.Select(_ => new HeroLook())];
        _particles = new Particles();
        Array.Clear(_animals);
        ResetChase();
        _shake = 0;
        _delta = Simulation.StepSeconds;
        _stepTime = 0;
        ChooseQuality();
        Raylib.SetTargetFPS(0);
        _stressFrames.Clear(); _stressSim.Clear(); _stressBegin.Clear(); _stressWorld.Clear(); _stressPose.Clear();
        _stressRender.Clear(); _stressScreen.Clear(); _stressChip.Clear(); _stressSwap.Clear();
        _stressWarmFrames = 0;
        _stressSteps = 0;
        _stressMeasuring = _stressDone = false;
        _stressClock.Restart();
    }

    private static (double Avg, double Median, double P95, double P99, double Max) Summarize(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return default;
        double[] sorted = [.. values];
        Array.Sort(sorted);
        double At(double q)
        {
            double pos = (sorted.Length - 1) * q;
            int a = (int)pos, b = Math.Min(sorted.Length - 1, a + 1);
            return sorted[a] + (sorted[b] - sorted[a]) * (pos - a);
        }
        double sum = 0;
        foreach (double v in sorted) sum += v;
        return (sum / sorted.Length, At(0.5), At(0.95), At(0.99), sorted[^1]);
    }

    private static string N(double value, int digits = 2) => value.ToString("0." + new string('#', digits), CultureInfo.InvariantCulture);

    private Action? _stressRules;
    /// <summary>Only while a stress is measured.</summary>
    private PartCosts? _costs;

    private void StressRules()
    {
        for (int i = 0; i < _stressOptions!.RulesPerFrame; i++) _stress!.Step();
    }

    private bool StressFrame(double nowSeconds)
    {
        if (_stress is null || _stressOptions is null) return false;
        StressOptions options = _stressOptions;
        LoadScene scene = _stress;
        bool warm = options.WarmupSteps > 0 ? _stressWarmFrames >= options.WarmupSteps : _stressClock.Elapsed.TotalSeconds >= options.WarmupSeconds;
        if (!_stressMeasuring && warm) { _workers.Join(); BeginStressMeasurement(); }
        bool recording = _stressMeasuring;
        long frameStart = Stopwatch.GetTimestamp();
        _now = nowSeconds;
        _delta = Simulation.StepSeconds;
        _stepTime = options.FreezeRules ? 0 : Simulation.StepSeconds;
        UpdateViewport();
        _costs?.Start();

        long mark = Stopwatch.GetTimestamp();
        bool ahead = PlaysAhead && !options.FreezeRules;
        if (ahead) _workers.Join(); // what is left of the steps that began with the last drawing
        else if (!options.FreezeRules) StressRules();
        long afterSim = Stopwatch.GetTimestamp();
        _costs?.Mark(PartCosts.Rules);

        long afterBegin, afterWorld, afterPose, afterRender, afterScreen, afterChip, frameEnd;
        _stage.AnimationStep = AnimationStep;
        _stage.Begin(_view, _quality, options.Scale);
        afterBegin = Stopwatch.GetTimestamp();
        _costs?.Mark(PartCosts.Begin);
        if (options.NoRender)
        {
            DrawWorld(scene.Sim, 1f);
            afterWorld = Stopwatch.GetTimestamp();
            _stage.Finish();
            afterPose = Stopwatch.GetTimestamp();
            _costs?.Mark(PartCosts.Poses);
            if (ahead) _workers.Start(_stressRules ??= StressRules);
            afterRender = afterScreen = afterChip = frameEnd = afterPose;
            Raylib.PollInputEvents();
        }
        else
        {
            Raylib.BeginTextureMode(_target);
            Raylib.ClearBackground(Color.Blank);
            Rlgl.SetBlendFactorsSeparate(Rlgl.SRC_ALPHA, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.ONE, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.FUNC_ADD, Rlgl.FUNC_ADD);
            Raylib.BeginBlendMode(BlendMode.CustomSeparate);
            Raylib.BeginMode2D(new Camera2D { Zoom = _view.Scale });
            DrawWorld(scene.Sim, 1f);
            Raylib.EndMode2D();
            Raylib.EndBlendMode();
            Raylib.EndTextureMode();
            afterWorld = Stopwatch.GetTimestamp();
            _stage.Finish();
            afterPose = Stopwatch.GetTimestamp();
            _costs?.Mark(PartCosts.Poses);

            if (ahead) _workers.Start(_stressRules ??= StressRules);
            _stage.Render(_content.Graphics, _quality, _theme);
            afterRender = Stopwatch.GetTimestamp();
            _costs?.Mark(PartCosts.Render);

            Raylib.BeginDrawing();
            PutOnScreen();
            afterScreen = Stopwatch.GetTimestamp();
            if (options.WaitForChip)
            {
                Rlgl.DrawRenderBatchActive();
                WaitForChip();
            }
            afterChip = Stopwatch.GetTimestamp();
            Raylib.EndDrawing();
            frameEnd = Stopwatch.GetTimestamp();
            _costs?.Mark(PartCosts.Screen);
        }

        if (recording)
        {
            double Per(long a, long b) => (b - a) * 1000.0 / Stopwatch.Frequency;
            _stressFrames.Add(Per(frameStart, frameEnd));
            _stressSim.Add(Per(mark, afterSim));
            _stressBegin.Add(Per(afterSim, afterBegin));
            _stressWorld.Add(Per(afterBegin, afterWorld));
            _stressPose.Add(Per(afterWorld, afterPose));
            _stressRender.Add(Per(afterPose, afterRender));
            _stressScreen.Add(Per(afterRender, afterScreen));
            _stressChip.Add(Per(afterScreen, afterChip));
            _stressSwap.Add(Per(afterChip, frameEnd));
            _stressSteps++;
            bool done = options.Steps > 0
                ? _stressSteps >= options.Steps
                : Stopwatch.GetElapsedTime(_stressMeasureStart, frameEnd).TotalSeconds >= options.Seconds;
            if (done && _stressFrames.Count > 0) FinishStress();
        }
        else
        {
            _stressWarmFrames++;
        }
        return true;
    }

    private void BeginStressMeasurement()
    {
        _stressMeasuring = true;
        _costs = new PartCosts();
        _stressMeasureStart = Stopwatch.GetTimestamp();
        _stressSteps = 0;
        _stressFrames.Clear(); _stressSim.Clear(); _stressBegin.Clear(); _stressWorld.Clear(); _stressPose.Clear();
        _stressRender.Clear(); _stressScreen.Clear(); _stressChip.Clear(); _stressSwap.Clear();
        _stress?.Sim.ResetStepProfile();
        _stressAllocStart = GC.GetAllocatedBytesForCurrentThread();
        _stressGc0 = GC.CollectionCount(0);
        _stressGc1 = GC.CollectionCount(1);
        _stressGc2 = GC.CollectionCount(2);
        _stressCpuStart = ProcessCpuTime();
    }

    /// <summary>CPU time of this process, or null where the platform does not offer that measure (the Switch).</summary>
    private static TimeSpan? ProcessCpuTime()
    {
        try
        {
            using Process process = Process.GetCurrentProcess();
            return process.TotalProcessorTime;
        }
        catch (PlatformNotSupportedException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private void FinishStress()
    {
        if (_stress is null || _stressOptions is null || _stressDone) return;
        StressOptions options = _stressOptions;
        bool ahead = PlaysAhead && !options.FreezeRules;
        _workers.Join();
        _stressDone = true;
        _stress.Sim.ProfileSteps = false;
        long measureEnd = Stopwatch.GetTimestamp();
        double wall = (measureEnd - _stressMeasureStart) / (double)Stopwatch.Frequency;
        int frames = _stressFrames.Count;
        double fps = wall > 0 ? frames / wall : 0;
        long allocNow = GC.GetAllocatedBytesForCurrentThread();
        int gc0 = GC.CollectionCount(0) - _stressGc0, gc1 = GC.CollectionCount(1) - _stressGc1, gc2 = GC.CollectionCount(2) - _stressGc2;
        TimeSpan? cpuEnd = ProcessCpuTime();
        double? cpuPct = _stressCpuStart is { } cpuStart && cpuEnd is { } cpuNow && wall > 0
            ? (cpuNow - cpuStart).TotalSeconds / wall * 100 : null;
        string cpu = cpuPct is { } pct ? $"{N(pct, 1)}%" : "indisponivel";

        var frame = Summarize(_stressFrames);
        var sim = Summarize(_stressSim);
        var begin = Summarize(_stressBegin);
        var world = Summarize(_stressWorld);
        var pose = Summarize(_stressPose);
        var render = Summarize(_stressRender);
        var screen = Summarize(_stressScreen);
        var chip = Summarize(_stressChip);
        var swap = Summarize(_stressSwap);
        int alive = _stress!.Sim.World.CountEntities(in GridSystem.Enemies);
        int entities = _stress!.Sim.World.Size;
        (int sw, int sh) = _stage.Size;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== MEDICAO DE STRESS ===");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Data: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC | SO: {RuntimeInformation.OSDescription} | .NET {Environment.Version} | {RuntimeInformation.ProcessArchitecture} | threads logicos: {Environment.ProcessorCount} | threads do jogo: {_workers.Threads}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Stress: inimigos {options.Enemies} | passos fixos {options.Steps} | aquecimento {options.WarmupSteps} passos | threads pedidos {_workers.Threads}"));
        sb.AppendLine(AffinityReport());
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Janela: {Raylib.GetRenderWidth()}x{Raylib.GetRenderHeight()} | cena 3D: {sw}x{sh} | qualidade: {_quality.Name} ({_content.Quality[_stressQuality - 1].Id}) | escala: {options.Scale}% | FPS: ilimitado | audio: desligado na medicao | render: {(options.NoRender ? "sem OpenGL (regras + montagem da cena)" : "normal")}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Inimigos pedidos: {options.Enemies} | vivos medidos: {alive} | entidades totais: {entities} | vida x{N(options.Health, 2)} | regras: {(options.FreezeRules ? "congeladas" : $"{options.RulesPerFrame} passo(s) por quadro{(ahead ? ", junto com o desenho" : "")}")} | espera placa: {(options.WaitForChip ? "sim" : "nao")}"));
        string warmup = options.WarmupSteps > 0 ? $"{options.WarmupSteps} passos ({_stressWarmFrames} quadros)" : $"{N(options.WarmupSeconds)} s ({_stressWarmFrames} quadros)";
        string measured = options.Steps > 0 ? $"{_stressSteps} passos fixos ({frames} quadros, {N(wall)} s)" : $"{N(wall)} s ({frames} quadros)";
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Carregar cena: {N(_stressLoadMs)} ms | aquecimento: {warmup} | medicao: {measured} | FPS medio: {N(fps, 1)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Quadro (ms): medio {N(frame.Avg)} | mediana {N(frame.Median)} | p95 {N(frame.P95)} | p99 {N(frame.P99)} | pior {N(frame.Max)}"));
        sb.AppendLine("Etapas por quadro (ms, medio / p95):");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  {(ahead ? "esperar as regras adiantadas" : "regras")} ({options.RulesPerFrame} passo(s) + reposicao): {N(sim.Avg)} / {N(sim.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  preparar cena (Stage.Begin): {N(begin.Avg)} / {N(begin.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  montar mundo (DrawWorld): {N(world.Avg)} / {N(world.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  posar corpos (Stage.Finish): {N(pose.Avg)} / {N(pose.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  enviar desenho (Stage.Render): {N(render.Avg)} / {N(render.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  tela (PutOnScreen): {N(screen.Avg)} / {N(screen.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  espera placa (WaitForChip): {N(chip.Avg)} / {N(chip.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  trocar buffer (EndDrawing): {N(swap.Avg)} / {N(swap.P95)}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Triangulos no ultimo quadro: {_stage.Triangles} | alocacao/quadro: {(frames > 0 ? (allocNow - _stressAllocStart) / frames : 0)} B | GC: {gc0}/{gc1}/{gc2} | CPU do processo (1 nucleo=100%): {cpu} | Checksum: {_stress!.Sim.Checksum()}"));
        if (!options.FreezeRules)
        {
            sb.AppendLine("Sistemas das regras por passo (ms por quadro, medio):");
            double[] profile = _stress!.Sim.StepProfileSeconds;
            for (int i = 0; i < profile.Length; i++)
                if (frames > 0 && profile[i] * 1000 / frames >= 0.0005)
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  {Simulation.StepProfileNames[i],-18} {N(profile[i] * 1000 / frames, 3)}"));
        }
        _costs?.Report(sb, frames);
        _costs = null;
        OperationCosts.Report(sb, _stage.Models.Get("e_tank"));
        sb.AppendLine("=== FIM DA MEDICAO ===");
        StressReport = sb.ToString();
    }
}
