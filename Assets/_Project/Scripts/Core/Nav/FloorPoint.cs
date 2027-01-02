namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>Yerde bir nokta (metre).</summary>
    public readonly struct FloorPoint
    {
        public FloorPoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double X { get; }
        public double Z { get; }
    }
}
