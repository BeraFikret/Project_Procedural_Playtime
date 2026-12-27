using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Bir sitenin iskelet hacmi, siteyi üretmeden seed'den: şaftın dış çokgen prizması (üstü açıksa yukarı
    /// sınırsız), sitenin sahibi olduğu trunk'ların dış kutuları ve kökte spawn kompleksinin hücreleri.
    /// </summary>
    public sealed class SkeletonSiteVolume
    {
        private const double TrunkHalfAcrossMeters = SiteRules.CorridorHalfWidth / 16.0 + PrismRoom.WallThicknessMeters;

        private readonly double[] polygonX;
        private readonly double[] polygonZ;
        private readonly double[] normalX;
        private readonly double[] normalZ;
        private readonly Aabb shaftBounds;
        private readonly List<Aabb> trunks = new List<Aabb>(2);
        private readonly List<Aabb> spawn = new List<Aabb>();

        public SiteCoord Coord { get; }

        public SkeletonSiteVolume(int worldSeed, WorldSettings settings, SiteCoord coord)
        {
            Coord = coord;
            ShaftShape shape = SiteShafts.ShapeOf(worldSeed, settings, coord);
            double cx = SiteMath.CenterX(settings, coord), cz = SiteMath.CenterZ(settings, coord);
            var footprint = new RoomFootprint();
            footprint.Compute(shape.BareRoom(cx, cz));
            int n = footprint.Count;
            polygonX = new double[n];
            polygonZ = new double[n];
            normalX = new double[n];
            normalZ = new double[n];
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                polygonX[i] = footprint.Outer[i].X;
                polygonZ[i] = footprint.Outer[i].Z;
                normalX[i] = footprint.Normals[i].X;
                normalZ[i] = footprint.Normals[i].Z;
                minX = Math.Min(minX, polygonX[i]);
                maxX = Math.Max(maxX, polygonX[i]);
                minZ = Math.Min(minZ, polygonZ[i]);
                maxZ = Math.Max(maxZ, polygonZ[i]);
            }

            double bottom = StructureUnits.ToMeters(shape.FloorY) - PrismRoom.FloorThicknessMeters;
            double top = shape.HasCeiling ? StructureUnits.ToMeters(shape.TopY) + PrismRoom.CeilingThicknessMeters : 1e6;
            shaftBounds = new Aabb(new Vec3(minX, bottom, minZ), new Vec3(maxX, top, maxZ));

            // Sahibi olunan trunk'lar: doğu ve kuzey.
            foreach (SiteDirection direction in new[] { SiteDirection.East, SiteDirection.North })
            {
                if (!SiteTree.HasLink(worldSeed, settings, coord, direction)) continue;

                SiteCoord other = coord.Step(direction);
                ShaftShape otherShape = SiteShafts.ShapeOf(worldSeed, settings, other);
                Vec3 a = footprint.OuterMiddle(shape.DoorEdge(2 * (int)direction));
                var otherPrint = new RoomFootprint();
                otherPrint.Compute(otherShape.BareRoom(SiteMath.CenterX(settings, other), SiteMath.CenterZ(settings, other)));
                Vec3 b = otherPrint.OuterMiddle(otherShape.DoorEdge(2 * (int)SiteMath.Opposite(direction)));
                int y = SiteTrunks.TrunkY(worldSeed, settings, coord, direction == SiteDirection.East);
                double low = StructureUnits.ToMeters(y) - PrismRoom.FloorThicknessMeters;
                double high = StructureUnits.ToMeters(y + SiteRules.CorridorHeight) + PrismRoom.CeilingThicknessMeters;
                double midX = (a.X + b.X) * 0.5, midZ = (a.Z + b.Z) * 0.5;
                trunks.Add(direction == SiteDirection.East
                    ? new Aabb(new Vec3(a.X, low, midZ - TrunkHalfAcrossMeters), new Vec3(b.X, high, midZ + TrunkHalfAcrossMeters))
                    : new Aabb(new Vec3(midX - TrunkHalfAcrossMeters, low, a.Z), new Vec3(midX + TrunkHalfAcrossMeters, high, b.Z)));
            }

            if (coord.IsRoot)
            {
                foreach (StructureCell cell in TestComplex.FixedCells) spawn.Add(cell.Bounds);
            }
        }

        /// <summary>Kutu iskelete (paydan fazla) giriyor mu? Girerse nedeni.</summary>
        public bool Overlaps(in Aabb box, double tolerance, out string reason)
        {
            if (WorldLedger.Intersect(box, shaftBounds, tolerance) && PolygonOverlaps(box, tolerance))
            {
                reason = "şaft";
                return true;
            }

            foreach (Aabb trunk in trunks)
            {
                if (!WorldLedger.Intersect(box, trunk, tolerance)) continue;
                reason = "trunk";
                return true;
            }

            foreach (Aabb cell in spawn)
            {
                if (!WorldLedger.Intersect(box, cell, tolerance)) continue;
                reason = "spawn kompleksi";
                return true;
            }

            reason = null;
            return false;
        }

        // Ayırma ekseni: kutunun eksenleri (AABB'de denetlendi) ve çokgenin kenar normalleri.
        private bool PolygonOverlaps(in Aabb box, double tolerance)
        {
            for (int i = 0; i < polygonX.Length; i++)
            {
                double nx = normalX[i], nz = normalZ[i];
                double edge = polygonX[i] * nx + polygonZ[i] * nz;

                // Kutunun bu normale en yakın köşesi kenarın dışındaysa ayrıdır.
                double nearest = (nx >= 0 ? box.Min.X : box.Max.X) * nx + (nz >= 0 ? box.Min.Z : box.Max.Z) * nz;
                if (nearest > edge - tolerance) return false;
            }

            return true;
        }
    }
}
