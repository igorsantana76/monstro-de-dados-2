using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>What a body is to the light: Body has a lit rim, Plant is lit like the ground, Ground carries the patches and trails of the map, Distant stands on the horizon,
/// Air is scenery that anything standing on the floor covers, however high it flies; a Flyer is the same and casts its whole shadow, however faint it is itself. A Picture is a flat drawing of scenery too far for its shapes to be seen.</summary>
public enum Surface : byte { Plain = 0, Spark = 16, Air = 32, Flyer = 48, Distant = 64, Picture = 96, Ground = 128, Plant = 192, Hero = 240, Body = 255 }

/// <summary>How a body is drawn: tint, white flash, own light and opacity (dithered).</summary>
public readonly record struct Look(Color Tint, float Flash = 0, float Light = 0, float Opacity = 1, Surface Surface = Surface.Body)
{
    public static readonly Look Plain = new(Color.White);
    internal uint TintBits => (uint)(Tint.R | Tint.G << 8 | Tint.B << 16 | Tint.A << 24);
    internal uint Bits => Byte(Flash) | Byte(Light) << 8 | Byte(Opacity) << 16 | (uint)Surface << 24;
    private static uint Byte(float v) => (uint)(Math.Clamp(v, 0, 1) * 255);
}

/// <summary>What the light opens behind of, in virtual pixels, and the depth where the background begins. Floor is how high the bottom of the screen darkens; Power counts as <see cref="StartDef.Powers"/>.</summary>
public readonly record struct Spotlight(Vector2 At, float Depth, float Blur, float Dim, float Rays, Color Color, float Floor, int Power, float World);

/// <summary>Everything about one body of a crowd in this frame.</summary>
public struct CrowdPose
{
    [System.Runtime.CompilerServices.InlineArray(4)]
    private struct Four { private Play _first; }

    public Matrix4x4 World;
    public Look Look;
    private Four _plays;
    private int _count;

    [System.Diagnostics.CodeAnalysis.UnscopedRef]
    public ReadOnlySpan<Play> Plays => ((ReadOnlySpan<Play>)_plays)[.._count];

    /// <summary>The clips it blends, at most four.</summary>
    public void Blend(params ReadOnlySpan<Play> plays)
    {
        plays.CopyTo(_plays);
        _count = plays.Length;
    }
}

/// <summary>Many bodies alike, dressed one by one by whichever thread poses them: only reads what the frame left ready, and writes at most its own member.</summary>
public interface ICrowd
{
    void Dress(int member, Model3D model, ref CrowdPose pose);
}

/// <summary>
/// The 3D scene. Everything added during a frame is drawn twice (shadow map, then colour and depth) at a low
/// resolution, and finished with outline, glow and limited colours.
/// </summary>
public sealed unsafe class Stage : IDisposable
{
    public const int MaxLights = 6;
    private const float TopNear = 40, ChaseNear = 6, EyesNear = 2, Horizon = 1900; // the last one reaches the landmarks beyond any corner of the map
    private float _land;
    private Vector2 _chaseFog, _inkFade;
    private float _near = TopNear, _slope;
    private readonly ModelLibrary _library;
    private readonly Shader _body, _glow, _finish, _smooth, _behind, _spotlight;
    private readonly int[] _attributes;
    private readonly Dictionary<(uint, string), int> _uniforms = [];
    private readonly Vector4[] _lightAt = new Vector4[MaxLights], _light = new Vector4[MaxLights], _view = new Vector4[4], _shadow = new Vector4[4];
    private readonly MeshBatch _cube, _ball, _disc, _wedge, _slash;
    private int _lights;
    private RenderTexture2D _scene, _shadowMap, _finished, _glowA, _glowB;
    private Matrix4x4 _camera;
    private Vector3 _eye, _focus, _ahead, _half, _tall;
    private float _far = 1000;
    private PixelViewport _viewport;

    private const int PoseSlice = 32;
    private readonly Workers _workers;
    private readonly PoseWork _poseWork;
    private Play[] _plays = new Play[256];
    private PoseJob[] _jobs = new PoseJob[128];
    private int[] _slots = new int[128];
    private int _playCount, _jobCount, _slotCount;
    private bool _posed;

    private struct PoseJob
    {
        public Model3D Model;
        public Matrix4x4 World;
        public int FirstPlay, PlayCount;
        /// <summary>The places reserved in the batches, one for each drawn bone.</summary>
        public int FirstSlot;
        public uint Parts, Tint, Look;
        /// <summary>Works out the rest of a body of a crowd only when it is posed; null when it came complete.</summary>
        public ICrowd? Crowd;
        public int Member;
    }

    private sealed class PoseWork(Stage stage) : IJob
    {
        public void Run(int from, int to) => stage.PoseRange(from, to);
    }

    /// <summary>Minimum bodies in a frame before the workers are woken (threadsMinPoses).</summary>
    public int MinPoses { get; set; } = 200;

    public ModelLibrary Models => _library;
    public Texture2D Image => _finished.Texture;
    /// <summary>Size of the scene for each 100 pixels of the window.</summary>
    public int Percent { get; private set; } = 100;
    private int _most = int.MaxValue; // the largest percentage this device could draw
    public (int Width, int Height) Size => (_scene.Texture.Width, _scene.Texture.Height);
    public int Triangles { get; private set; }
    public Vector3 Right { get; private set; }
    public Vector3 Up { get; private set; }

