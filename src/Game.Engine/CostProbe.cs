using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Text;

namespace Game.Engine;

/// <summary>
/// For the stress measurement only: time and memory of each part of the drawing on the main thread. The Switch made megabytes of garbage in
/// each frame that no other runtime makes from the same code, so its report has to tell where.
/// </summary>
internal sealed class PartCosts
{
    public static readonly string[] Names =
    [
        "preparar cena", "camera, eventos e particulas", "heroi", "efeitos, zonas e golpes", "estruturas e trilhas", "itens no chao", "inimigos", "tiros e entrada", "chao e paredes",
        "ar, animais e horizonte", "desenhar particulas", "posar corpos (parte da principal)", "enviar desenho", "tela e troca de buffer", "regras (se na principal) e espera",
    ];
    public const int Begin = 0, Camera = 1, Hero = 2, Effects = 3, Structures = 4, Pickups = 5, Enemies = 6, Shots = 7, Ground = 8, Air = 9, Particles = 10, Poses = 11, Render = 12, Screen = 13, Rules = 14;

    private readonly long[] _ticks = new long[Names.Length], _bytes = new long[Names.Length];
    private long _time, _memory;

    public void Start() => (_time, _memory) = (Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread());

    /// <summary>Everything since the last mark belongs to this part.</summary>
    public void Mark(int part)
    {
        long time = Stopwatch.GetTimestamp(), memory = GC.GetAllocatedBytesForCurrentThread();
        _ticks[part] += time - _time;
        _bytes[part] += memory - _memory;
        (_time, _memory) = (time, memory);
    }

    public void Report(StringBuilder text, int frames)
    {
        text.AppendLine("Partes do quadro na thread principal (ms | bytes alocados, medios por quadro):");
        for (int i = 0; i < Names.Length; i++)
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  {Names[i],-36} {_ticks[i] * 1000.0 / Stopwatch.Frequency / Math.Max(1, frames),8:0.000} | {_bytes[i] / Math.Max(1, frames),9}"));
    }
}

/// <summary>For the stress measurement only: single operations in a loop, those of the library beside the same ones written with plain numbers.</summary>
internal static class OperationCosts
{
    private static float s_sink;
    private static Matrix4x4 s_a = Matrix4x4.CreateFromYawPitchRoll(0.3f, 0.2f, 0.1f), s_b = Matrix4x4.CreateRotationY(0.7f);
    private static Vector4 s_v4 = new(1, 2, 3, 4), s_w4 = new(0.5f, 0.25f, 0.125f, 1);
    private static Vector3 s_v3 = new(1, 2, 3), s_w3 = new(0.5f, 0.25f, 0.125f);
    private static Vector2 s_v2 = new(1, 2), s_w2 = new(0.5f, 0.25f);

    public static void Report(StringBuilder text, Model3D model)
    {
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Contas isoladas (ns | bytes alocados, por conta) | acelerado: Vector {Vector.IsHardwareAccelerated}, Vector64 {Vector64.IsHardwareAccelerated}, Vector128 {Vector128.IsHardwareAccelerated}, AdvSimd {System.Runtime.Intrinsics.Arm.AdvSimd.IsSupported}:"));
        Row(text, "laco vazio", Empty);
        Row(text, "Matrix4x4 * Matrix4x4", Multiply);
        Row(text, "  a mesma com numeros simples", MultiplyPlain);
        Row(text, "Matrix4x4.CreateScale", CreateScale);
        Row(text, "Matrix4x4.CreateRotationY", CreateRotation);
        Row(text, "Matrix4x4.CreateTranslation", CreateTranslation);
        Row(text, "Matrix4x4.CreateFromYawPitchRoll", CreateTurn);
        Row(text, "  a nossa rotacao (YawPitchRoll)", CreateTurnOwn);
        Row(text, "Vector4 a + b * n", Four);
        Row(text, "Vector3 a + b * n", Three);
        Row(text, "  a mesma com numeros simples", ThreePlain);
        Row(text, "Vector3 ==", ThreeEquals);
        Row(text, "Vector3.Distance", ThreeDistance);
        Row(text, "Vector3.Lerp", ThreeLerp);
        Row(text, "Vector2 a + b * n", Two);
        Row(text, "Vector2.Lerp", TwoLerp);
        Row(text, "Vector2.DistanceSquared", TwoDistance);
        Row(text, "MathF.Sin", Sine);
        BoundClip? clip = model.Clip(Motion.Move);
        if (clip is null) return;
        if (Array.Find(clip.Tracks, t => t?.Turn is not null)?.Turn is { } curve)
            Row(text, "amostra de uma curva de animacao", n => { Vector3 sum = default; for (int i = 0; i < n; i++) sum = curve.Sample(i % 10 * 0.1f); return sum.X; });
        Row(text, "lista de animacoes (Blend)", n => { var pose = new CrowdPose(); for (int i = 0; i < n; i++) pose.Blend(new Play(clip, i, 0.5f), new Play(clip, i, 0.5f)); return pose.Plays.Length; });
        Row(text, $"posar um corpo de {model.Bones} ossos", n =>
        {
            Span<Matrix4x4> bones = stackalloc Matrix4x4[Model3D.MaxBones];
            for (int i = 0; i < n; i++) Poser.Pose(model, s_a, [new Play(clip, i * 0.01f, 1)], bones);
            return bones[0].M11;
        });
    }

