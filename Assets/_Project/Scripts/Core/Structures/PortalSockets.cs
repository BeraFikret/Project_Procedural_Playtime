using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Bir açıklığın soketini hesaplar. Konum temas düzlemidir: duvarın ya da döşemenin dış yüzü, dışarı doğru tam
    /// 1/16 m'ye yuvarlanmış. Eksenlere hizalı olmayan duvarda yön Angled'dır (ızgara eşleşmesine girmez; eğik
    /// şaft duvarları eski kapı hizalama yolundan bağlanır). Yalnızca bilgi ve eşleşme içindir; geometri ve
    /// bağlantı kararları tamsayı veriden gelir.
    /// </summary>
    public static class PortalSockets
    {
        private const double Tolerance = 1e-6;

        /// <summary>Kenarın ortasındaki asıl açıklık.</summary>
        public static Socket ForEdge(in PrismRoom room, RoomFootprint footprint, int edge, ulong id)
        {
            EdgeState kind = room.GetEdge(edge);
            room.GetOpeningHeights(edge, out double sill, out double lintel);
            double width = kind == EdgeState.Open ? room.GetEdgeLength(edge) / (double)StructureUnits.PerMeter : PrismRoom.OpeningWidth(kind);
            if (kind == EdgeState.Open)
            {
                sill = room.FloorYMeters;
                lintel = room.FloorYMeters + room.HeightMeters;
            }

            Vec3 middle = footprint.OuterMiddle(edge);
            return Wall(SocketTypeCatalog.TypeOf(kind), footprint, edge, middle, sill, width, lintel - sill, id, -1);
        }

        /// <summary>Odanın ek açıklığı (duvarda, zeminde ya da tavanda).</summary>
        public static Socket ForOpening(in PrismRoom room, RoomFootprint footprint, in RoomOpening opening, int index, ulong id)
        {
            if (opening.Surface == OpeningSurface.Wall)
            {
                Vec3 middle = footprint.OuterMiddle(opening.Edge) + footprint.Along(opening.Edge) * StructureUnits.ToMeters(opening.Offset);
                double sill = room.FloorYMeters + StructureUnits.ToMeters(opening.Sill);
                return Wall(opening.Type, footprint, opening.Edge, middle, sill, opening.Width / 100.0,
                    opening.Height / 100.0, id, index);
            }

            // Delik: oda 90°'nin katı dönük; yerel (U, V) tamsayı döner.
            HoleCenter(room, opening, out int x, out int z, out int sizeX, out int sizeZ);
            bool isFloor = opening.Surface == OpeningSurface.Floor;
            int y = isFloor
                ? room.FloorY - Up(PrismRoom.FloorThicknessMeters)
                : room.FloorY + room.Height + Up(PrismRoom.CeilingThicknessMeters);
            return new Socket(id, opening.Type, x, y, z, isFloor ? SocketFacing.Down : SocketFacing.Up, sizeX, sizeZ,
                openingIndex: index);
        }

        /// <summary>
        /// Deliğin dünya merkezi (1/16 m) ve dünya eksenlerindeki ölçüsü (cm). İnce konumlu odada merkez en yakın
        /// 1/16 m'ye yuvarlanır (duvar soketleri gibi); tam konum için <see cref="HoleOffset"/>.
        /// </summary>
        public static void HoleCenter(in PrismRoom room, in RoomOpening opening, out int x, out int z, out int sizeX, out int sizeZ)
        {
            HoleOffset(room, opening, out int u, out int v, out sizeX, out sizeZ);
            x = (int)Math.Round(room.CenterXMeters * StructureUnits.PerMeter, MidpointRounding.AwayFromZero) + u;
            z = (int)Math.Round(room.CenterZMeters * StructureUnits.PerMeter, MidpointRounding.AwayFromZero) + v;
        }

        /// <summary>Deliğin oda merkezine göre dünya eksenlerindeki kayması (1/16 m) ve ölçüsü (cm).</summary>
        public static void HoleOffset(in PrismRoom room, in RoomOpening opening, out int u, out int v, out int sizeX, out int sizeZ)
        {
            int turns = ((room.YawDegrees / 90) % 4 + 4) % 4;
            u = opening.U;
            v = opening.V;
            for (int i = 0; i < turns; i++)
            {
                int t = u;
                u = -v;
                v = t;
            }

            bool swapped = turns % 2 == 1;
            sizeX = swapped ? opening.Height : opening.Width;
            sizeZ = swapped ? opening.Width : opening.Height;
        }

        private static Socket Wall(
            string type, RoomFootprint footprint, int edge, Vec3 middle, double sill, double width, double height, ulong id,
            int index)
        {
            Vec3 normal = footprint.Normals[edge];
            SocketFacing facing = FacingOf(normal);
            double xm = middle.X * StructureUnits.PerMeter, zm = middle.Z * StructureUnits.PerMeter;
            int x, z;
            switch (facing)
            {
                case SocketFacing.East: x = Outward(xm, true); z = Exact(zm, ref facing); break;
                case SocketFacing.West: x = Outward(xm, false); z = Exact(zm, ref facing); break;
                case SocketFacing.North: z = Outward(zm, true); x = Exact(xm, ref facing); break;
                case SocketFacing.South: z = Outward(zm, false); x = Exact(xm, ref facing); break;
                default: x = (int)Math.Round(xm); z = (int)Math.Round(zm); break;
            }

            int y = (int)Math.Round(sill * StructureUnits.PerMeter);
            int w = (int)Math.Round(width * 100.0), h = (int)Math.Round(height * 100.0);
            return new Socket(id, type, x, y, z, facing, w, h, openingIndex: index);
        }

        private static SocketFacing FacingOf(Vec3 normal)
        {
            if (normal.X > 1.0 - Tolerance) return SocketFacing.East;
            if (normal.X < -1.0 + Tolerance) return SocketFacing.West;
            if (normal.Z > 1.0 - Tolerance) return SocketFacing.North;
            if (normal.Z < -1.0 + Tolerance) return SocketFacing.South;
            return SocketFacing.Angled;
        }

        // Dış yüz, dışarı doğru tam birime.
        private static int Outward(double units, bool positive) =>
            positive ? (int)Math.Ceiling(units - Tolerance) : (int)Math.Floor(units + Tolerance);

        // Duvar boyunca konum tam birim değilse ızgara dışıdır.
        private static int Exact(double units, ref SocketFacing facing)
        {
            double rounded = Math.Round(units);
            if (Math.Abs(units - rounded) > Tolerance) facing = SocketFacing.Angled;
            return (int)rounded;
        }

        private static int Up(double meters) => (int)Math.Ceiling(meters * StructureUnits.PerMeter - Tolerance);
    }
}
