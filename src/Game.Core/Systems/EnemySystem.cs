using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Steering, attacks and contact damage.</summary>
public static class EnemySystem
{
    public const int Rising = 9;
    /// <summary>A zombie server waiting to get up again.</summary>
    public const int Down = 10;

    /// <summary>
    /// The part of a step that each enemy can do alone, worked out by the workers before anybody acts: the push of the neighbours and, for
    /// those that only walk, the whole walk. They read the finished grid, the map and the hero, and write only their own enemy. The loop of
    /// <see cref="Run"/> then goes through everybody in order, as always; an enemy whose surroundings changed on the way is put back and
    /// walks there again, so the result never depends on who did the work.
    /// </summary>
    internal sealed class Swarm(Simulation sim) : IJob
    {
        private struct Block { public Position[] Positions; public PreviousPosition[] Previous; public Enemy[] Enemies; public int First, Count; }

        /// <summary>What a walk worked out apart leaves for the loop.</summary>
        public struct Walked
        {
            public bool Ready, Touched;
            public float Distance, Speed;
            public Vector2 Push, Direct;
            /// <summary>The enemy as it was, to put it back.</summary>
            public Enemy Before;
        }

        private Block[] _blocks = new Block[16];
        private int _count;
        private PlayerState _hero = sim.Player;
        private Vector2 _heroAt;
        private bool _shoving;
        public Walked[] Results = new Walked[256];

        /// <summary>Works out what it can. False when there are too few to wake the workers.</summary>
        public bool Prepare()
        {
            if (sim.Workers.Threads <= 1) return false;
            int total = 0;
            _count = 0;
            foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            {
                if (chunk.Count == 0) continue;
                if (_count == _blocks.Length) Array.Resize(ref _blocks, _count * 2);
                _blocks[_count++] = new Block
                {
                    Positions = chunk.GetArray<Position>(), Previous = chunk.GetArray<PreviousPosition>(), Enemies = chunk.GetArray<Enemy>(), First = total, Count = chunk.Count,
                };
                total += chunk.Count;
            }
            if (total == 0 || total < sim.MinSeparationEnemies) return false;
            if (Results.Length < total) Array.Resize(ref Results, Math.Max(total, Results.Length * 2));
            (_hero, _heroAt, _shoving) = (sim.Player, sim.Player.Position, sim.Player.KnockLeft > 0);
            sim.Workers.For(total, 32, this);
            return true;
        }

        /// <summary>Whether what the walks took for granted is still so: a hero that was hit shoves the others.</summary>
        public bool Holds => sim.Player == _hero && _hero.Position == _heroAt && _hero.KnockLeft > 0 == _shoving && sim.FreezeAll <= 0;

        public void Run(int from, int to)
        {
            Combat c = sim.Combat;
            bool waiting = EntranceSystem.Waiting(sim), frozen = sim.FreezeAll > 0, alone = !sim.Coop;
            int b = 0;
            while (from >= _blocks[b].First + _blocks[b].Count) b++;
            for (int at = from; at < to; at++)
            {
                if (at >= _blocks[b].First + _blocks[b].Count) b++;
                ref Block block = ref _blocks[b];
                int i = at - block.First;
                ref Enemy e = ref block.Enemies[i];
                ref Walked result = ref Results[at];
                result.Ready = false;
                // Whoever stands still in this step is not pushed either.
                if (e.State is Down or Rising || frozen || e.Freeze > 0 || e.Stun > 0 || e.Calm > 0 || waiting && !e.Arena) continue;
                EnemyDef def = sim.Content.Enemies[e.Type];
                Vector2 position = block.Positions[i].Value;
                result.Push = PushOf(sim, def, e, position);
                if (alone && def.Kind != EnemyKind.Big && e.Poison <= 0 && e.Cuts <= 0) result.Ready = Walk(c, def, ref e, ref result, position, ref block.Positions[i], ref block.Previous[i]);
            }
        }

