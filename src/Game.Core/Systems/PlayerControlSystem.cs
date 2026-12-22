using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class PlayerControlSystem
{
    public const float Speed = 80f; // virtual pixels per second

    public static void Run(World world, Entity player, in InputSnapshot input)
    {
        Vector2 move = input.Move;
        if (move.LengthSquared() > 1f) move = Vector2.Normalize(move);

        world.Get<Velocity>(player).Value = move * Speed;
        ref Player state = ref world.Get<Player>(player);
        if (move.X != 0) state.FacingLeft = move.X < 0;
        state.WalkTime = move == Vector2.Zero ? 0 : state.WalkTime + Simulation.StepSeconds * move.Length();
    }
}