    /// <summary>As many turns as fit in a few hundredths of a second, whatever the device.</summary>
    private static void Row(StringBuilder text, string name, Func<int, float> run)
    {
        s_sink += run(8); // whatever is prepared only once
        int turns = 32;
        while (true)
        {
            long memory = GC.GetAllocatedBytesForCurrentThread(), start = Stopwatch.GetTimestamp();
            s_sink += run(turns);
            double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
            memory = GC.GetAllocatedBytesForCurrentThread() - memory;
            if (seconds < 0.02 && turns < 1 << 22) { turns *= 4; continue; }
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  {name,-36} {seconds * 1e9 / turns,10:0.0} | {memory / (double)turns,9:0.#}"));
            return;
        }
    }

    // Each one feeds its result back, so that nothing is left out as useless.
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Empty(int n) { float x = 0; for (int i = 0; i < n; i++) x += i; return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Multiply(int n) { Matrix4x4 a = s_a, b = s_b; float x = 0; for (int i = 0; i < n; i++) { a.M11 = i; x += (a * b).M11; } return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float CreateScale(int n) { float x = 1; for (int i = 0; i < n; i++) x = Matrix4x4.CreateScale(x, 1, x).M11; return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float CreateRotation(int n) { float x = 1; for (int i = 0; i < n; i++) x = Matrix4x4.CreateRotationY(x).M11; return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float CreateTranslation(int n) { Vector3 v = s_v3; for (int i = 0; i < n; i++) v.X = Matrix4x4.CreateTranslation(v).M41; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float CreateTurn(int n) { float x = 1; for (int i = 0; i < n; i++) x = Matrix4x4.CreateFromYawPitchRoll(x, 0.2f, 0.1f).M11; return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float CreateTurnOwn(int n) { float x = 1; for (int i = 0; i < n; i++) x = Rotation.YawPitchRoll(x, 0.2f, 0.1f).M11; return x; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Four(int n) { Vector4 v = s_v4; for (int i = 0; i < n; i++) v = s_w4 + v * 0.5f; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Three(int n) { Vector3 v = s_v3; for (int i = 0; i < n; i++) v = s_w3 + v * 0.5f; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float ThreeEquals(int n) { Vector3 v = s_v3; int same = 0; for (int i = 0; i < n; i++) { if (v == s_w3) same++; v.X = i; } return same; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float ThreeDistance(int n) { Vector3 v = s_v3; for (int i = 0; i < n; i++) v.X = Vector3.Distance(v, s_w3) * 0.5f; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float ThreeLerp(int n) { Vector3 v = s_v3; for (int i = 0; i < n; i++) v = Vector3.Lerp(v, s_w3, 0.5f); return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Two(int n) { Vector2 v = s_v2; for (int i = 0; i < n; i++) v = s_w2 + v * 0.5f; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float TwoLerp(int n) { Vector2 v = s_v2; for (int i = 0; i < n; i++) v = Vector2.Lerp(v, s_w2, 0.5f); return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float TwoDistance(int n) { Vector2 v = s_v2; for (int i = 0; i < n; i++) v.X = Vector2.DistanceSquared(v, s_w2) * 0.25f; return v.X; }
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Sine(int n) { float x = 1; for (int i = 0; i < n; i++) x = MathF.Sin(x + 1); return x; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float MultiplyPlain(int n)
    {
        Matrix4x4 a = s_a, b = s_b;
        float x = 0;
        for (int i = 0; i < n; i++)
        {
            a.M11 = i;
            Plain(in a, in b, out Matrix4x4 r);
            x += r.M11;
        }
        return x;
    }

    private static void Plain(in Matrix4x4 a, in Matrix4x4 b, out Matrix4x4 r)
    {
        Unsafe.SkipInit(out r); // field by field: the constructor of the library is one of the suspects
        r.M11 = a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31 + a.M14 * b.M41;
        r.M12 = a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32 + a.M14 * b.M42;
        r.M13 = a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33 + a.M14 * b.M43;
        r.M14 = a.M11 * b.M14 + a.M12 * b.M24 + a.M13 * b.M34 + a.M14 * b.M44;
        r.M21 = a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31 + a.M24 * b.M41;
        r.M22 = a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32 + a.M24 * b.M42;
        r.M23 = a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33 + a.M24 * b.M43;
        r.M24 = a.M21 * b.M14 + a.M22 * b.M24 + a.M23 * b.M34 + a.M24 * b.M44;
        r.M31 = a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31 + a.M34 * b.M41;
        r.M32 = a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32 + a.M34 * b.M42;
        r.M33 = a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33 + a.M34 * b.M43;
        r.M34 = a.M31 * b.M14 + a.M32 * b.M24 + a.M33 * b.M34 + a.M34 * b.M44;
        r.M41 = a.M41 * b.M11 + a.M42 * b.M21 + a.M43 * b.M31 + a.M44 * b.M41;
        r.M42 = a.M41 * b.M12 + a.M42 * b.M22 + a.M43 * b.M32 + a.M44 * b.M42;
        r.M43 = a.M41 * b.M13 + a.M42 * b.M23 + a.M43 * b.M33 + a.M44 * b.M43;
        r.M44 = a.M41 * b.M14 + a.M42 * b.M24 + a.M43 * b.M34 + a.M44 * b.M44;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float ThreePlain(int n)
    {
        float x = s_v3.X, y = s_v3.Y, z = s_v3.Z;
        for (int i = 0; i < n; i++) (x, y, z) = (s_w3.X + x * 0.5f, s_w3.Y + y * 0.5f, s_w3.Z + z * 0.5f);
        return x + y + z;
    }
}
