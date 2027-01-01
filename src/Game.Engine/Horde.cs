using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// The enemies on the screen. The main thread decides who is seen and takes their places in the drawing; the workers dress and pose them.
public sealed partial class GameApp
{
    private Horde? _horde;

    private void DrawEnemies(Simulation sim, float alpha, float ahead) => (_horde ??= new Horde(this)).Draw(sim, alpha, ahead);

    private sealed class Horde(GameApp app) : ICrowd
    {
        private struct Block { public Position[] Positions; public PreviousPosition[] Previous; public Enemy[] Enemies; public Entity[] Entities; }

        /// <summary>How big a body is and how it stands, for the body itself and for what floats around it.</summary>
        private readonly record struct Shape(float Size, float Tall, float Lift, float Opacity);

        private Block[] _blocks = new Block[16];
        private Simulation _sim = null!;
        private float _alpha, _ahead;
        private Color _pawn;
        private float _rises; // seconds that a new enemy takes to come up from the ground; 0 when it only fades in

        public void Draw(Simulation sim, float alpha, float ahead)
        {
            (_sim, _alpha, _ahead, _pawn) = (sim, alpha, ahead, PawnColor(sim.Area));
            _rises = (app._stage.Chasing ? app.Sight != app._content.View.Levels[0] : app.ZoomOf(app.LensShape) < 100) ? app._content.View.RiseSeconds : 0;
            int block = 0;
            foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            {
                if (chunk.Count == 0) continue;
                if (block == _blocks.Length) Array.Resize(ref _blocks, block * 2);
                ref Block b = ref _blocks[block];
                b = new Block { Positions = chunk.GetArray<Position>(), Previous = chunk.GetArray<PreviousPosition>(), Enemies = chunk.GetArray<Enemy>(), Entities = chunk.Entities };
                for (int i = 0; i < chunk.Count; i++)
                {
                    ref Enemy e = ref b.Enemies[i];
                    Vector2 at = Vector2.Lerp(b.Previous[i].Value, b.Positions[i].Value, alpha);
                    EnemyDef def = app._content.Enemies[e.Type];
                    if (!app.Seen(at, def.IsBig ? 90 : 26)) continue;
                    bool skeleton = IsSkeleton(e);
                    Model3D body = skeleton ? app._bones.Body : e.Miniboss && def.Behavior != "captain" ? app._bigTank : app._enemies[e.Type];
                    int member = block << 16 | i;
                    if (skeleton) app._bones.Draw(app._stage, e.Frame, this, member);
                    else app._stage.Add(body, this, member);
                    if (e.Miniboss && (e.State == EnemySystem.Rising || e.State == 0 && e.FormerState == EnemySystem.Rising)) Rise(ref b.Enemies[i], at, b.Entities[i].Id);
                    bool frozen = e.Freeze > 0 || sim.FreezeAll > 0;
                    if (def.IsBig || frozen || e.Elite || e.Guardian || e.Cuts > 0 || e.Stun > 0 || e.Poison > 0) Around(e, def, at, ShapeOf(e, def, at, b.Entities[i].Id, body, skeleton), frozen);
                }
                block++;
            }
        }

        private bool IsSkeleton(in Enemy e) => e.Frame.Size > 0 || !e.Miniboss && app._enemies[e.Type] == app._bones.Body;

        /// <summary>Each one changes pose at its own moment, so a crowd does not tick together.</summary>
        private static float OffsetOf(int id) => id * 0.37f;

        private Shape ShapeOf(in Enemy e, EnemyDef def, Vector2 at, int id, Model3D body, bool skeleton)
        {
            Graphics g = app._content.Graphics;
            bool boss = def.IsBig && def.Behavior == "boss", captain = def.IsBig && !boss;
            float age = e.Age + _ahead;
            float size = (captain ? e.Scale > 0 ? e.Scale : 1 : SizeOf(_sim, boss, e.Miniboss, e.Elite)) * Skeletons.Scale(app._content.Skeletons, e.Frame), tall = skeleton ? app._bones.Height(e.Frame) : body.Height, opacity = Math.Clamp(age / g.SpawnFade, 0, 1), lift = 0;
            if (e.State == EnemySystem.Rising)
            {
                float rise = e.Miniboss ? _sim.Content.Survival.MinibossRiseSeconds : _sim.Combat.PopupWarning;
                float up = Math.Clamp(age / MathF.Max(0.01f, rise), 0, 1);
                lift = (Ease(up) - 1) * tall * size;
                opacity = 1;
            }
            else if (_rises > 0 && age < _rises)
            {
                // Seen from far, who arrives simply comes up from the ground (asked for by Igor).
                lift = (Ease(age / _rises) - 1) * tall * size;
                opacity = 1;
            }
            if (!def.IsBig) lift += app._afloat * (5 + 2.5f * MathF.Sin((_sim.Time + _ahead) * 1.7f + OffsetOf(id)));
            if (app.Staged) opacity *= e.Killer && app._falling ? 1 : app.FallOpacity(at, tall * size * 0.4f);
            return new Shape(size, tall, lift, opacity);
        }

