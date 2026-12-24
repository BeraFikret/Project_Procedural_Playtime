using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>ShaftSpec'ten üretilen yapı: boru odası, rampa dilimleri ve korkuluk.</summary>
    public sealed class Shaft
    {
        private readonly RampSegment[] segments;
        private readonly ConvexSolid[] solids;

        public ShaftSpec Spec { get; }
        public PrismRoom Room { get; }

        /// <summary>Yukarıdan aşağıya rampa dilimleri.</summary>
        public IReadOnlyList<RampSegment> Segments => segments;

        /// <summary>Önce dilimler (Segments ile aynı sırada), sonra aynı sırada korkulukları, en son uç korkuluğu.</summary>
        public IReadOnlyList<ConvexSolid> Solids => solids;

        /// <param name="centerX">Merkez (metre); en yakın 1/65536 m'ye oturtulur.</param>
        /// <param name="doorLevels">Kapısı olacak katlar (0 = en üst platform). Diğer platformların duvarı doludur.</param>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, params int[] doorLevels)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            segments = CreateSegments(spec);

            PrismRoom room = PrismRoom.CreateShaft(
                    spec.Id, 0, 0, spec.Radius, spec.Sides, spec.WallCentimeters, spec.FloorY, spec.TopY - spec.FloorY)
                .MovedToExact(centerX, centerZ);
            foreach (int level in doorLevels)
            {
                // Eşik platformun yüzeyiyle aynı hizadadır.
                int sill = spec.TopLandingY - level * spec.LevelRise - spec.FloorY;
                room = room.WithRaisedDoor(LandingOf(level).Edge, sill);
            }

            Room = room;
            solids = CreateSolids();
        }

        public StructureCell ToCell(PortalLink[] links = null) =>
            new StructureCell(Spec.Id, CellKind.Shaft, Room, solids, links);

        /// <summary>Katın iniş platformu; 0 en üsttekidir.</summary>
        public RampSegment LandingOf(int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level), level, "Negatif olamaz.");

            int seen = 0;
            foreach (RampSegment segment in segments)
            {
                if (segment.IsLanding && seen++ == level) return segment;
            }

            throw new ArgumentOutOfRangeException(nameof(level), level, "Böyle bir kat yok.");
        }

        /// <summary>Kat platformunun yürünen yüzeyinin ortası.</summary>
        public Vec3 GetLandingCenter(int level)
        {
            RampSegment landing = LandingOf(level);
            var footprint = new RoomFootprint();
            footprint.Compute(Room);
            Vec3 wall = (footprint.Inner[landing.Edge] + footprint.Inner[footprint.Next(landing.Edge)]) * 0.5;
            Vec3 center = wall - footprint.Normals[landing.Edge] * (StructureUnits.ToMeters(Spec.RampWidth) * 0.5);
            return At(center, landing.StartY);
        }

        private static RampSegment[] CreateSegments(ShaftSpec spec)
        {
            var result = new List<RampSegment>();
            int edge = spec.StartEdge;
            int y = spec.TopLandingY;

            void Add(double startY, double endY, bool isLanding)
            {
                result.Add(new RampSegment(edge, startY / StructureUnits.PerMeter, endY / StructureUnits.PerMeter, isLanding));
                edge = (edge + (spec.TurnsCounterClockwise ? 1 : spec.Sides - 1)) % spec.Sides;
            }

            while (y > spec.FloorY)
            {
                // Son katın inişi zemine kadar olan kısa parçadır.
                Add(y, y, true);
                int rise = Math.Min(spec.LevelRise, y - spec.FloorY);
                int count = spec.SlopedEdgesFor(rise);
                for (int i = 0; i < count; i++)
                {
                    Add(y - rise * i / (double)count, y - rise * (i + 1) / (double)count, false);
                }

                y -= rise;
            }

            return result.ToArray();
        }

        private ConvexSolid[] CreateSolids()
        {
            var footprint = new RoomFootprint();
            footprint.Compute(Room);
            double width = StructureUnits.ToMeters(Spec.RampWidth);
            double thickness = StructureUnits.CentimetersToMeters(Spec.RampThicknessCentimeters);
            double railHeight = StructureUnits.CentimetersToMeters(Spec.RailHeightCentimeters);
            double railThickness = StructureUnits.CentimetersToMeters(Spec.RailThicknessCentimeters);

            var result = new List<ConvexSolid>(segments.Length * 2 + 1);
            for (int i = 0; i < segments.Length; i++)
            {
                result.Add(CreateStrip(footprint, i, 0.0, width, -thickness, thickness, true));
            }

            for (int i = 0; i < segments.Length; i++)
            {
                result.Add(CreateStrip(footprint, i, width - railThickness, width, 0.0, railHeight, false));
            }

            result.Add(CreateEndRail(footprint, width - railThickness, railThickness, railHeight));
            return result.ToArray();
        }

        // Dilim boyunca giden şerit: duvardan from-to uzaklığı arasında, yüzeyden offset kadar yukarıda başlar.
        private ConvexSolid CreateStrip(
            RoomFootprint footprint, int index, double from, double to, double offset, double height, bool isWalkable)
        {
            RampSegment segment = segments[index];
            GetCorners(footprint, segment.Edge, out int start, out int end);
            return ConvexSolid.CreateSlab(
                At(footprint.InsetCorner(start, from), segment.StartY + offset),
                At(footprint.InsetCorner(start, to), segment.StartY + offset),
                At(footprint.InsetCorner(end, from), segment.EndY + offset),
                At(footprint.InsetCorner(end, to), segment.EndY + offset),
                height, isWalkable, index == 0, index == segments.Length - 1);
        }

        // En üst platformun açıkta kalan başını kapatır.
        private ConvexSolid CreateEndRail(RoomFootprint footprint, double width, double thickness, double height)
        {
            RampSegment top = segments[0];
            GetCorners(footprint, top.Edge, out int start, out int end);
            Vec3 outer = At(footprint.InsetCorner(start, 0.0), top.StartY);
            Vec3 inner = At(footprint.InsetCorner(start, width), top.StartY);
            Vec3 along = footprint.Inner[end] - footprint.Inner[start];
            Vec3 shift = along * (thickness / Math.Sqrt(Vec3.Dot(along, along)));
            return ConvexSolid.CreateSlab(outer, inner, outer + shift, inner + shift, height, false);
        }

        private void GetCorners(RoomFootprint footprint, int edge, out int start, out int end)
        {
            start = edge;
            end = footprint.Next(edge);
            if (!Spec.TurnsCounterClockwise) (start, end) = (end, start);
        }

        private static Vec3 At(Vec3 corner, double y) => new Vec3(corner.X, y, corner.Z);
    }
}
