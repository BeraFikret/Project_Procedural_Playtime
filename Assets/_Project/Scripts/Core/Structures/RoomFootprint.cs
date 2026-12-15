using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Odanın iç ve dış çokgeninin köşeleri (dünya XZ'si, metre; Vec3.Y hep 0). Yukarıdan bakınca saat
    /// yönünün tersine sıralıdır; i. kenar, i. köşeden i+1. köşeye gider. Yeniden kullanılır.
    /// </summary>
    public sealed class RoomFootprint
    {
        // Köşeler 1/65536 m'lik ızgaraya oturtulur: double bunları tam tutar, chunk düzlemiyle
        // karşılaştırma tamsayı kadar kesindir ve cos(90)'ın 6e-17 gibi artıkları kaybolur.
        private const double SnapPerMeter = 65536.0;

        private readonly Vec3[] inner = new Vec3[StructureUnits.MaxSides];
        private readonly Vec3[] outer = new Vec3[StructureUnits.MaxSides];
        private readonly Vec3[] normals = new Vec3[StructureUnits.MaxSides];

        public int Count { get; private set; }

        /// <summary>Odanın iç yüzünün köşeleri.</summary>
        public Vec3[] Inner => inner;

        /// <summary>Duvarın dış yüzünün köşeleri.</summary>
        public Vec3[] Outer => outer;

        /// <summary>Kenarların odadan dışarı bakan birim normalleri.</summary>
        public Vec3[] Normals => normals;

        public void Compute(in PrismRoom room)
        {
            Count = room.SideCount;
            double yaw = room.YawDegrees * Math.PI / 180.0;
            double cos = Math.Cos(yaw);
            double sin = Math.Sin(yaw);
            for (int i = 0; i < Count; i++)
            {
                Vec3 corner = LocalCorner(room, i);
                inner[i] = new Vec3(corner.X * cos - corner.Z * sin, 0.0, corner.X * sin + corner.Z * cos);
            }

            for (int i = 0; i < Count; i++)
            {
                Vec3 edge = inner[Next(i)] - inner[i];
                double length = Math.Sqrt(Vec3.Dot(edge, edge));
                normals[i] = new Vec3(edge.Z / length, 0.0, -edge.X / length);
            }

            double centerX = room.CenterXMeters;
            double centerZ = room.CenterZMeters;
            for (int i = 0; i < Count; i++)
            {
                Vec3 offset = MiterOffset(i, room.WallMeters);
                outer[i] = Snap(centerX + inner[i].X + offset.X, centerZ + inner[i].Z + offset.Z);
            }

            for (int i = 0; i < Count; i++) inner[i] = Snap(centerX + inner[i].X, centerZ + inner[i].Z);
        }

        public int Next(int index) => index + 1 < Count ? index + 1 : 0;

        public int Previous(int index) => index > 0 ? index - 1 : Count - 1;

        /// <summary>İç çokgenin, bütün kenarları distance kadar içeri çekilmiş halinin köşesi.</summary>
        public Vec3 InsetCorner(int corner, double distance)
        {
            Vec3 offset = MiterOffset(corner, distance);
            return Snap(inner[corner].X - offset.X, inner[corner].Z - offset.Z);
        }

        /// <summary>Dış yüzdeki kenarın ortası; bitişik iki oda burada buluşur.</summary>
        public Vec3 OuterMiddle(int edge) => (outer[edge] + outer[Next(edge)]) * 0.5;

        /// <summary>Kenar boyunca, i. köşeden i+1. köşeye giden birim yön.</summary>
        public Vec3 Along(int edge) => new Vec3(-normals[edge].Z, 0.0, normals[edge].X);

        /// <summary>Kenarın ortasındaki açıklığın iç ve dış yüzdeki uçları; Left, i. köşeye yakın olandır.</summary>
        public void GetOpening(
            int edge, double width, out Vec3 innerLeft, out Vec3 innerRight, out Vec3 outerLeft, out Vec3 outerRight)
        {
            // Bütün biçimlerde bir kenarın iki ucundaki açı eşittir; iç ve dış kenarın ortası aynı hizadadır.
            SplitEdge(inner[edge], inner[Next(edge)], width, out innerLeft, out innerRight);
            SplitEdge(outer[edge], outer[Next(edge)], width, out outerLeft, out outerRight);
        }

        /// <summary>Nokta iç çokgenin içinde mi (kenar dahil)?</summary>
        public bool ContainsInner(double x, double z) => Contains(inner, x, z);

        /// <summary>Nokta dış çokgenin içinde mi (duvar kalınlığı ve kenar dahil)?</summary>
        public bool ContainsOuter(double x, double z) => Contains(outer, x, z);

        private bool Contains(Vec3[] corners, double x, double z)
        {
            for (int i = 0; i < Count; i++)
            {
                if ((x - corners[i].X) * normals[i].X + (z - corners[i].Z) * normals[i].Z > 0.0) return false;
            }

            return true;
        }

        // Köşeyi iki komşu kenarın distance kadar kaydırılmış çizgilerinin kesişimine (gönyeye) götürür.
        private Vec3 MiterOffset(int corner, double distance)
        {
            Vec3 a = normals[Previous(corner)];
            Vec3 b = normals[corner];
            return (a + b) * (distance / (1.0 + Vec3.Dot(a, b)));
        }

        private static void SplitEdge(Vec3 a, Vec3 b, double width, out Vec3 left, out Vec3 right)
        {
            Vec3 edge = b - a;
            double half = width * 0.5 / Math.Sqrt(Vec3.Dot(edge, edge));
            Vec3 l = a + edge * (0.5 - half);
            Vec3 r = a + edge * (0.5 + half);
            left = Snap(l.X, l.Z);
            right = Snap(r.X, r.Z);
        }

        private static Vec3 Snap(double x, double z) =>
            new Vec3(Math.Round(x * SnapPerMeter) / SnapPerMeter, 0.0, Math.Round(z * SnapPerMeter) / SnapPerMeter);

        // Odanın merkezine göre, döndürülmemiş köşe.
        private static Vec3 LocalCorner(in PrismRoom room, int i)
        {
            double w = StructureUnits.ToMeters(room.HalfWidth);
            double d = StructureUnits.ToMeters(room.HalfDepth);
            if (room.Shape == RoomShape.Round)
            {
                double angle = 2.0 * Math.PI * (room.HalfStep ? i - 0.5 : i) / room.SideCount;
                return new Vec3(w * Math.Cos(angle), 0.0, w * Math.Sin(angle));
            }

            // Çeyrekler: 0 güneybatı, 1 güneydoğu, 2 kuzeydoğu, 3 kuzeybatı.
            bool isOctagon = room.Shape == RoomShape.Octagon;
            int quarter = isOctagon ? (i + 1) / 2 % 4 : i;
            double x = quarter == 1 || quarter == 2 ? w : -w;
            double z = quarter >= 2 ? d : -d;
            if (!isOctagon) return new Vec3(x, 0.0, z);

            // Her pahın iki ucu vardır: biri x boyunca, öteki z boyunca içeri çekilir.
            double cut = StructureUnits.ToMeters(room.Chamfer);
            return i % 4 < 2
                ? new Vec3(x - Math.Sign(x) * cut, 0.0, z)
                : new Vec3(x, 0.0, z - Math.Sign(z) * cut);
        }
    }
}
