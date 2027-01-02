namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>Yerde duran bir şeyin üstten görünen dikdörtgeni (metre).</summary>
    public readonly struct FloorBox
    {
        public FloorBox(double minX, double minZ, double maxX, double maxZ)
        {
            MinX = minX;
            MinZ = minZ;
            MaxX = maxX;
            MaxZ = maxZ;
        }

        public double MinX { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxZ { get; }
    }
}
