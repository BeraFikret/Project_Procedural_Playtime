using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Kapak parçasının kutusu, kapağın yerel çerçevesinde (metre): merkez ve tam ölçü.</summary>
    public readonly struct CoverBox
    {
        public Vec3 Center { get; }
        public Vec3 Size { get; }

        public CoverBox(double x0, double x1, double y0, double y1, double z0, double z1)
        {
            Center = new Vec3((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5);
            Size = new Vec3(x1 - x0, y1 - y0, z1 - z0);
        }

        public double MinX => Center.X - Size.X * 0.5;
        public double MaxX => Center.X + Size.X * 0.5;

        public override string ToString() => $"{Center} {Size}";
    }
}