        private bool Walk(Combat c, EnemyDef def, ref Enemy e, ref Walked result, Vector2 position, ref Position place, ref PreviousPosition previous)
        {
            // Only while nothing is about to happen that others would notice: those are left for the loop.
            Vector2 toPlayer = _heroAt - position;
            float distance = DetMath.Length(toPlayer);
            switch (def.Kind)
            {
                case EnemyKind.Shoot when e.Timer + Simulation.StepSeconds >= c.ShooterCooldown && distance < c.ShooterRange:
                case EnemyKind.Explode when e.State != 0 || distance < c.ExploderTrigger:
                case EnemyKind.Charger when e.State != 0 || distance < c.ChargerTrigger && e.Timer - Simulation.StepSeconds <= 0:
                case EnemyKind.Thief when e.State != 0 || distance < e.Radius + sim.Balance.PlayerRadius + 1:
                    return false;
            }
            result.Before = e;
            previous.Value = position;
            Age(ref e);
            Vector2 direct = distance > 0.01f ? toPlayer / distance : Vector2.Zero, heading = Heading(sim, _hero, def, ref e, position, direct, distance);
            float speed = SpeedOf(sim, def, ref e, position, distance);
            switch (def.Kind)
            {
                case EnemyKind.Shoot:
                    if (distance < c.ShooterStopDistance) heading = distance < c.ShooterKeepDistance ? -direct : Vector2.Zero;
                    e.Timer += Simulation.StepSeconds;
                    break;
                case EnemyKind.Charger: e.Timer -= Simulation.StepSeconds; break;
                case EnemyKind.Rage: speed *= Rage(c, e); break;
            }
            float reach = e.Radius + sim.Balance.PlayerRadius - 1;
            result.Touched = Go(sim, _hero, def, ref e, position, direct, distance, heading, speed, result.Push, reach, ref place);
            (result.Distance, result.Direct, result.Speed) = (distance, direct, speed);
            return true;
        }
    }

    private static Vector2 PushOf(Simulation sim, EnemyDef def, in Enemy e, Vector2 position) =>
        sim.Grid.Push(position, e.Radius * (!def.IsBig && !e.Tight ? sim.Combat.EnemySpace : 0.6f), 8);

    /// <summary>What passes for everybody, whatever they do.</summary>
    private static void Age(ref Enemy e)
    {
        const float dt = Simulation.StepSeconds;
        e.Flash = MathF.Max(0, e.Flash - dt);
        e.OrbitCooldown = MathF.Max(0, e.OrbitCooldown - dt);
        e.Slow = MathF.Max(0, e.Slow - dt);
        e.Age += dt;
        e.PreviousYaw = e.Yaw;
        if (e.ShownState != e.State) (e.FormerState, e.ShownState, e.StateAge) = (e.ShownState, e.State, 0);
        else e.StateAge += dt;
        e.PierceCooldown = MathF.Max(0, e.PierceCooldown - dt);
        e.Still = true;
    }

    /// <summary>Which way it goes after the hero.</summary>
    private static Vector2 Heading(Simulation sim, PlayerState hero, EnemyDef def, ref Enemy e, Vector2 position, Vector2 direct, float distance)
    {
        if (e.Arena || distance <= Close) return direct;
        if (def.IsBig || e.Tight)
        {
            Vector2 flow = hero.Field.Direction(position);
            return flow != Vector2.Zero ? flow : direct;
        }
        if (--e.Look <= 0)
        {
            // Those that came together do not all look in the same step.
            int steps = sim.Combat.EnemyLookSteps;
            e.Look = e.Way == Vector2.Zero ? 1 + (int)(MathF.Abs(e.Lane) * steps) : steps;
            e.Way = Way(sim, hero, position, distance, e);
        }
        return e.Way;
    }

    private static float SpeedOf(Simulation sim, EnemyDef def, ref Enemy e, Vector2 position, float distance)
    {
        Combat c = sim.Combat;
        // In survival every kind walks at the pace of the clock, in pixels per second, and the difficulty still multiplies it.
        float baseSpeed = sim.Surviving ? SurvivalSystem.Speed(sim) * sim.Foes.EnemySpeed : e.Speed;
        float speed = baseSpeed * (def.IsBig && def.Behavior == "captain" && distance > c.CaptainFar ? c.CaptainFarSpeed : 1) * (e.Slow > 0 ? c.SlowFactor : 1) * (sim.Event?.EnemySpeed ?? 1);
        (int tx, int ty) = Map.TileOf(position);
        return speed * e.Mire.Pace(sim.Map[tx, ty] == Tile.Sand, sim.World_);
    }

    private static float Rage(Combat c, in Enemy e) => 1 + c.RageBoost * (1 - MathF.Max(0, e.Hp) / e.MaxHp);

