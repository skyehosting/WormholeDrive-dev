namespace WormholeDrive.SelfTest;

/// <summary>Chance that throws what a test wants first, and is chance after that.</summary>
internal sealed class Dice(params double[] throws) : Random
{
    private readonly Queue<double> _left = new(throws);

    public override double NextDouble() => _left.TryDequeue(out double next) ? next : base.NextDouble();
}
