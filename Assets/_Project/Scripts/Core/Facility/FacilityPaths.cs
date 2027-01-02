using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Bir kapıdan başka bir kapıya koridor biçimleri (geri bağlanma, oda bağlantısı, geçit): düz, L, Z ya da U. Yerel
    /// çerçeve: başlangıç kapısı orijinde, batıya bakar, koridor +X'e uzanır. Kutular birbirine değer (iç içe girmez);
    /// ardışık kutuların ortak yüzüne bir kapı çifti konur. Yalnızca tamsayı (1/16 m). Bellek: çağıranın listeleri.
    /// </summary>
    public static class FacilityPaths
    {
        private const int Low = -8;

        // Z biçiminde ortadaki bacağın yeri (binde): önce orta, sonra üçte bir, sonra üçte iki.
        private static readonly int[] Splits = { 500, 300, 700 };

        // U biçiminde dönüşün hedeften uzaklığına eklenen pay.
        private static readonly int[] Turns = { 0, 128, 256 };

        /// <summary>
        /// Hedef kapıya (yerel ux, uz; yerel yönü facing, hedefin dış yüzü) koridor. half: koridorun dış yarı genişliği,
        /// top: tavanın üstü. checkpoint &gt; 0 ise ilk kutu o uzunlukta bölünür (kontrol noktası). Uzak kapının yeri ve yönü
        /// (hedefin tam karşısı) döner; iç kapı çiftleri joins'e eklenir. Olmazsa false (listeler yarım kalabilir).
        /// </summary>
        public static bool Build(int ux, int uz, SocketFacing facing, int half, int top, int checkpoint, int variant, List<GridBox> boxes,
            List<Socket> joins, out int fx, out int fz, out SocketFacing ff)
        {
            boxes.Clear();
            joins.Clear();
            fx = ux;
            fz = uz;
            ff = Socket.Opposite(facing);
            int minFirst = checkpoint > 0 ? checkpoint + 64 : 64;
            if (facing == SocketFacing.West && uz == 0)
            {
                // Düz.
                if (ux < minFirst) return false;

                boxes.Add(new GridBox(0, Low, -half, ux, top, half));
            }
            else if ((facing == SocketFacing.South && uz >= half + 64 || facing == SocketFacing.North && uz <= -half - 64) && ux >= minFirst)
            {
                // L: önce +X, sonra hedefe doğru Z.
                int s = uz > 0 ? 1 : -1;
                boxes.Add(new GridBox(0, Low, -half, ux + half, top, half));
                boxes.Add(s > 0 ? new GridBox(ux - half, Low, half, ux + half, top, uz) : new GridBox(ux - half, Low, uz, ux + half, top, -half));
            }
            else if (facing == SocketFacing.West && (uz >= 2 * half + 32 || uz <= -2 * half - 32))
            {
                // Z: +X, yana, yine +X.
                int xm = (int)((long)ux * Splits[variant % Splits.Length] / 1000) / 4 * 4;
                if (xm < minFirst || ux - (xm + half) < 32) return false;

                int s = uz > 0 ? 1 : -1;
                boxes.Add(new GridBox(0, Low, -half, xm + half, top, half));
                boxes.Add(s > 0 ? new GridBox(xm - half, Low, half, xm + half, top, uz - half) : new GridBox(xm - half, Low, uz + half, xm + half, top, -half));
                boxes.Add(new GridBox(xm - half, Low, uz - half, ux, top, uz + half));
            }
            else if (facing == SocketFacing.East && (uz >= 2 * half + 32 || uz <= -2 * half - 32))
            {
                // U: +X ile hedefin ötesine, yana, geri (hedefin önü +X'tedir).
                int xm = (System.Math.Max(minFirst, ux + 64) + half + Turns[variant % Turns.Length] + 3) / 4 * 4;
                int s = uz > 0 ? 1 : -1;
                boxes.Add(new GridBox(0, Low, -half, xm + half, top, half));
                boxes.Add(s > 0 ? new GridBox(xm - half, Low, half, xm + half, top, uz - half) : new GridBox(xm - half, Low, uz + half, xm + half, top, -half));
                boxes.Add(new GridBox(ux, Low, uz - half, xm + half, top, uz + half));
            }
            else
            {
                return false;
            }

            if (checkpoint > 0)
            {
                GridBox first = boxes[0];
                if (first.MaxX - checkpoint < 64) return false;

                boxes[0] = new GridBox(checkpoint, first.MinY, first.MinZ, first.MaxX, first.MaxY, first.MaxZ);
                boxes.Insert(0, new GridBox(0, first.MinY, first.MinZ, checkpoint, first.MaxY, first.MaxZ));
            }

            Joins(boxes, joins);
            return true;
        }

        /// <summary>
        /// Build'in dönüş kutulu hali (DESIGN.md bölüm 25): her köşede iç yarıçapı radius olan ayrı bir dönüş kutusu (kenarı
        /// radius + 2 half), birleşim yüzlerinde tam kesit geçit. radius &lt; 0 ya da düz yol: Build ile aynı.
        /// </summary>
        public static bool BuildTurned(int ux, int uz, SocketFacing facing, int half, int top, int checkpoint, int variant, int radius,
            List<GridBox> boxes, List<Socket> joins, out int fx, out int fz, out SocketFacing ff)
        {
            if (radius < 0 || facing == SocketFacing.West && uz == 0)
            {
                return Build(ux, uz, facing, half, top, checkpoint, variant, boxes, joins, out fx, out fz, out ff);
            }

            boxes.Clear();
            joins.Clear();
            fx = ux;
            fz = uz;
            ff = Socket.Opposite(facing);
            int s = uz > 0 ? 1 : -1, reach = radius + half, first = checkpoint > 0 ? checkpoint + 64 : MinLeg;
            if (facing == SocketFacing.South && s > 0 || facing == SocketFacing.North && s < 0)
            {
                // L.
                if (uz == 0 || !Leg(boxes, 0, 0, 1, 0, ux - reach, half, top, first)) return false;

                Turn(boxes, ux, 0, 1, s, true, radius, half, top);
                return Leg(boxes, ux, s * reach, 0, s, s * uz - reach, half, top, MinLeg) && Finish(boxes, joins, checkpoint);
            }

            int across = s * uz - 2 * reach;
            if (uz == 0 || across != 0 && across < MinMiddle) return false;

            bool isBack = facing == SocketFacing.East;
            if (!isBack && facing != SocketFacing.West) return false;

            int xm = isBack
                ? (System.Math.Max(first + reach, ux + MinLeg + reach) + Turns[variant % Turns.Length] + 3) / 4 * 4
                : (int)((long)ux * Splits[variant % Splits.Length] / 1000) / 4 * 4;
            if (!Leg(boxes, 0, 0, 1, 0, xm - reach, half, top, first)) return false;

            Turn(boxes, xm, 0, 1, s, true, radius, half, top);
            if (across > 0) Leg(boxes, xm, s * reach, 0, s, across, half, top, MinMiddle);
            Turn(boxes, xm, uz, isBack ? -1 : 1, s, false, radius, half, top);
            int x = isBack ? xm - reach : xm + reach;
            return Leg(boxes, x, uz, isBack ? -1 : 1, 0, isBack ? x - ux : ux - x, half, top, MinLeg) && Finish(boxes, joins, checkpoint);
        }

        // Kapılı uçtaki kolun ve iki dönüş arasındaki kolun en kısa boyu.
        private const int MinLeg = 48, MinMiddle = 40;

        // (x, z)'den (dx, dz) yönünde length uzunluğunda kol; en az least değilse false.
        private static bool Leg(List<GridBox> boxes, int x, int z, int dx, int dz, int length, int half, int top, int least)
        {
            if (length < least) return false;

            int ex = x + dx * length, ez = z + dz * length, hx = dx == 0 ? half : 0, hz = dz == 0 ? half : 0;
            boxes.Add(new GridBox(System.Math.Min(x, ex) - hx, Low, System.Math.Min(z, ez) - hz, System.Math.Max(x, ex) + hx, top, System.Math.Max(z, ez) + hz));
            return true;
        }

        // Köşesi (x, z) eksen kesişiminde olan dönüş. dx: X kolunun yürüme yönü, dz: Z kolununki; fromX: önce X kolu mu gelir?
        private static void Turn(List<GridBox> boxes, int x, int z, int dx, int dz, bool fromX, int radius, int half, int top)
        {
            // Kutu, X kolunun ve Z kolunun geldiği yana radius + half, öbür yana half uzanır.
            int armX = fromX ? -dx : dx, armZ = fromX ? dz : -dz, reach = radius + half;
            boxes.Add(new GridBox(armX < 0 ? x - reach : x - half, Low, armZ < 0 ? z - reach : z - half,
                armX < 0 ? x + half : x + reach, top, armZ < 0 ? z + half : z + reach));
        }

        private static bool Finish(List<GridBox> boxes, List<Socket> joins, int checkpoint)
        {
            if (checkpoint > 0)
            {
                GridBox first = boxes[0];
                boxes[0] = new GridBox(checkpoint, first.MinY, first.MinZ, first.MaxX, first.MaxY, first.MaxZ);
                boxes.Insert(0, new GridBox(0, first.MinY, first.MinZ, checkpoint, first.MaxY, first.MaxZ));
            }

            Joins(boxes, joins);
            return true;
        }

        /// <summary>Yoldaki kutu dönüş kutusu mu: kare ve iki komşusu birbirine dik yüzlerinde?</summary>
        public static bool IsTurn(IReadOnlyList<GridBox> boxes, int i)
        {
            if (i <= 0 || i >= boxes.Count - 1) return false;

            GridBox b = boxes[i];
            return b.MaxX - b.MinX == b.MaxZ - b.MinZ && TouchesAlongX(boxes[i - 1], b) != TouchesAlongX(b, boxes[i + 1]);
        }

        private static bool TouchesAlongX(in GridBox a, in GridBox b) => a.MaxX == b.MinX || a.MinX == b.MaxX;

        /// <summary>
        /// Ardışık, birbirine değen kutuların ortak yüzlerine kapı çiftleri (iki yöne bakan); dönüş kutusunun yüzünde kapı
        /// yerine tam kesit geçit.
        /// </summary>
        public static void Joins(IReadOnlyList<GridBox> boxes, List<Socket> joins)
        {
            for (int i = 0; i + 1 < boxes.Count; i++)
            {
                GridBox a = boxes[i], b = boxes[i + 1];
                int y = a.MinY - Low;
                if (IsTurn(boxes, i) || IsTurn(boxes, i + 1))
                {
                    AddOpen(a, b, y, joins);
                    continue;
                }
                if (a.MaxX == b.MinX || a.MinX == b.MaxX)
                {
                    int x = a.MaxX == b.MinX ? a.MaxX : a.MinX;
                    int z = (System.Math.Max(a.MinZ, b.MinZ) + System.Math.Min(a.MaxZ, b.MaxZ)) / 2;
                    joins.Add(FacilityLayoutTemplate.Door(x, y, z, SocketFacing.East));
                    joins.Add(FacilityLayoutTemplate.Door(x, y, z, SocketFacing.West));
                }
                else if (a.MaxZ == b.MinZ || a.MinZ == b.MaxZ)
                {
                    int z = a.MaxZ == b.MinZ ? a.MaxZ : a.MinZ;
                    int x = (System.Math.Max(a.MinX, b.MinX) + System.Math.Min(a.MaxX, b.MaxX)) / 2;
                    joins.Add(FacilityLayoutTemplate.Door(x, y, z, SocketFacing.North));
                    joins.Add(FacilityLayoutTemplate.Door(x, y, z, SocketFacing.South));
                }
            }
        }

        // Değen yüzün ortak parçası koridorun kesitidir: duvarlar (0.25 m) ve döşemeler düşülür.
        private static void AddOpen(in GridBox a, in GridBox b, int y, List<Socket> joins)
        {
            bool alongX = TouchesAlongX(a, b);
            int low = alongX ? System.Math.Max(a.MinZ, b.MinZ) : System.Math.Max(a.MinX, b.MinX);
            int high = alongX ? System.Math.Min(a.MaxZ, b.MaxZ) : System.Math.Min(a.MaxX, b.MaxX);
            int width = (high - low - 8) * 100 / StructureUnits.PerMeter, height = (a.MaxY - a.MinY - 12) * 100 / StructureUnits.PerMeter, middle = (low + high) / 2;
            if (alongX)
            {
                int x = a.MaxX == b.MinX ? a.MaxX : a.MinX;
                joins.Add(FacilityLayoutTemplate.Open(x, y, middle, SocketFacing.East, width, height));
                joins.Add(FacilityLayoutTemplate.Open(x, y, middle, SocketFacing.West, width, height));
                return;
            }

            int z = a.MaxZ == b.MinZ ? a.MaxZ : a.MinZ;
            joins.Add(FacilityLayoutTemplate.Open(middle, y, z, SocketFacing.North, width, height));
            joins.Add(FacilityLayoutTemplate.Open(middle, y, z, SocketFacing.South, width, height));
        }

        /// <summary>
        /// Geçidin argümanı: uzak kapının (kök çerçeve) yeri ve yönü (yön | dx/4 | dz/4, ±512 m); floors &gt; 0 ise uzak kapının
        /// arkasında henüz kurulmamış merdiven vardır (floors kat, up: geçitten yukarı). big: uzak kapı taşıyıcı ayağın 6 × 5 m
        /// kapısının karşısıdır (o ölçüde).
        /// </summary>
        public static int Pack(int dx, int dz, SocketFacing facing, int floors = 0, bool up = false, bool big = false) =>
            (int)facing | ((dx / 4 + 2048) << 2) | ((dz / 4 + 2048) << 14) | ((floors & 7) << 26) | (up ? 1 << 29 : 0) | (big ? 1 << 30 : 0);

        public static void Unpack(int arg, out int dx, out int dz, out SocketFacing facing, out int floors, out bool up)
        {
            facing = (SocketFacing)(arg & 3);
            dx = ((arg >> 2) & 0xFFF) * 4 - 8192;
            dz = ((arg >> 14) & 0xFFF) * 4 - 8192;
            floors = (arg >> 26) & 7;
            up = (arg & (1 << 29)) != 0;
        }

        /// <summary>Uzak kapı ayağın büyük kapısının karşısı mı?</summary>
        public static bool IsBig(int arg) => (arg & (1 << 30)) != 0;
    }
}