    /// <summary>One step of the body, once it is known where it wants to go. Returns whether the path came within reach of the hero.</summary>
    private static bool Go(Simulation sim, PlayerState hero, EnemyDef def, ref Enemy e, Vector2 position, Vector2 direct, float distance, Vector2 heading, float speed, Vector2 push, float reach, ref Position place)
    {
        const float dt = Simulation.StepSeconds;
        Combat c = sim.Combat;
        // After hitting somebody, the body all but stops and then picks its pace up again.
        float pace = HitPace(c, e.HitSlow, e.Miniboss || def.IsBig);
        e.HitSlow = MathF.Max(0, e.HitSlow - dt);
        // Somebody being thrown back shoves the common ones out of the way.
        if (hero.KnockLeft > 0 && !e.Miniboss && !def.IsBig && distance < e.Radius + sim.Balance.PlayerRadius + 2)
            position = sim.Map.Move(position, -direct * c.KnockbackShove * dt, e.Radius * 0.7f);

        // Pushed apart a little so the swarm stays readable.
        bool loose = !def.IsBig && !e.Tight;
        Vector2 velocity = heading * speed * pace + push * (loose ? MathF.Max(9, speed * c.EnemySeparation) : 9);
        place.Value = MoveInSteps(sim.Map, position, velocity * dt, e.Radius * 0.7f, hero.Position, reach, out bool touched);
        e.Still = false;
        e.Stride += dt * Math.Clamp(speed / MathF.Max(1, def.Speed), 0.4f, 2);
        if (MathF.Abs(velocity.X) > 2) e.FacingLeft = velocity.X < 0;
        // Bodies look where they go; whoever stands still or shoots looks at the player.
        Vector2 look = heading == Vector2.Zero || def.Kind == EnemyKind.Shoot ? direct : heading;
        if (e.Wind > 0) look = e.Charge;
        if (look != Vector2.Zero) e.Yaw = Angles.Turn(e.Yaw, DetMath.Atan2(look.X, look.Y), c.EnemyTurnSpeed * dt);
        return touched;
    }

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        Combat c = sim.Combat;
        Swarm swarm = sim.Swarm;
        bool prepared = swarm.Prepare();
        (sim.Waves.Longest, sim.Waves.Waiting) = (sim.Waves.Waiting, 0);
        int index = 0;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                int at = index++;
                if (prepared && swarm.Results[at].Ready)
                {
                    ref Swarm.Walked walked = ref swarm.Results[at];
                    if (e.Stun <= 0 && swarm.Holds)
                    {
                        if (walked.Touched) Touched(chunk.Entity(i), ref e, walked.Direct, false, walked.Speed);
                        continue;
                    }
                    // Somebody before it changed what it walked by. A hero's pose may have stunned it meanwhile.
                    float stun = e.Stun;
                    e = walked.Before;
                    e.Stun = stun;
                    positions[i].Value = previous[i].Value;
                }
                Vector2 position = positions[i].Value;
                previous[i].Value = position;
                Age(ref e);
                if (e.State == Down)
                {
                    if ((e.Timer -= dt) <= 0) e.State = 0;
                    continue;
                }
                if (e.Poison > 0)
                {
                    e.Poison -= dt;
                    if ((e.PoisonTick -= dt) <= 0)
                    {
                        e.PoisonTick = c.SpreadSeconds;
                        sim.AddHit(chunk.Entity(i), e.PoisonDamage, false, false, "virus", e.PoisonOwner);
                    }
                }
                if (e.Cuts > 0)
                {
                    if ((e.CutTick -= dt) <= 0)
                    {
                        e.CutTick += c.CutTick;
                        sim.AddHit(chunk.Entity(i), e.CutDamage * e.Cuts * c.CutTick, false, false, "axe", e.CutOwner);
                    }
                    if ((e.CutTime -= dt) <= 0) e.Cuts = 0;
                }
                if (e.State == Rising)
                {
                    float wait = e.Miniboss ? sim.Content.Survival.MinibossRiseSeconds : c.PopupWarning;
                    if (e.Age >= wait) e.State = 0;
                    continue;
                }
                if (sim.FreezeAll > 0 || e.Freeze > 0 || e.Stun > 0) { (e.Freeze, e.Stun) = (MathF.Max(0, e.Freeze - dt), MathF.Max(0, e.Stun - dt)); continue; }

