namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>Zemin ya da tavan kutusunun merkezi ve boyutu (metre). Y yüksekliktir.</summary>
    public readonly struct SurfaceBox
    {
        public double CenterX { get; }
        public double CenterY { get; }
        public double CenterZ { get; }
        public double SizeX { get; }
        public double SizeY { get; }
        public double SizeZ { get; }

        public SurfaceBox(
            double centerX, double centerY, double centerZ,
            double sizeX, double sizeY, double sizeZ)
        {
            CenterX = centerX;
            CenterY = centerY;
            CenterZ = centerZ;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
        }
    }
}
