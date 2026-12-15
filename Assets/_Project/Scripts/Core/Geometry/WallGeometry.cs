using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>Bir kenardaki duvarın nerede ve ne boyutta duracağını hesaplar.</summary>
    public static class WallGeometry
    {
        /// <summary>
        /// Hücrenin kuzey ya da doğu kenarındaki duvarın kutusu. Duvarın var olup olmadığına bakmaz;
        /// ona WallRules / ChunkData karar verir.
        /// </summary>
        public static WallPlacement ForEdge(WorldSettings settings, CellCoord cell, WallAxis axis)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            double cs = settings.CellSizeMeters;
            double height = settings.WallHeightMeters;
            double thickness = settings.WallThicknessMeters;

            // Köşelerde boşluk kalmasın diye duvar, kenardan kalınlık kadar uzundur.
            double length = cs + thickness;

            switch (axis)
            {
                case WallAxis.North:
                    return new WallPlacement(
                        axis, cell,
                        (cell.X + 0.5) * cs, height * 0.5, (cell.Y + 1.0) * cs,
                        length, height, thickness);
                case WallAxis.East:
                    return new WallPlacement(
                        axis, cell,
                        (cell.X + 1.0) * cs, height * 0.5, (cell.Y + 0.5) * cs,
                        thickness, height, length);
                default:
                    throw new ArgumentOutOfRangeException(nameof(axis), axis, "Bilinmeyen eksen.");
            }
        }
    }
}