                if (e.Calm > 0) { e.Calm -= dt; continue; }

                EnemyDef def = sim.Content.Enemies[e.Type];
                if (!e.Arena && EntranceSystem.Waiting(sim))
                {
                    // The swarm runs from what is coming, and forgets the attack it was preparing.
                    Vector2 away = position - sim.Entrance!.At;
                    away = away == Vector2.Zero ? Vector2.UnitX : DetMath.Normalize(away);
                    positions[i].Value = sim.Map.Move(position, away * c.BossEntranceFlee * dt, e.Radius * 0.7f);
                    (e.State, e.Timer, e.Still, e.Wind, e.Volley) = (0, 0, false, 0, 0);
                    e.Stride += dt * 1.6f;
                    e.Yaw = Angles.Turn(e.Yaw, DetMath.Atan2(away.X, away.Y), c.EnemyTurnSpeed * dt);
                    continue;
                }
                // Each one goes after whoever is closest.
                sim.UseNearest(position);
                Vector2 toPlayer = sim.Player.Position - position;
                float distance = DetMath.Length(toPlayer);
                Vector2 direct = distance > 0.01f ? toPlayer / distance : Vector2.Zero;
                Vector2 heading = Heading(sim, sim.Player, def, ref e, position, direct, distance);
                BossDef? boss = def.IsBig ? sim.Content.BossOf(def) : null;
                float speed = SpeedOf(sim, def, ref e, position, distance);

                switch (def.Behavior)
                {
                    case "shoot":
                        if (distance < c.ShooterStopDistance) { heading = distance < c.ShooterKeepDistance ? -direct : Vector2.Zero; }
                        e.Timer += dt;
                        if (e.Timer >= c.ShooterCooldown && distance < c.ShooterRange) { e.Timer = 0; Spawning.Shot(sim, position, direct, e.Damage, chunk.Entity(i)); }
                        break;
                    case "explode":
                        if (e.State == 0 && distance < c.ExploderTrigger) { e.State = 1; e.Timer = c.ExploderFuse; }
                        if (e.State == 1)
                        {
                            heading = Vector2.Zero;
                            e.Flash = e.Timer % 0.2f < 0.1f ? 0.05f : 0;
                            e.Timer -= dt;
                            if (e.Timer <= 0)
                            {
                                sim.Effect(EffectKind.Blast, position, position, c.ExploderRadius, 0.3f);
                                foreach (PlayerState p in sim.Players)
                                {
                                    sim.Use(p.Index);
                                    if (DetMath.Distance(p.Position, position) < c.ExploderRadius) DamageSystem.HurtPlayer(sim, e.Damage, source: chunk.Entity(i));
                                }
                                e.Hp = 0;
                                sim.AddHit(chunk.Entity(i), 0, false, false);
                            }
                        }
                        break;
                    case "charger":
                        e.Timer -= dt;
                        if (e.State == 0 && distance < c.ChargerTrigger && e.Timer <= 0)
                        {
                            e.State = 1;
                            e.Timer = c.ChargerWindup;
                            e.Charge = direct;
                            sim.Effect(EffectKind.Warning, position, position + direct * c.ChargerSpeed * c.ChargerSeconds, 3, c.ChargerWindup);
                        }
                        else if (e.State == 1)
                        {
                            heading = Vector2.Zero;
                            if (e.Timer <= 0) { e.State = 2; e.Timer = c.ChargerSeconds; }
                        }
                        else if (e.State == 2)
                        {
                            heading = e.Charge;
                            speed = c.ChargerSpeed;
                            if (e.Timer <= 0) { e.State = 0; e.Timer = 1.5f; }
                        }
                        break;
                    case "thief":
                        if (e.State == 1)
                        {
                            heading = -direct;
                            if ((e.Timer -= dt) <= 0) e.State = 0;
                        }
                        else if (distance < e.Radius + sim.Balance.PlayerRadius + 1 && sim.Player.Bits > 0 && sim.Player.RollTime <= 0)
                        {
                            int taken = Math.Min(c.ThiefSteal, sim.Player.Bits);
                            sim.Player.Bits -= taken;
                            e.Stolen += taken;
                            e.State = 1;
                            e.Timer = c.ThiefFleeSeconds;
                            sim.Tell("stolen");
                        }
                        break;
                    case "rage":
                        speed *= Rage(c, e);
                        break;
                    case "boss" or "captain":
                        if (boss is null) break;
                        // A captain attacks only who is within reach, and leaves the floor to the boss of the map once it is there.
                        if (def.Behavior == "captain" && e.Wind <= 0 && e.Volley == 0 && (sim.BossCalled || distance > Range(c, boss, e))) { e.Timer = MathF.Min(e.Timer + dt * boss.Tempo, c.BossRest); break; }
                        // The floor holds one warning at a time: whoever has waited the longest goes first.
                        // A captain between volleys keeps its place in the queue, or another one could take the floor forever.
                        if (def.Behavior == "captain" && e.Wind <= 0 && e.Timer >= c.BossRest && boss.Attacks[e.State % boss.Attacks.Length] is not ("ring" or "spiral" or "summon" or "cross"))
                        {
                            sim.Waves.Waiting = MathF.Max(sim.Waves.Waiting, e.Timer);
                            if (e.Timer < sim.Waves.Longest - 0.01f) { e.Timer += dt * boss.Tempo; break; }
                        }
                        Boss(sim, chunk.Entity(i), ref e, boss, position, direct, ref heading, ref speed);
                        break;
                }

