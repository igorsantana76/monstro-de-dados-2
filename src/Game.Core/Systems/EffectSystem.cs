namespace Game.Core.Systems;

public static class EffectSystem
{
    public static void Run(Simulation sim)
    {
        for (int i = sim.Effects.Count - 1; i >= 0; i--)
        {
            Effect effect = sim.Effects[i];
            effect.Life -= Simulation.StepSeconds;
            if (effect.Life <= 0) sim.Effects.RemoveAt(i);
            else sim.Effects[i] = effect;
        }
    }
}
