namespace Game.Core.Systems;

public static class EffectSystem
{
    /// <param name="pace">Below 1, in slow motion.</param>
    public static void Run(Simulation sim, float pace = 1)
    {
        for (int i = sim.Effects.Count - 1; i >= 0; i--)
        {
            Effect effect = sim.Effects[i];
            effect.Life -= Simulation.StepSeconds * pace;
            if (effect.Life <= 0) sim.Effects.RemoveAt(i);
            else sim.Effects[i] = effect;
        }
    }
}