        /// <summary>A miniboss of the survival: dust, a roar and a tremor as it starts rising, and a burst when it is on the floor.</summary>
        private void Rise(ref Enemy e, Vector2 at, int id)
        {
            if (e.State == EnemySystem.Rising)
            {
                float age = e.Age + _ahead, rise = _sim.Content.Survival.MinibossRiseSeconds, up = Math.Clamp(age / MathF.Max(0.01f, rise), 0, 1);
                if (app._riseSeen.Add(id))
                {
                    app._shake = MathF.Max(app._shake, 0.6f);
                    app.Play("roar");
                    app._particles.Burst(At(at, 2), 32, 100, Dust, 4f, 0.9f);
                }
                if (app._stepTime > 0 && up < 1)
                {
                    float a = app._particles.Random(0, MathF.Tau), around = e.Radius * app._particles.Random(0.3f, 1);
                    app._particles.Add(At(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * around, 1),
                        new Vector3(app._particles.Random(-24, 24), app._particles.Random(26, 68), app._particles.Random(-24, 24)), Dust, app._particles.Random(1.6f, 3.2f), 0.6f, 140);
                }
            }
            else if (app._roseSeen.Add(id))
            {
                app._shake = MathF.Max(app._shake, 0.65f);
                app._particles.Burst(At(at, 2), 30, 110, Dust, 4.2f, 0.8f);
            }
        }

        /// <summary>Called by whichever thread poses this one: it writes nothing but the pose this enemy holds.</summary>
        public void Dress(int member, Model3D model, ref CrowdPose pose)
        {
            ref Block b = ref _blocks[member >> 16];
            int i = member & 0xFFFF;
            ref Enemy e = ref b.Enemies[i];
            Graphics g = app._content.Graphics;
            EnemyDef def = app._content.Enemies[e.Type];
            Vector2 at = Vector2.Lerp(b.Previous[i].Value, b.Positions[i].Value, _alpha);
            bool big = def.IsBig, skeleton = IsSkeleton(e);
            float step = app.AnimationStep, offset = OffsetOf(b.Entities[i].Id), stride = (e.Stride + (e.Still ? 0 : _ahead)) * g.EnemyRate;
            float clock = _sim.Time + _ahead + offset, held = AnimationClock.Hold(clock, step), then = _ahead - (clock - held);
            int tick = AnimationClock.Tick(clock, step);
            // A skeleton and its armour may be dressed at once: both would write the same, and the stride goes first so that nobody reads an old one.
            if (tick != Volatile.Read(ref e.PoseTick) || step <= 0)
            {
                e.PoseStride = stride;
                Volatile.Write(ref e.PoseTick, tick);
            }
            else stride = e.PoseStride;
            Shape shape = ShapeOf(e, def, at, b.Entities[i].Id, model, skeleton);
            // A blow squashes the body, which springs back.
            float blow = Math.Clamp((e.Flash - _ahead) / 0.08f, 0, 1), squash = blow * g.HitSquash, size = shape.Size;
            pose.World = Matrix4x4.CreateScale(size * (1 + squash * 0.7f), size * (1 - squash), size * (1 + squash * 0.7f))
                * Matrix4x4.CreateRotationY(Angles.Lerp(e.PreviousYaw, e.Yaw, _alpha)) * Matrix4x4.CreateTranslation(At(at, shape.Lift));
            Color tint = e.State == EnemySystem.Down ? Ash : e.Poison > 0 ? new Color(160, 255, 120, 255) : e.Freeze > 0 || _sim.FreezeAll > 0 || e.Slow > 0 ? Cold
                : def.Behavior == "rage" ? Mix(Color.White, new Color(255, 120, 90, 255), 1 - e.Hp / e.MaxHp) : skeleton ? _pawn : Color.White;
            pose.Look = new Look(tint, blow * 0.75f, 0, shape.Opacity, e.Killer && app._falling ? Surface.Hero : Surface.Body);
            if (skeleton) { pose.Blend(new Play(model.Clip(Bones.Gait(e.Frame)), stride + offset, 1)); return; }
            float mix = Ease(Math.Clamp((e.StateAge + then) / g.BlendSeconds, 0, 1));
            // Bosses walk between attacks: the attack shows while its timer runs.
            float calm = big ? 0.25f : 0;
            pose.Blend(
                new Play(model.Clip(ActionOf(def, e.FormerState)), stride + offset, (1 - mix) * (1 - calm)),
                new Play(model.Clip(e.Calm > 0 ? Motion.Cast : ActionOf(def, e.ShownState)), e.State is 0 && !big ? stride + offset : MathF.Max(0, e.StateAge + then), mix * (1 - calm)),
                new Play(big ? model.Clip(Motion.Move) : null, stride, calm), new Play(model.Clip(Motion.Always), held, 1, true));
        }