    public Stage(ModelLibrary library, Workers? workers = null)
    {
        _library = library;
        _workers = workers ?? Workers.None;
        _poseWork = new PoseWork(this);
        _body = Shaders.Load(Shaders.BodyVertex, Shaders.BodyFragment);
        _glow = Shaders.Load(null, Shaders.GlowFragment);
        _finish = Shaders.Load(null, Shaders.FinishFragment);
        _smooth = Shaders.Load(null, Shaders.SmoothFragment);
        _behind = Shaders.Load(null, Shaders.BehindFragment);
        _spotlight = Shaders.Load(null, Shaders.SpotlightFragment);
        _attributes = [.. new[] { "vertexPosition", "vertexNormal", "vertexTexCoord", "copyX", "copyY", "copyZ", "copyTint", "copyLook" }
            .Select(name => Raylib.GetShaderLocationAttrib(_body, name))];
        _cube = library.Plain(0, 1);
        _ball = library.Plain(1, 5);
        _disc = library.Batch(Fan(0, 1, 40, MathF.Tau), false);
        _wedge = library.Batch(Fan(0, 1, 1, WedgeAngle), false);
        _slash = library.Batch(Crescent(), false);
    }

    // ---- Filling the frame ---------------------------------------------------------------------------------------

    public void Begin(in PixelViewport viewport, QualityDef quality, int percent)
    {
        _viewport = viewport;
        (Fog, FogSpan, Mood, Flash, Night, Spot) = (true, null, Vector3.One, 0, 0, null);
        Drain = new Vector3(0, 0, 1);
        foreach (MeshBatch batch in _library.Batches) batch.Clear();
        _playCount = _jobCount = _slotCount = 0;
        _posed = false;
        _lights = 0;
        Percent = Math.Min(percent, _most);
        int w = (viewport.Width * viewport.Scale * Percent + 99) / 100, h = (viewport.Height * viewport.Scale * Percent + 99) / 100;
        if (_scene.Id != 0 && _scene.Texture.Width == w && _scene.Texture.Height == h) { MatchShadow(quality); return; }
        foreach (RenderTexture2D old in (RenderTexture2D[])[_scene, _finished, _glowA, _glowB]) Drop(old);
        _scene = Target(w, h);
        if (_scene.Id == 0)
        {
            if (Percent <= 100) throw new InvalidOperationException("this device cannot draw the 3D scene to a texture");
            _most = 100; // more pixels than this device allows in one picture
            _finished = _glowA = _glowB = default;
            Begin(viewport, quality, percent);
            return;
        }
        _finished = Raylib.LoadRenderTexture(w, h);
        _glowA = Raylib.LoadRenderTexture(Math.Max(1, w / 4), Math.Max(1, h / 4));
        _glowB = Raylib.LoadRenderTexture(Math.Max(1, w / 4), Math.Max(1, h / 4));
        Raylib.SetTextureFilter(_finished.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(_finished.Texture, TextureWrap.Clamp);
        Raylib.SetTextureFilter(_glowA.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureFilter(_glowB.Texture, TextureFilter.Bilinear);
        MatchShadow(quality);
    }

    private int _shadowSize;

    private void MatchShadow(QualityDef quality)
    {
        int size = Math.Max(16, quality.Shadows); // without shadows, an empty map
        if (_shadowMap.Id != 0 && _shadowSize == size) return;
        _shadowSize = size;
        Drop(_shadowMap);
        _shadowMap = Target(size, size);
        if (_shadowMap.Id == 0) _shadowMap = Target(1024, 1024);
    }

    /// <summary>A colour target whose depth can be read back by a shader. Its Id is 0 when the device cannot make it.</summary>
    private static RenderTexture2D Target(int w, int h)
    {
        uint id = Rlgl.LoadFramebuffer();
        uint color = Rlgl.LoadTexture(null, w, h, PixelFormat.UncompressedR8G8B8A8, 1), depth = Rlgl.LoadTextureDepth(w, h, false);
        Rlgl.EnableFramebuffer(id);
        Rlgl.FramebufferAttach(id, color, FramebufferAttachType.ColorChannel0, FramebufferAttachTextureType.Texture2D, 0);
        Rlgl.FramebufferAttach(id, depth, FramebufferAttachType.Depth, FramebufferAttachTextureType.Texture2D, 0);
        bool complete = color != 0 && depth != 0 && Rlgl.FramebufferComplete(id);
        Rlgl.DisableFramebuffer();
        if (!complete)
        {
            if (color != 0) Rlgl.UnloadTexture(color);
            Rlgl.UnloadFramebuffer(id);
            return default;
        }
        var target = new RenderTexture2D
        {
            Id = id,
            Texture = new Texture2D { Id = color, Width = w, Height = h, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 },
            Depth = new Texture2D { Id = depth, Width = w, Height = h, Mipmaps = 1 },
        };
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Point);
        Raylib.SetTextureWrap(target.Texture, TextureWrap.Clamp);
        Raylib.SetTextureFilter(target.Depth, TextureFilter.Point);
        Raylib.SetTextureWrap(target.Depth, TextureWrap.Clamp);
        return target;
    }

    /// <summary>Raylib frees the depth with the framebuffer. It may be a renderbuffer, whose number can equal the number of another texture.</summary>
    private static void Drop(RenderTexture2D target)
    {
        if (target.Id != 0) Raylib.UnloadRenderTexture(target);
    }

    /// <param name="width">World units across the screen at the point looked at.</param>
    public void Camera(Vector3 focus, float width, float pitch, float yaw, float fov)
    {
        float aspect = (float)_viewport.Width / _viewport.Height, distance = width / aspect / 2 / MathF.Tan(fov * MathF.PI / 360);
        (Chasing, _near, _far) = (false, TopNear, distance + 900);
        _land = 0;
        Aim(focus, distance, pitch, yaw, fov);
        _slope = pitch < 30 ? FloorSlope(fov) : 0;
    }

    /// <summary>A camera low behind the hero, that sees up to the horizon.</summary>
    /// <param name="view">How far it sees: where the fog begins and hides everything, if there is any.</param>
    /// <param name="inkEnd">Where the ink is gone when there is no fog to take it.</param>
    public void Chase(Vector3 focus, float distance, float pitch, float yaw, float fov, ViewLevel view, float inkEnd)
    {
        (Chasing, _near, _far) = (true, ChaseNear, distance + view.Sight + Horizon);
        _land = view.Sight;
        bool fog = view.FogEnd > 0;
        _chaseFog = fog ? new Vector2(view.FogStart, view.FogEnd) : new Vector2(1e5f, 2e5f);
        _inkFade = fog ? new Vector2(view.FogStart * 0.5f, view.FogEnd * 0.8f) : new Vector2(inkEnd * 0.3f, inkEnd);
        Aim(focus, distance, pitch, yaw, fov);
        _slope = FloorSlope(fov);
    }

    /// <summary>Through the eyes of the hero.</summary>
    /// <param name="depth">How deep something that belongs to the panel stands, as with the camera behind.</param>
    public void Eyes(Vector3 eye, float depth, float pitch, float yaw, float fov, ViewLevel view, float inkEnd)
    {
        Chase(eye, 1, pitch, yaw, fov, view, inkEnd);
        _near = EyesNear;
        Aim(eye + _ahead, 1, pitch, yaw, fov);
        _depth = depth;
    }

    /// <summary>Seen from low, the floor alone is deeper from one pixel to the next the further it is; that is not an edge.</summary>
    private float FloorSlope(float fov) => 3 * MathF.Tan(fov * MathF.PI / 360) / (_scene.Texture.Height * MathF.Max(8, _eye.Y));

    /// <summary>The camera in use is the one behind the hero.</summary>
    public bool Chasing { get; private set; }
    public Vector3 Eye => _eye;

    /// <summary>How deep into the picture a point is; negative behind the camera.</summary>
    public float Depth(Vector3 world) => Vector4.Transform(new Vector4(world, 1), _camera).W;

    private float _tan, _depth;

    /// <summary>World units covered by one virtual pixel this deep into the picture.</summary>
    public float UnitsPerPixel(float depth) => depth * _tan * 2 / _viewport.Height;

    private void Aim(Vector3 focus, float distance, float pitch, float yaw, float fov)
    {
        const float k = MathF.PI / 180;
        float aspect = (float)_viewport.Width / _viewport.Height, tan = MathF.Tan(fov * k / 2);
        var back = new Vector3(MathF.Sin(yaw * k) * MathF.Cos(pitch * k), MathF.Sin(pitch * k), MathF.Cos(yaw * k) * MathF.Cos(pitch * k));
        (_focus, _tan, _depth) = (focus, tan, distance);
        _eye = focus + back * distance;
        Right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, back));
        Up = Vector3.Cross(back, Right);
        (_ahead, _half, _tall) = (-back, Right * tan * aspect, Up * tan);
        var lens = new Matrix4x4(1 / (tan * aspect), 0, 0, 0, 0, 1 / tan, 0, 0,
            0, 0, -(_far + _near) / (_far - _near), -1, 0, 0, -2 * _far * _near / (_far - _near), 0);
        _camera = Matrix4x4.CreateLookAt(_eye, focus, Vector3.UnitY) * lens;
    }

    /// <summary>Where a world point lands, in virtual pixels; far off the screen when it is behind the camera.</summary>
    public Vector2 Project(Vector3 world)
    {
        Vector4 c = Vector4.Transform(new Vector4(world, 1), _camera);
        float w = c.W;
        if (w < 1) return new Vector2(-9999, 9999);
        return new Vector2((c.X / w * 0.5f + 0.5f) * _viewport.Width, (0.5f - c.Y / w * 0.5f) * _viewport.Height);
    }

    /// <summary>The floor point under a virtual pixel.</summary>
    public Vector3 OnFloor(Vector2 at, float height = 0)
    {
        Matrix4x4.Invert(_camera, out Matrix4x4 back);
        var ndc = new Vector2(at.X / _viewport.Width * 2 - 1, 1 - at.Y / _viewport.Height * 2);
        Vector4 a = Vector4.Transform(new Vector4(ndc, 0, 1), back);
        Vector3 way = Vector3.Normalize(new Vector3(a.X, a.Y, a.Z) / a.W - _eye);
        if (way.Y > -0.02f) way.Y = -0.02f;
        return _eye + way * ((height - _eye.Y) / way.Y);
    }

    /// <summary>Off for a frame whose bodies stand far from the point looked at, as in the co-op room.</summary>
    public bool Fog { get; set; } = true;
    /// <summary>The fog at the edge of the map, with the camera behind the hero: how far inside it begins, how far outside it hides everything, and between which distances from the hero it grows.</summary>
    public Vector4 Rim { get; set; } = NoRim;
    /// <summary>A far edge is seen so flat that its fog must begin earlier: this part of its distance.</summary>
    public float RimGrow { get; set; }
    private static readonly Vector4 NoRim = new(0, -2000, 0, 1);
    /// <summary>For this frame, how far from the camera the fog begins and hides everything, in place of the usual distances from the focus.</summary>
    public Vector2? FogSpan { get; set; }
    /// <summary>For this frame, a tint over everything and a flash of light: the weather.</summary>
    public Vector3 Mood { get; set; } = Vector3.One;
    public float Flash { get; set; }
    /// <summary>How much of the day is gone from the sky, from 0 to 1.</summary>
    public float Night { get; set; }
    /// <summary>For this frame, one body in focus and the rest blurred and darker behind it.</summary>
    public Spotlight? Spot { get; set; }
    /// <summary>The way to the portal or the boss, laid anew each frame it is seen (Trail.cs).</summary>
    public WaveStrip Wave { get; } = new();

    /// <summary>For this frame, how far around the focus the colour is gone, how much of the sky's is, and the light left in the grey. <see cref="Surface.Hero"/> keeps its colours.</summary>
    public Vector3 Drain { get; set; } = new(0, 0, 1);
    /// <summary>While on, plain shapes keep their colours too.</summary>
    public bool InColour { get; set; }
    /// <summary>While on, plain shapes are <see cref="Surface.Air"/>.</summary>
    public bool InAir { get; set; }
    private Surface Plain => InAir ? Surface.Air : InColour ? Surface.Spark : Surface.Plain;
    /// <summary>Seconds that move the clouds and the sky.</summary>
    public float Time { get; set; }

    /// <summary>Distance from the camera to what it looks at.</summary>
    public float FocusDepth => _depth;

    /// <summary>Turns a body to face the camera, whatever way that looks.</summary>
    public Matrix4x4 Facing
    {
        get
        {
            Matrix4x4.Invert(Matrix4x4.CreateLookAt(_eye, _focus, Vector3.UnitY), out Matrix4x4 back);
            back.Translation = Vector3.Zero;
            return back;
        }
    }

    /// <summary>A point facing the camera at the depth of the focus, for bodies shown inside menus.</summary>
    public Vector3 OnScreen(Vector2 at, float toward = 0)
    {
        Matrix4x4.Invert(_camera, out Matrix4x4 back);
        var ndc = new Vector2(at.X / _viewport.Width * 2 - 1, 1 - at.Y / _viewport.Height * 2);
        Vector4 a = Vector4.Transform(new Vector4(ndc, 0, 1), back);
        Vector3 way = Vector3.Normalize(new Vector3(a.X, a.Y, a.Z) / a.W - _eye), forward = Vector3.Normalize(_focus - _eye);
        return _eye + way * ((_depth - toward) / Vector3.Dot(way, forward));
    }

    /// <param name="parts">The bones to draw, one bit each (<see cref="Model3D.Mask"/>).</param>
    public void Add(Model3D model, in Matrix4x4 world, ReadOnlySpan<Play> plays, in Look look, uint parts = uint.MaxValue)
    {
        if (_workers.Threads <= 1)
        {
            // Single-thread platforms (web, Switch when off) stay exactly as before: no queue, no extra copy.
            Span<Matrix4x4> inlineBones = stackalloc Matrix4x4[Model3D.MaxBones];
            Poser.Pose(model, world, plays, inlineBones);
            uint inlineTint = look.TintBits, inlineLook = look.Bits;
            for (int i = 0; i < model.Bones; i++) if ((parts >> i & 1) != 0) model.Meshes[i]?.Add(inlineBones[i], inlineTint, inlineLook);
            return;
        }

        int firstPlay = _playCount;
        int needed = _playCount + plays.Length;
        if (needed > _plays.Length) Array.Resize(ref _plays, Math.Max(needed, _plays.Length * 2));
        plays.CopyTo(_plays.AsSpan(_playCount));
        _playCount = needed;
        ref PoseJob job = ref Queue(model, parts);
        (job.World, job.FirstPlay, job.PlayCount, job.Tint, job.Look, job.Crowd) = (world, firstPlay, plays.Length, look.TintBits, look.Bits, null);
    }

    /// <summary>
    /// A body of a crowd: here it only takes its place in the drawing; where it stands, how it looks and its pose are worked out by
    /// <see cref="ICrowd.Dress"/> in <see cref="Finish"/>, on the workers.
    /// </summary>
    public void Add(Model3D model, ICrowd crowd, int member, uint parts = uint.MaxValue)
    {
        if (_workers.Threads <= 1)
        {
            var drawn = new CrowdPose();
            crowd.Dress(member, model, ref drawn);
            Add(model, drawn.World, drawn.Plays, drawn.Look, parts);
            return;
        }
        ref PoseJob job = ref Queue(model, parts);
        (job.Crowd, job.Member) = (crowd, member);
    }

    private ref PoseJob Queue(Model3D model, uint parts)
    {
        if (_jobCount == _jobs.Length) Array.Resize(ref _jobs, _jobs.Length * 2);
        ref PoseJob job = ref _jobs[_jobCount++];
        (job.Model, job.Parts, job.FirstSlot) = (model, parts, _slotCount);
        (byte Bone, MeshBatch Mesh)[] drawn = model.Drawn;
        if (_slotCount + drawn.Length > _slots.Length) Array.Resize(ref _slots, _slots.Length * 2 + drawn.Length);
        foreach ((byte bone, MeshBatch mesh) in drawn) if ((parts >> bone & 1) != 0) _slots[_slotCount++] = mesh.Reserve();
        return ref job;
    }

    /// <summary>Computes the poses reserved by Add, on the workers when there are enough of them. Idempotent until the next Begin.</summary>
    public void Finish()
    {
        if (_posed) return;
        if (_jobCount == 0) { _posed = true; return; }
        if (_workers.Threads > 1 && _jobCount >= MinPoses)
            _workers.For(_jobCount, PoseSlice, _poseWork);
        else
            _poseWork.Run(0, _jobCount);
        _posed = true;
    }

    private void PoseRange(int from, int to)
    {
        Span<Matrix4x4> bones = stackalloc Matrix4x4[Model3D.MaxBones];
        var dressed = new CrowdPose();
        for (int j = from; j < to; j++)
        {
            ref PoseJob job = ref _jobs[j];
            if (job.Crowd is { } crowd)
            {
                crowd.Dress(job.Member, job.Model, ref dressed);
                (job.Tint, job.Look) = (dressed.Look.TintBits, dressed.Look.Bits);
                Poser.Pose(job.Model, dressed.World, dressed.Plays, bones);
            }
            else Poser.Pose(job.Model, job.World, _plays.AsSpan(job.FirstPlay, job.PlayCount), bones);
            int slot = job.FirstSlot;
            foreach ((byte bone, MeshBatch mesh) in job.Model.Drawn)
                if ((job.Parts >> bone & 1) != 0) mesh.Set(_slots[slot++], in bones[bone], job.Tint, job.Look);
        }
    }

    /// <summary>Seconds each animation frame is held; 0 is continuous.</summary>
    public float AnimationStep { get; set; }

    public void Add(Model3D model, Vector3 at, float yaw, float seconds, in Look look, float scale = 1)
    {
        seconds = AnimationClock.Hold(seconds, AnimationStep);
        Matrix4x4 world = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(yaw);
        world.Translation = at;
        Add(model, world, [new Play(model.Clip("move"), seconds, 1)], look);
    }

    public void Cube(Vector3 at, Vector3 size, Color color, float opacity = 1, float yaw = 0, float pitch = 0)
    {
        Matrix4x4 m = Matrix4x4.CreateScale(size);
        if (yaw != 0 || pitch != 0) m *= Rotation.YawPitchRoll(yaw, pitch, 0);
        m.Translation = at;
        _cube.Add(m, Bits(color), new Look(color, 0, 1, opacity, Plain).Bits);
    }

    /// <summary>A flat wall that faces the camera, in one colour without light.</summary>
    public void Board(Vector3 middle, Vector2 size, Color color)
    {
        Vector3 ahead = Vector3.Normalize(_focus - _eye), right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY)), up = Vector3.Cross(right, ahead);
        var m = new Matrix4x4(right.X * size.X, right.Y * size.X, right.Z * size.X, 0, up.X * size.Y, up.Y * size.Y, up.Z * size.Y, 0, -ahead.X, -ahead.Y, -ahead.Z, 0, middle.X, middle.Y, middle.Z, 1);
        _cube.Add(m, Bits(color), new Look(color, 0, 1, 1, Plain).Bits);
    }

    /// <summary>A thin glowing rod between two points.</summary>
    public void Rod(Vector3 a, Vector3 b, float thick, Color color, float opacity = 1)
    {
        Vector3 way = b - a;
        float length = way.Length();
        if (length < 0.01f) return;
        Cube((a + b) / 2, new Vector3(thick, thick, length), color, opacity, MathF.Atan2(way.X, way.Z), -MathF.Asin(Math.Clamp(way.Y / length, -1, 1)));
    }

    public void Ball(Vector3 at, float radius, Color color, float opacity, float height = 1)
    {
        Matrix4x4 m = Matrix4x4.CreateScale(radius * 2, radius * 2 * height, radius * 2);
        m.Translation = at;
        _ball.Add(m, Bits(color), new Look(color, 0, 1, opacity, Plain).Bits);
    }

    public void Disc(Vector3 at, float radius, Color color, float opacity)
    {
        Matrix4x4 m = Matrix4x4.CreateScale(radius, 1, radius);
        m.Translation = at;
        _disc.Add(m, Bits(color), new Look(color, 0, 0.8f, opacity, Plain).Bits);
    }

    private const float WedgeAngle = MathF.PI / 18;

    /// <summary>A slice of a disc, <paramref name="half"/> radians to each side of where it points.</summary>
    public void Cone(Vector3 at, float yaw, float radius, float half, Color color, float opacity)
    {
        int slices = Math.Max(1, (int)MathF.Ceiling(half * 2 / WedgeAngle));
        float each = half * 2 / slices, wide = MathF.Tan(each / 2) / MathF.Tan(WedgeAngle / 2);
        uint look = new Look(color, 0, 0.8f, opacity, Plain).Bits;
        for (int i = 0; i < slices; i++)
        {
            Matrix4x4 m = Matrix4x4.CreateScale(radius * wide, 1, radius) * Matrix4x4.CreateRotationY(yaw - half + each * (i + 0.5f));
            m.Translation = at;
            _wedge.Add(m, Bits(color), look);
        }
    }

    /// <summary>A band between two circles.</summary>
    public void Band(Vector3 at, float inner, float outer, Color color, float opacity)
    {
        const int pieces = 40;
        for (int i = 0; i < pieces; i++)
        {
            float a = i * MathF.Tau / pieces;
            Cube(at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * ((inner + outer) / 2), new Vector3(outer * MathF.Tau / pieces, 0.3f, outer - inner), color, opacity, a);
        }
    }

    /// <summary>A circle of dashes lying on the floor.</summary>
    public void Ring(Vector3 at, float radius, Color color, float thick = 1.6f, float turn = 0, float opacity = 1)
    {
        int dashes = Math.Clamp((int)(radius * 0.8f), 8, 64);
        float length = radius * MathF.Tau / dashes * 0.66f;
        for (int i = 0; i < dashes; i++)
        {
            float a = i * MathF.Tau / dashes + turn;
            Cube(at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * radius, new Vector3(length, thick * 0.6f, thick), color, opacity, a);
        }
    }

    /// <summary>A crescent sweeping in front of the body, blade edge outwards.</summary>
    public void Slash(Vector3 at, float yaw, float radius, float tilt, Color color, float opacity)
    {
        Matrix4x4 m = Matrix4x4.CreateScale(radius, radius * 0.4f, radius) * Rotation.YawPitchRoll(yaw, 0, tilt);
        m.Translation = at;
        _slash.Add(m, Bits(color), new Look(color, 0, 1, opacity, Plain).Bits);
    }

    /// <summary>A coloured lamp. The first ones added in a frame win.</summary>
    public void Lamp(Vector3 at, float reach, Color color, float power)
    {
        if (_lights >= MaxLights || power <= 0) return;
        _lightAt[_lights] = new Vector4(at, reach);
        _light[_lights++] = new Vector4(new Vector3(color.R, color.G, color.B) / 255 * power, 1);
    }

    private static uint Bits(Color c) => (uint)(c.R | c.G << 8 | c.B << 16 | c.A << 24);

    private List<Vertex> Fan(float inner, float outer, int steps, float sweep)
    {
        var list = new List<Vertex>();
        Vector2 uv = _library.PlainUv;
        for (int i = 0; i < steps; i++)
        {
            float a = -sweep / 2 + sweep * i / steps, b = -sweep / 2 + sweep * (i + 1) / steps;
            Vertex P(float angle, float r) => new(new Vector3(MathF.Sin(angle) * r, 0, MathF.Cos(angle) * r), Vector3.UnitY, uv);
            list.Add(P(a, inner)); list.Add(P(a, outer)); list.Add(P(b, outer));
            if (inner > 0) { list.Add(P(a, inner)); list.Add(P(b, outer)); list.Add(P(b, inner)); }
        }
        return list;
    }

    /// <summary>Two-sided and thicker in the middle.</summary>
    private List<Vertex> Crescent()
    {
        var list = new List<Vertex>();
        Vector2 uv = _library.PlainUv;
        const int steps = 18;
        const float sweep = 2.4f;
        for (int i = 0; i < steps; i++)
        {
            Vertex P(int k, bool outer, float lift)
            {
                float t = (float)k / steps, a = -sweep / 2 + sweep * t, thick = 0.34f * MathF.Sin(t * MathF.PI);
                float r = outer ? 1 : 1 - thick;
                return new Vertex(new Vector3(MathF.Sin(a) * r, outer ? 0 : lift, MathF.Cos(a) * r), Vector3.UnitY, uv);
            }
            foreach (float lift in new[] { 0.16f, -0.16f })
            {
                Vertex a = P(i, false, lift), b = P(i, true, lift), c = P(i + 1, true, lift), d = P(i + 1, false, lift);
                if (lift > 0) { list.Add(a); list.Add(b); list.Add(c); list.Add(a); list.Add(c); list.Add(d); }
                else { list.Add(a); list.Add(c); list.Add(b); list.Add(a); list.Add(d); list.Add(c); }
            }
        }
        return list;
    }

    // ---- Drawing -------------------------------------------------------------------------------------------------

    public void Render(Graphics g, QualityDef quality, ThemeDef theme)
    {
        Finish();
        Rlgl.DrawRenderBatchActive();
        Triangles = 0;
        foreach (MeshBatch batch in _library.Batches) { batch.Upload(_attributes); Triangles += batch.Triangles; }

        (float r, float g, float b) fog = ThemeDef.Color(theme.Fog);
        const float k = MathF.PI / 180;
        float high = theme.SunHeight * k, round = theme.SunAngle * k;
        var sunWay = new Vector3(MathF.Sin(round) * MathF.Cos(high), MathF.Sin(high), -MathF.Cos(round) * MathF.Cos(high));
        Matrix4x4 sunView = SunView(sunWay, _shadowMap.Texture.Width);
        Columns(sunView, _shadow);
        Columns(_camera, _view);

        Rlgl.DisableColorBlend();
        Rlgl.EnableDepthTest();
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();

        // Pass 1: what the sun sees.
        Rlgl.EnableFramebuffer(_shadowMap.Id);
        Rlgl.Viewport(0, 0, _shadowMap.Texture.Width, _shadowMap.Texture.Height);
        Rlgl.ClearColor(255, 255, 255, 255);
        Rlgl.ClearScreenBuffers();
        Raylib.SetShaderValueV(_body, At(_body, "uView"), _shadow, ShaderUniformDataType.Vec4, 4);
        Raylib.SetShaderValueV(_body, At(_body, "uShadow"), _shadow, ShaderUniformDataType.Vec4, 4);
        Set(_body, "uPass", 1f);
        Rlgl.EnableShader(_body.Id);
        Rlgl.ActiveTextureSlot(0);
        Rlgl.EnableTexture(_library.Texture.Id);
        if (quality.Shadows != 0)
            foreach (MeshBatch batch in _library.Batches) if (batch.Shadow) batch.Draw();

        // Pass 2: what the camera sees.
        for (int i = _lights; i < MaxLights; i++) _light[i] = _lightAt[i] = Vector4.Zero;
        for (int i = quality.Lights; i < MaxLights; i++) _light[i] = Vector4.Zero;
        Rlgl.EnableFramebuffer(_scene.Id);
        Rlgl.Viewport(0, 0, _scene.Texture.Width, _scene.Texture.Height);
        Rlgl.ClearColor((byte)(fog.r * 255), (byte)(fog.g * 255), (byte)(fog.b * 255), 0);
        Rlgl.ClearScreenBuffers();
        Raylib.SetShaderValueV(_body, At(_body, "uView"), _view, ShaderUniformDataType.Vec4, 4);
        Raylib.SetShaderValueV(_body, At(_body, "uLightAt"), _lightAt, ShaderUniformDataType.Vec4, MaxLights);
        Raylib.SetShaderValueV(_body, At(_body, "uLight"), _light, ShaderUniformDataType.Vec4, MaxLights);
        Set(_body, "uPass", 0f);
        Set(_body, "uFar", _far);
        Set(_body, "uSunWay", sunWay);
        Set(_body, "uSun", Rgb(theme.Sun) * theme.SunPower);
        Set(_body, "uSky", Rgb(theme.Sky) * theme.AmbientPower);
        Set(_body, "uGround", Rgb(theme.Ground) * theme.AmbientPower);
        Set(_body, "uFog", new Vector3(fog.r, fog.g, fog.b));
        Set(_body, "uFocus", FogSpan is null ? _focus : _eye);
        Set(_body, "uEye", _eye);
        Set(_body, "uTuning", new Vector4(g.LightEdge, g.RimLight, g.ShadowDark, 1f / _shadowMap.Texture.Width));
        Set(_body, "uShade", Rgb(theme.Shade));
        Set(_body, "uPixel", 2 * _tan / _scene.Texture.Height);
        Set(_body, "uFogRange", Fog ? FogSpan ?? (Chasing ? _chaseFog : new Vector2(g.FogStart, g.FogEnd)) : new Vector2(1e5f, 2e5f));
        Set(_body, "uRim", Fog && Chasing ? Rim : NoRim);
        Set(_body, "uMap", new Vector2(Map.Pixels, RimGrow));
        Set(_body, "uMist", Chasing ? 0.62f : 0.5f);
        Set(_body, "uPatch", Rgb(theme.Patch));
        Set(_body, "uPath", new Vector4(Rgb(theme.Path), theme.PathWidth));
        Set(_body, "uAir", new Vector4(theme.Clouds, Time * 0.14f, Time * 0.05f, theme.Lamps));
        Set(_body, "uDrain", Drain);
        SetSlot(_body, "uShadowMap", 1);
        Rlgl.EnableShader(_body.Id);
        Rlgl.ActiveTextureSlot(1);
        Rlgl.EnableTexture(_shadowMap.Depth.Id);
        Rlgl.ActiveTextureSlot(0);
        Rlgl.EnableTexture(_library.Texture.Id);
        foreach (MeshBatch batch in _library.Batches) batch.Draw();

        Rlgl.DisableVertexArray();
        Rlgl.DisableShader();
        Wave.Draw(_view);
        Rlgl.DisableDepthTest();
        Rlgl.EnableColorBlend();
        Rlgl.DisableFramebuffer();

        // Pass 3: glow at a quarter of the size, one axis at a time.
        float glow = quality.Glow != 0 ? g.Glow : 0;
        if (glow > 0)
        {
            Blur(_scene.Texture, _glowA, 1, new Vector2(1.4f / _glowA.Texture.Width, 0));
            Blur(_glowA.Texture, _glowB, 0, new Vector2(0, 1.4f / _glowA.Texture.Height));
        }

        // Pass 4: outline, glow and limited colours.
        Set(_finish, "uTexel", new Vector2(1f / _scene.Texture.Width, 1f / _scene.Texture.Height));
        Set(_finish, "uTuning", new Vector4(quality.Outline != 0 ? g.Outline : 0, g.OutlineDepth, glow, g.ColorBoost));
        // The ink is as wide on every window and scene size.
        Set(_finish, "uInk", new Vector3(g.OutlineWidth * Math.Min(_scene.Texture.Width, _scene.Texture.Height) / 720f, g.OutlineFold, quality.Outline > 1 ? 1 : 0));
        Set(_finish, "uRange", new Vector4(_near, _far, g.Vignette, _slope));
        Set(_finish, "uFade", Chasing ? _inkFade + new Vector2(FocusDepth) : new Vector2(1e5f, 2e5f));
        Set(_finish, "uRim", Fog && Chasing ? Rim : NoRim);
        Set(_finish, "uMap", new Vector2(Map.Pixels, RimGrow));
        Set(_finish, "uAhead", _ahead);
        Set(_finish, "uRight", _half);
        Set(_finish, "uUp", _tall);
        Set(_finish, "uEye", _eye);
        Set(_finish, "uFog", new Vector3(fog.r, fog.g, fog.b));
        Set(_finish, "uSkyTop", Rgb(theme.SkyTop));
        Set(_finish, "uSunWay", sunWay);
        Set(_finish, "uAir", new Vector2(Array.IndexOf(ThemeDef.Airs, theme.Air), Time));
        Set(_finish, "uLand", new Vector4(_focus.X, _focus.Z, MathF.Max(0, _land - 6), Map.Pixels));
        Set(_finish, "uNight", Night);
        Set(_finish, "uMood", new Vector4(Mood, Flash));
        Set(_finish, "uDrain", new Vector2(Drain.Y, Drain.Z));
        SetSlot(_finish, "uDepth", 2);
        SetSlot(_finish, "uGlow", 3);
        Raylib.BeginTextureMode(_finished);
        Raylib.ClearBackground(Color.Black);
        Raylib.BeginShaderMode(_finish);
        Rlgl.ActiveTextureSlot(2);
        Rlgl.EnableTexture(_scene.Depth.Id);
        Rlgl.ActiveTextureSlot(3);
        Rlgl.EnableTexture(_glowB.Texture.Id);
        Rlgl.ActiveTextureSlot(0);
        Copy(_scene.Texture, _finished);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
        if (Spot is { Blur: > 0 } spot)
        {
            // The glow is already in the picture, so its targets are free to hold what is out of focus.
            for (int i = 0; i < 2; i++)
            {
                float step = spot.Blur * (1 + i);
                Smear(i == 0 ? _finished.Texture : _glowB.Texture, _glowA, i == 0, new Vector2(step / _glowA.Texture.Width, 0), spot.Depth);
                Smear(_glowA.Texture, _glowB, false, new Vector2(0, step / _glowA.Texture.Height), spot.Depth);
            }
        }
        foreach (int slot in new[] { 1, 2, 3 }) { Rlgl.ActiveTextureSlot(slot); Rlgl.EnableTexture(0); }
        Rlgl.ActiveTextureSlot(0);
    }

    private void Blur(Texture2D from, RenderTexture2D to, float first, Vector2 step)
    {
        Set(_glow, "uFirst", first);
        Set(_glow, "uStep", step);
        Raylib.BeginTextureMode(to);
        Raylib.ClearBackground(Color.Black); // all of it is replaced, and a phone's chip would first read the old picture back
        Raylib.BeginShaderMode(_glow);
        Copy(from, to);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
    }

    private void Smear(Texture2D from, RenderTexture2D to, bool first, Vector2 step, float depth)
    {
        Set(_behind, "uFirst", first ? 1f : 0f);
        Set(_behind, "uStep", step);
        Set(_behind, "uRange", new Vector3(_near, _far, depth));
        SetSlot(_behind, "uDepth", 2);
        Raylib.BeginTextureMode(to);
        Raylib.ClearBackground(Color.Black);
        Raylib.BeginShaderMode(_behind);
        Rlgl.ActiveTextureSlot(2);
        Rlgl.EnableTexture(_scene.Depth.Id);
        Rlgl.ActiveTextureSlot(0);
        Copy(from, to);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
    }

    /// <summary>Puts the finished picture on the screen.</summary>
    public void Show(Rectangle to, bool smooth)
    {
        Texture2D image = _finished.Texture;
        // More pixels than the screen are already softened by bringing them down.
        smooth &= Percent <= 100;
        if (Spot is { } spot)
        {
            Set(_spotlight, "uTexel", new Vector2(1f / image.Width, 1f / image.Height));
            Set(_spotlight, "uRange", new Vector3(_near, _far, spot.Depth));
            Set(_spotlight, "uSpot", new Vector4(spot.At.X / _viewport.Width, 1 - spot.At.Y / _viewport.Height, (float)_viewport.Width / _viewport.Height, Time));
            Set(_spotlight, "uTuning", new Vector4(spot.Dim, spot.Rays, smooth ? 1 : 0, spot.Floor / _viewport.Height));
            Set(_spotlight, "uRays", new Vector3(spot.Color.R, spot.Color.G, spot.Color.B) / 255);
            Set(_spotlight, "uPower", new Vector2(spot.Power, spot.World));
            SetSlot(_spotlight, "uDepth", 2);
            SetSlot(_spotlight, "uSoft", 3);
            Rlgl.DrawRenderBatchActive();
            Raylib.BeginShaderMode(_spotlight);
            Rlgl.ActiveTextureSlot(2);
            Rlgl.EnableTexture(_scene.Depth.Id);
            Rlgl.ActiveTextureSlot(3);
            Rlgl.EnableTexture(spot.Blur > 0 ? _glowB.Texture.Id : _finished.Texture.Id);
            Rlgl.ActiveTextureSlot(0);
        }
        else if (smooth)
        {
            Set(_smooth, "uTexel", new Vector2(1f / image.Width, 1f / image.Height));
            Raylib.BeginShaderMode(_smooth);
        }
        Raylib.DrawTexturePro(image, new Rectangle(0, 0, image.Width, -image.Height), to, Vector2.Zero, 0, Color.White);
        if (smooth || Spot is not null) Raylib.EndShaderMode();
        if (Spot is null) return;
        foreach (int slot in new[] { 2, 3 }) { Rlgl.ActiveTextureSlot(slot); Rlgl.EnableTexture(0); }
        Rlgl.ActiveTextureSlot(0);
    }

    /// <summary>Draws one target over another; both are stored bottom-up.</summary>
    private static void Copy(Texture2D from, RenderTexture2D to)
    {
        Rlgl.DisableColorBlend();
        Raylib.DrawTexturePro(from, new Rectangle(0, 0, from.Width, -from.Height), new Rectangle(0, 0, to.Texture.Width, to.Texture.Height), Vector2.Zero, 0, Color.White);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableColorBlend();
    }

    /// <summary>A box around what the camera sees, moved in whole shadow pixels so edges do not crawl.</summary>
    private Matrix4x4 SunView(Vector3 way, int pixels)
    {
        // Towards the horizon there is no end: the shadows stop where the fog has begun.
        if (Chasing) return SunBox(way, pixels, 150, 80);
        Vector3 low = OnFloor(new Vector2(_viewport.Width / 2f, _viewport.Height)), high = OnFloor(new Vector2(_viewport.Width / 2f, 0));
        float across = Vector3.Distance(OnFloor(new Vector2(0, _viewport.Height / 2f)), OnFloor(new Vector2(_viewport.Width, _viewport.Height / 2f)));
        float half = MathF.Max(120, MathF.Min(240, MathF.Max(across, Vector3.Distance(low, high)) / 2 + 16));
        return SunBox(way, pixels, half, MathF.Min(40, half * 0.15f));
    }

    private Matrix4x4 SunBox(Vector3 way, int pixels, float half, float ahead)
    {
        Vector3 center = _focus + Vector3.Normalize((_focus - _eye) with { Y = 0 }) * ahead;
        Vector3 up = MathF.Abs(way.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        Matrix4x4 view = Matrix4x4.CreateLookAt(way * 500, Vector3.Zero, up);
        Vector3 c = Vector3.Transform(center, view);
        float unit = half * 2 / pixels;
        view.M41 -= MathF.Round(c.X / unit) * unit;
        view.M42 -= MathF.Round(c.Y / unit) * unit;
        view.M43 -= c.Z + 500;
        const float near = 100, far = 900;
        return view * new Matrix4x4(1 / half, 0, 0, 0, 0, 1 / half, 0, 0, 0, 0, -2 / (far - near), 0, 0, 0, -(far + near) / (far - near), 1);
    }

    private static void Columns(in Matrix4x4 m, Vector4[] into)
    {
        into[0] = new Vector4(m.M11, m.M21, m.M31, m.M41);
        into[1] = new Vector4(m.M12, m.M22, m.M32, m.M42);
        into[2] = new Vector4(m.M13, m.M23, m.M33, m.M43);
        into[3] = new Vector4(m.M14, m.M24, m.M34, m.M44);
    }

    private static Vector3 Rgb(string hex) { (float r, float g, float b) = ThemeDef.Color(hex); return new Vector3(r, g, b); }

    private int At(Shader shader, string name) =>
        _uniforms.TryGetValue((shader.Id, name), out int found) ? found : _uniforms[(shader.Id, name)] = Raylib.GetShaderLocation(shader, name);

    private void Set(Shader s, string name, float value) => Raylib.SetShaderValue(s, At(s, name), &value, ShaderUniformDataType.Float);
    private void Set(Shader s, string name, Vector2 value) => Raylib.SetShaderValue(s, At(s, name), &value, ShaderUniformDataType.Vec2);
    private void Set(Shader s, string name, Vector3 value) => Raylib.SetShaderValue(s, At(s, name), &value, ShaderUniformDataType.Vec3);
    private void Set(Shader s, string name, Vector4 value) => Raylib.SetShaderValue(s, At(s, name), &value, ShaderUniformDataType.Vec4);
    private void SetSlot(Shader s, string name, int slot) => Raylib.SetShaderValue(s, At(s, name), &slot, ShaderUniformDataType.Int);

    public void Dispose() => Dispose(true);
    public void Dispose(bool disposeLibrary)
    {
        foreach (RenderTexture2D t in (RenderTexture2D[])[_scene, _shadowMap, _finished, _glowA, _glowB]) Drop(t);
        foreach (Shader s in (Shader[])[_body, _glow, _finish, _smooth, _behind, _spotlight]) Raylib.UnloadShader(s);
        Wave.Dispose();
        if (disposeLibrary) _library.Dispose();
    }
}
