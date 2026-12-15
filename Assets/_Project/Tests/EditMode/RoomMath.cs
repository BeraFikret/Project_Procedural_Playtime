using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Bir odanın analitik (formülle bulunan) alan ve hacimleri; mesh bunlarla karşılaştırılır.</summary>
    internal static class RoomMath
    {
        public static double InnerArea(in PrismRoom room)
        {
            double w = room.HalfWidth / 16.0, d = room.HalfDepth / 16.0, c = room.Chamfer / 16.0;
            int n = room.SideCount;
            return room.Shape == RoomShape.Round ? n * w * w * Math.Sin(2.0 * Math.PI / n) / 2.0 : 4.0 * w * d - 2.0 * c * c;
        }

        public static double EdgeLength(in PrismRoom room, int edge)
        {
            double w = room.HalfWidth / 16.0, d = room.HalfDepth / 16.0, c = room.Chamfer / 16.0;
            switch (room.Shape)
            {
                case RoomShape.Round: return 2.0 * w * Math.Sin(Math.PI / room.SideCount);
                case RoomShape.Octagon: return edge % 2 == 1 ? c * Math.Sqrt(2.0) : 2.0 * ((edge % 4 == 0 ? w : d) - c);
                default: return 2.0 * (edge % 2 == 0 ? w : d);
            }
        }

        public static double OuterArea(in PrismRoom room)
        {
            double area = InnerArea(room);
            for (int e = 0; e < room.SideCount; e++) area += SectionArea(room, e);
            return area;
        }

        /// <summary>Kenarın duvar kesiti: iç ve dış kenar arasındaki yamuk.</summary>
        public static double SectionArea(in PrismRoom room, int edge) => (EdgeLength(room, edge) + room.WallMeters * Math.Tan(Math.PI / room.SideCount)) * room.WallMeters;

        /// <summary>Açık kenarı olmayan odanın duvar mesh'i alanı.</summary>
        public static double WallArea(in PrismRoom room)
        {
            double inner = room.HeightMeters;
            double outer = inner + (room.HasFloor ? PrismRoom.FloorThicknessMeters : 0.0) + (room.HasCeiling ? PrismRoom.CeilingThicknessMeters : 0.0);
            double sum = 0.0;
            for (int e = 0; e < room.SideCount; e++)
            {
                double length = EdgeLength(room, e);
                sum += length * inner + (length + 2.0 * room.WallMeters * Math.Tan(Math.PI / room.SideCount)) * outer;
                if (!room.HasFloor) sum += SectionArea(room, e);
                if (!room.HasCeiling) sum += SectionArea(room, e);

                EdgeState state = room.GetEdge(e);
                if (state == EdgeState.Door)
                {
                    sum += -2.0 * 1.8 * 2.4 + (2.0 * 2.4 + 1.8) * room.WallMeters;
                    if (!room.HasFloor) sum -= 1.8 * room.WallMeters;
                }
                else if (state == EdgeState.Window)
                {
                    sum += -2.0 * 2.0 * 1.2 + 2.0 * (2.0 + 1.2) * room.WallMeters;
                }
            }

            return sum;
        }

        /// <summary>Açık kenarı olmayan odanın plaka mesh'i alanı.</summary>
        public static double PlateArea(in PrismRoom room)
        {
            double sum = 0.0;
            if (room.HasFloor) sum += InnerArea(room) + OuterArea(room);
            if (room.HasCeiling) sum += InnerArea(room) + OuterArea(room);
            for (int e = 0; e < room.SideCount && room.HasFloor; e++) if (room.GetEdge(e) == EdgeState.Door) sum += 1.8 * room.WallMeters;
            return sum;
        }

        /// <summary>Duvar ve plakaların doldurduğu katı hacim (her kenar durumu için geçerli).</summary>
        public static double SolidVolume(in PrismRoom room)
        {
            double sum = 0.0;
            if (room.HasFloor) sum += OuterArea(room) * PrismRoom.FloorThicknessMeters;
            if (room.HasCeiling) sum += OuterArea(room) * PrismRoom.CeilingThicknessMeters;
            for (int e = 0; e < room.SideCount; e++)
            {
                EdgeState state = room.GetEdge(e);
                if (state == EdgeState.Open) continue;
                sum += SectionArea(room, e) * room.HeightMeters;
                if (state == EdgeState.Door) sum -= 1.8 * 2.4 * room.WallMeters;
                if (state == EdgeState.Window) sum -= 2.0 * 1.2 * room.WallMeters;
            }

            return sum;
        }

        /// <summary>Odayı bölmeden içine alan, tamsayı köşeli bölge.</summary>
        public static Aabb WholeRegion(in PrismRoom room)
        {
            Aabb b = room.Bounds;
            return new Aabb(
                new Vec3(Math.Floor(b.Min.X) - 1.0, Math.Floor(b.Min.Y) - 1.0, Math.Floor(b.Min.Z) - 1.0),
                new Vec3(Math.Ceiling(b.Max.X) + 1.0, Math.Ceiling(b.Max.Y) + 1.0, Math.Ceiling(b.Max.Z) + 1.0));
        }

        public static StructureGeometry Build(in PrismRoom room, Aabb region)
        {
            var geometry = new StructureGeometry();
            new StructureGeometryBuilder().Build(new List<PrismRoom> { room }, region, geometry);
            return geometry;
        }

        public static TriangleSoup BuildWhole(in PrismRoom room)
        {
            Aabb region = WholeRegion(room);
            StructureGeometry geometry = Build(room, region);
            var soup = new TriangleSoup();
            soup.Add(geometry.Walls, region.Min);
            soup.Add(geometry.Plates, region.Min);
            return soup;
        }

        /// <summary>Hücrenin, bölgeye düşen bütün yüzleri (ek katılar dahil).</summary>
        public static TriangleSoup BuildCell(StructureCell cell, Aabb region)
        {
            var geometry = new StructureGeometry();
            new StructureGeometryBuilder().Build(cell, region, geometry);
            var soup = new TriangleSoup();
            soup.Add(geometry.Walls, region.Min);
            soup.Add(geometry.Plates, region.Min);
            return soup;
        }

        public static TriangleSoup BuildCell(StructureCell cell) => BuildCell(cell, cell.Bounds.Expanded(1.0));

        /// <summary>Odanın kutusuna değen bütün chunk'lar (üst sınıra tam değenler de).</summary>
        public static IEnumerable<Chunk3Coord> ChunksAround(PrismRoom room) => ChunksAround(room.Bounds);

        public static IEnumerable<Chunk3Coord> ChunksAround(Aabb box)
        {
            Chunk3Coord min = Chunk3Math.FromWorld(WorldSettings.Default, box.Min.X, box.Min.Y, box.Min.Z);
            Chunk3Coord max = Chunk3Math.FromWorld(WorldSettings.Default, box.Max.X, box.Max.Y, box.Max.Z);
            for (int y = min.Y - 1; y <= max.Y; y++)
            {
                for (int z = min.Z - 1; z <= max.Z; z++)
                {
                    for (int x = min.X - 1; x <= max.X; x++) yield return new Chunk3Coord(x, y, z);
                }
            }
        }

        /// <summary>Sabit tohumlu deneme odası: konum, yaw, N, biçim ve kenarlar i'ye göre değişir.</summary>
        public static PrismRoom Random(int i, bool allowOpen = true)
        {
            int draw = 0;
            int Next(int min, int max) => min + (int)(WorldHash.Mix64(((ulong)(uint)i << 16) + (ulong)++draw) % (ulong)(max - min + 1));

            // Merkezlerin ve yaw'ların bir kısmı bilerek "yuvarlak" seçilir: yüzler chunk düzlemine denk gelsin.
            int x = Next(0, 2) == 0 ? Next(-3, 3) * 1024 : Next(-3000, 3000);
            int z = Next(0, 2) == 0 ? Next(-3, 3) * 1024 : Next(-3000, 3000);
            int floorY = Next(0, 2) == 0 ? Next(-6, 1) * 512 : Next(-800, 14) * 4;
            int yaw = Next(0, 2) == 0 ? Next(0, 3) * 90 : Next(0, 359);
            int height = Next(10, 160) * 4;
            bool floor = Next(0, 4) != 0, ceiling = Next(0, 4) != 0;
            int w = Next(48, 320), d = Next(48, 320);
            PrismRoom room;
            switch (Next(0, 2))
            {
                case 0: room = PrismRoom.CreateRectangle((ulong)i, x, z, w, d, yaw, floorY, height, floor, ceiling); break;
                case 1: room = PrismRoom.CreateRound((ulong)i, x, z, w, Next(12, 32), yaw, floorY, height, floor, ceiling); break;
                default: room = PrismRoom.CreateOctagon((ulong)i, x, z, w, d, Next(16, Math.Min(w, d) / 2), yaw, floorY, height, floor, ceiling); break;
            }

            for (int e = 0; e < room.SideCount; e++) room = room.WithEdge(e, (EdgeState)Next(0, allowOpen ? 3 : 2));
            return room;
        }
    }
}