                float reach = (boss is null ? e.Radius : boss.Hitbox * ScaleOf(e)) + sim.Balance.PlayerRadius - 1;
                bool touched = Go(sim, sim.Player, def, ref e, position, direct, distance, heading, speed, prepared ? swarm.Results[at].Push : PushOf(sim, def, e, position), reach, ref positions[i]);

                // The boxes of a big one reach far to its sides: any player may be against them, not only the one it goes after.
                if (boss is { Boxes.Length: > 0 })
                {
                    Body body = GridSystem.BodyOf(sim, e, position);
                    PlayerState hunted = sim.Player;
                    foreach (PlayerState p in sim.Players)
                    {
                        if (p.Downed || p.Choosing || body.Gap(p.Position) >= sim.Balance.PlayerRadius - 1) continue;
                        sim.Use(p.Index);
                        Vector2 off = p.Position - position;
                        Touched(chunk.Entity(i), ref e, off == Vector2.Zero ? Vector2.Zero : DetMath.Normalize(off), true, speed);
                    }
                    sim.Use(hunted.Index);
                }
                else if (touched) Touched(chunk.Entity(i), ref e, direct, boss is not null, speed);
            }
        }

        void Touched(Entity self, ref Enemy e, Vector2 way, bool big, float speed)
        {
            if (DamageSystem.HurtPlayer(sim, e.Damage, big, self))
            {
                sim.Player.Knock = way * KnockbackDistance(c, speed);
                sim.Player.KnockLeft = c.KnockbackSeconds;
                e.HitSlow = c.HitSlowSeconds + c.HitRecoverSeconds;
            }
            if (sim.Stats["thorns"] > 0 && e.OrbitCooldown <= 0)
            {
                e.OrbitCooldown = c.ThornsInterval;
                sim.AddHit(self, sim.Stats["thorns"], false, false);
            }
        }
    }

    /// <summary>From here on everybody goes straight for the player.</summary>
    private const float Close = 40;

    /// <summary>
    /// Straight to the player when nothing is in between; otherwise to the farthest point of the way that is in sight. Each keeps to its own
    /// side, less and less as it arrives, and not at all where there is no room.
    /// </summary>
    private static Vector2 Way(Simulation sim, PlayerState hero, Vector2 from, float distance, in Enemy e)
    {
        Combat c = sim.Combat;
        float body = e.Radius * 0.7f * 1.42f; // bodies are square for the walls: a corner reaches farther
        Vector2 to = hero.Position;
        if (distance > c.EnemySight || !sim.Map.Clear(from, to, body)) to = hero.Field.Farthest(sim.Map, from, body, 10);
        Vector2 way = to - from;
        float length = DetMath.Length(way);
        if (length < 0.1f) return Vector2.Zero;
        way /= length;
        float lane = e.Lane * c.EnemyLane * Math.Clamp((distance - Close) / 80, 0, 1);
        if (lane != 0)
        {
            Vector2 aside = to + new Vector2(-way.Y, way.X) * lane;
            if (sim.Map.Clear(from, aside, body)) return DetMath.Normalize(aside - from);
        }
        return way;
    }

    /// <summary>Attacks in the order bosses.json lists them; each is telegraphed or readable.</summary>
    private static void Boss(Simulation sim, Entity self, ref Enemy e, BossDef boss, Vector2 position, Vector2 direct,
        ref Vector2 heading, ref float speed)
    {
        Combat c = sim.Combat;
        // Below the enrage line everything comes faster.
        bool enraged = e.Hp < e.MaxHp * boss.EnrageAt;
        float tempo = boss.Tempo * (enraged ? boss.EnrageTempo : 1);
        float dt = Simulation.StepSeconds, step = dt * tempo;
        float before = e.Timer;
        e.Timer += step;
        switch (boss.Attacks[e.State % boss.Attacks.Length])
        {
            case "cone" or "slam" or "halo" or "petals" or "square" or "plus" or "spears" or "fan":
                if (!Marked(sim, self, ref e, boss, enraged, position, direct, ref heading)) return;
                break;
            case "ring":
                if (e.Timer < c.BossRingCooldown) return;
                for (int k = 0; k < c.BossRingShots; k++)
                {
                    float a = k * MathF.Tau / c.BossRingShots + e.State;
                    Spawning.Shot(sim, position, new Vector2(DetMath.Cos(a), DetMath.Sin(a)), e.Damage * c.BossRingDamage, self);
                }
                break;
            case "charge":
                if (e.Volley == 0)
                {
                    if (e.Wind <= 0)
                    {
                        if (e.Timer < c.BossRest || AreaSystem.Busy(sim)) return;
                        // It runs where the warning points, however the player moves meanwhile, and as wide as it hurts.
                        Body body = GridSystem.BodyOf(sim, e, position);
                        float skin = sim.Balance.PlayerRadius - 1, ahead = (body.Boxed ? body.Long : boss.Hitbox * ScaleOf(e)) + skin, half = (body.Boxed ? body.Wide : boss.Hitbox * ScaleOf(e)) + skin;
                        // Whoever is wide gives more time to walk out of its way.
                        float warning = MathF.Max(c.BossChargeWarning * boss.Warning, c.BossChargeNotice + half / c.BossChargeWalk);
                        Mark(sim, self, ref e, AreaKind.Lane, position, direct, warning, 0, c.BossChargeSpeed * c.BossChargeSeconds + ahead, 0, half);
                    }
                    else if (Winding(ref e)) { heading = Vector2.Zero; return; }
                    else { e.Volley = 1; e.Timer = 0; }
                    heading = Vector2.Zero;
                    return;
                }
                if (e.Timer < c.BossChargeSeconds * tempo) { heading = e.Charge; speed = c.BossChargeSpeed; return; }
                break;
            case "strikes" or "rain":
                if (e.Timer < c.BossStrikeCooldown || AreaSystem.Busy(sim)) return;
                for (int k = 0; k < c.BossStrikes; k++)
                {
                    Vector2 at = sim.Player.Position + new Vector2(sim.CombatRng.Range(-c.BossStrikeSpread, c.BossStrikeSpread), sim.CombatRng.Range(-c.BossStrikeSpread, c.BossStrikeSpread));
                    if (k == 0) at = sim.Player.Position;
                    sim.Strikes.Add(new Zone { Position = at, Radius = c.BossStrikeRadius, Life = c.BossStrikeDelay, Damage = e.Damage, Source = self });
                }
                if (boss.Attacks[e.State % boss.Attacks.Length] == "strikes") for (int k = 0; k < c.BossHelpers; k++) Spawning.Around(sim, sim.Content.EnemyIndex("swarm"), position, 30);
                break;
            case "summon":
                if (e.Timer < 1.6f) return;
                for (int k = 0; k < c.BossSummonCount; k++) Spawning.Around(sim, sim.Content.EnemyIndex(boss.Summon), position, 36);
                break;
            case "spiral":
                heading = Vector2.Zero;
                if ((int)(before / 0.18f) != (int)(e.Timer / 0.18f))
                    for (int k = 0; k < c.BossSpiralShots; k++)
                    {
                        float a = k * MathF.Tau / c.BossSpiralShots + e.Timer * 1.7f;
                        Spawning.Shot(sim, position, new Vector2(DetMath.Cos(a), DetMath.Sin(a)), e.Damage * c.BossRingDamage, self);
                    }
                if (e.Timer < c.BossSpiralSeconds) return;
                break;
            case "cross":
                if (e.Timer < c.BossRingCooldown) return;
                for (int arm = 0; arm < 4; arm++)
                {
                    float a = arm * MathF.PI / 2 + (e.State % 2) * MathF.PI / 4;
                    var dir = new Vector2(DetMath.Cos(a), DetMath.Sin(a));
                    for (int k = 0; k < c.BossCrossShots; k++) Spawning.Shot(sim, position + dir * (10 + k * 9), dir, e.Damage * c.BossRingDamage, self);
                }
                break;
        }
        e.State = (e.State + 1) % Math.Min(boss.Attacks.Length, Rising);
        (e.Timer, e.Wind, e.Volley) = (0, 0, 0);
    }

    /// <summary>
    /// The attacks that mark the floor first. The boss walks for a while, stands still for the whole warning and strikes. An angry one walks
    /// less, but the warning always lasts what the file says: it is the time to get out.
    /// </summary>
    /// <returns>Whether the attack is over.</returns>
    private static bool Marked(Simulation sim, Entity self, ref Enemy e, BossDef boss, bool enraged, Vector2 position, Vector2 direct, ref Vector2 heading)
    {
        Combat c = sim.Combat;
        int turn = e.State % boss.Attacks.Length;
        string attack = boss.Attacks[turn];
        if (e.Wind > 0)
        {
            heading = Vector2.Zero;
            if (Winding(ref e)) return false;
            int volleys = attack switch { "petals" => c.BossPetalVolleys, "spears" => c.SpearVolleys, "cone" when enraged => c.BossEnragedCones, _ => 1 };
            if (++e.Volley >= volleys) return true;
        }
        // The first blow waits for the walk; the ones after it only for the floor to be free.
        if (e.Volley == 0 && e.Timer < c.BossRest || AreaSystem.Busy(sim)) return false;
        heading = Vector2.Zero;
        const float degree = MathF.PI / 180;
        float damage = e.Damage * c.BossAreaDamage, size = boss.Reach * ScaleOf(e), late = boss.Warning;
        Element element = boss.Elements.Length > turn ? Enum.Parse<Element>(boss.Elements[turn], ignoreCase: true) : Element.None;
        switch (attack)
        {
            case "cone":
                Mark(sim, self, ref e, AreaKind.Cone, position, direct, c.BossConeWarning * late, damage, c.BossConeReach * size, 0, c.BossConeAngle / 2 * degree, element);
                break;
            case "slam":
                Mark(sim, self, ref e, AreaKind.Circle, position, direct, c.BossSlamWarning * late, damage, c.BossSlamReach * size, element: element);
                break;
            case "halo":
                Mark(sim, self, ref e, AreaKind.Halo, position, direct, c.BossHaloWarning * late, damage, c.BossHaloReach * size, c.BossHaloInner * size, element: element);
                break;
            case "petals":
                // Each round falls where the one before left the floor free.
                Vector2 first = e.Volley == 0 ? direct : Turned(e.Charge, MathF.PI / c.BossPetals);
                for (int k = c.BossPetals - 1; k >= 0; k--)
                    Mark(sim, self, ref e, AreaKind.Cone, position, Turned(first, k * MathF.Tau / c.BossPetals), c.BossPetalWarning * late, damage, c.BossPetalReach * size, 0, c.BossPetalAngle / 2 * degree, element);
                break;
            case "square":
                Mark(sim, self, ref e, AreaKind.Square, position, direct, c.SquareWarning * late, damage, c.SquareReach * size, element: element);
                break;
            case "plus":
                Mark(sim, self, ref e, AreaKind.Plus, position, direct, c.PlusWarning * late, damage, c.PlusReach * size, 0, c.PlusWidth / 2 * size, element);
                break;
            case "spears":
                Mark(sim, self, ref e, AreaKind.Spear, position, direct, c.SpearWarning * late, damage, c.SpearReach * size, 0, c.SpearWidth / 2 * size, element);
                break;
            case "fan":
                // The middle one last: it is where the thrower looks.
                foreach (int k in (ReadOnlySpan<int>)[-1, 1, 0])
                    Mark(sim, self, ref e, AreaKind.Spear, position, Turned(direct, k * c.SpearFanAngle * degree), c.SpearWarning * late, damage, c.SpearReach * size, 0, c.SpearWidth / 2 * size, element);
                break;
        }
        return false;
    }

    private static Vector2 Turned(Vector2 way, float angle)
    {
        (float sin, float cos) = DetMath.SinCos(angle);
        return new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos);
    }

    private static float ScaleOf(in Enemy e) => e.Scale > 0 ? e.Scale : 1;

    /// <summary>From how far a captain starts its next attack.</summary>
    private static float Range(Combat c, BossDef boss, in Enemy e) => boss.Reach * ScaleOf(e) * boss.Attacks[e.State % boss.Attacks.Length] switch
    {
        "cone" => c.BossConeReach, "slam" => c.BossSlamReach, "halo" => c.BossHaloReach, "petals" => c.BossPetalReach, "square" => c.SquareReach,
        "plus" => c.PlusReach, "spears" or "fan" => c.SpearReach, "charge" => c.BossChargeSpeed * c.BossChargeSeconds, _ => c.CaptainFar,
    } * 0.9f;

    private static void Mark(Simulation sim, Entity self, ref Enemy e, AreaKind kind, Vector2 at, Vector2 way, float warning, float damage, float reach, float inner = 0, float half = 0, Element element = Element.None)
    {
        if (way == Vector2.Zero) way = Vector2.UnitY;
        (e.Wind, e.Charge) = (warning, way);
        sim.Areas.Add(new Area { Kind = kind, Element = element, Position = at, Yaw = DetMath.Atan2(way.X, way.Y), Reach = reach, Inner = inner, Half = half, Life = warning, Warning = warning, Damage = damage, Boss = self });
    }

    /// <summary>One more step of a warning, with the body blinking; false when it ends.</summary>
    private static bool Winding(ref Enemy e)
    {
        e.Wind -= Simulation.StepSeconds;
        if (e.Wind <= 0) return false;
        e.Flash = e.Wind % 0.25f < 0.12f ? 0.05f : 0;
        return true;
    }

    /// <summary>No step crosses more than a quarter of a floor tile, so a fast body cannot jump over a wall or past the hero.</summary>
    private const float MoveStep = Map.TileSize / 4f;

    /// <summary>
    /// Walks along <paramref name="delta"/> in small steps and says whether the way came within <paramref name="reach"/>
    /// of the target, so a body that crosses the hero in a single fast step still touches.
    /// </summary>
    private static Vector2 MoveInSteps(Map map, Vector2 from, Vector2 delta, float radius, Vector2 target, float reach, out bool touched)
    {
        touched = false;
        float length = DetMath.Length(delta);
        if (length <= 0)
        {
            touched = Vector2.DistanceSquared(from, target) < reach * reach;
            return from;
        }
        int parts = Math.Max(1, (int)DetMath.Ceiling(length / MoveStep));
        Vector2 part = delta / parts;
        for (int k = 0; k < parts; k++)
        {
            Vector2 next = map.Move(from, part, radius);
            Vector2 line = next - from;
            float len2 = line.LengthSquared();
            float along = len2 > 0 ? Math.Clamp(Vector2.Dot(target - from, line) / len2, 0, 1) : 0;
            if (Vector2.DistanceSquared(from + line * along, target) < reach * reach) touched = true;
            from = next;
        }
        return from;
    }

    /// <summary>
    /// How far a blow throws the hero: the base distance, growing in proportion to the speed of whoever hit,
    /// up to the ceiling. Slower enemies still use the base distance.
    /// </summary>
    public static float KnockbackDistance(Combat c, float speed)
    {
        if (c.KnockbackPixels <= 0) return 0;
        float most = MathF.Max(1, c.KnockbackMaxPixels / c.KnockbackPixels);
        return c.KnockbackPixels * Math.Clamp(speed / MathF.Max(1, c.KnockbackSpeedFrom), 1, most);
    }

    /// <summary>The share of its speed an enemy has <paramref name="left"/> seconds before it is over the blow it gave.</summary>
    public static float HitPace(Combat c, float left, bool big)
    {
        if (left <= 0) return 1;
        float slow = c.HitSlow * (big ? c.HitSlowBig : 1);
        return 1 - slow * (left > c.HitRecoverSeconds ? 1 : left / c.HitRecoverSeconds);
    }
}