        /// <summary>The action that shows an enemy's state.</summary>
        private Motion ActionOf(EnemyDef def, int state)
        {
            if (def.IsBig)
            {
                foreach (BossDef boss in app._content.Bosses)
                    if (boss.Id == def.Id)
                        return boss.Attacks[state % boss.Attacks.Length] switch { "charge" => Motion.Charge, "strikes" or "summon" or "slam" or "halo" or "square" or "plus" => Motion.Slam, _ => Motion.Cast };
                return Motion.Move;
            }
            return state switch
            {
                0 => Motion.Move,
                1 when def.Behavior is "explode" or "charger" => Motion.Windup,
                2 when def.Behavior == "charger" => Motion.Charge,
                EnemySystem.Down => Motion.Down,
                _ => Motion.Move,
            };
        }

        /// <summary>Ice, crown, light, wounds and stars: what a few of them have around the body. It may draw lots, so it stays with the main thread, in order.</summary>
        private void Around(in Enemy e, EnemyDef def, Vector2 at, in Shape shape, bool frozen)
        {
            Stage stage = app._stage;
            Particles particles = app._particles;
            float age = e.Age + _ahead, tall = shape.Tall, size = shape.Size, lift = shape.Lift;
            if (frozen && !def.IsBig) stage.Ball(At(at, tall * size * 0.4f), tall * 0.62f * size, Cold, 0.28f);
            if (e.Elite) stage.Add(app._crown, At(at, tall * size + 4 + lift), 0, age, Look.Plain);
            if (e.Guardian) stage.Add(app._guardian, At(at, tall + 12), 0, age, Look.Plain);
            if (def.Behavior == "boss") stage.Lamp(At(at, 30), 130, Danger, 0.6f);
            float top = tall * size + 3 + lift + (e.Elite ? 8 : 0);
            for (int k = 0; k < e.Cuts; k++)
                stage.Cube(At(at, top) + stage.Right * ((k - (e.Cuts - 1) / 2f) * 2.8f), new Vector3(1.3f, 3, 1.3f), Blood, 1, 0, 0.4f);
            if (e.Cuts > 0 && app._stepTime > 0 && particles.Random(0, 1) < 0.02f * e.Cuts) particles.Add(At(at, 8), new Vector3(0, 12, 0), Blood, 1.6f, 0.5f, 60);
            if (e.Stun > 0)
                for (int k = 0; k < 3; k++)
                {
                    float a = age * 5 + k * MathF.Tau / 3;
                    stage.Cube(At(at, top + 1) + new Vector3(MathF.Cos(a) * 5, 0, MathF.Sin(a) * 5), new Vector3(1.8f), Ui.Gold, 1, a, a);
                }
            if (e.Poison > 0 && app._stepTime > 0 && particles.Random(0, 1) < 0.08f) particles.Add(At(at, 8), new Vector3(0, 20, 0), Toxic, 1.8f, 0.6f, -10);
        }
    }
}
