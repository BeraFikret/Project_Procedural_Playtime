namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>Derinlik eğrisinin bir noktası: spawn'ın altında metre ve o derinlikteki ağırlık (0 = çıkmaz).</summary>
    public readonly struct ModuleDepthPoint
    {
        public int DepthMeters { get; }
        public int Weight { get; }

        public ModuleDepthPoint(int depthMeters, int weight)
        {
            DepthMeters = depthMeters;
            Weight = weight;
        }

        public override string ToString() => $"{DepthMeters} m: {Weight}";
    }
}
