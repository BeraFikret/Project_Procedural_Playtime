using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>Bir duvar kutusunun dünyadaki yeri ve boyutu (metre). Burada Y yükseklik, Z kuzeydir.</summary>
    public readonly struct WallPlacement
    {
        public WallAxis Axis { get; }

        /// <summary>Kenarın sahibi olan hücre (CellCoord.Y dünyadaki Z'dir).</summary>
        public CellCoord Cell { get; }

        public double CenterX { get; }
        public double CenterY { get; }
        public double CenterZ { get; }
        public double SizeX { get; }
        public double SizeY { get; }
        public double SizeZ { get; }

        public WallPlacement(
            WallAxis axis, CellCoord cell,
            double centerX, double centerY, double centerZ,
            double sizeX, double sizeY, double sizeZ)
        {
            Axis = axis;
            Cell = cell;
            CenterX = centerX;
            CenterY = centerY;
            CenterZ = centerZ;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
        }
    }
}
