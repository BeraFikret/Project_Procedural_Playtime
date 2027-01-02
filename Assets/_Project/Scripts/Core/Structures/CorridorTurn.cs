using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Koridorun dönüş kutusu (DESIGN.md bölüm 25): kare oda, birbirine dik iki yüzünde tam kesit açıklık. Kenarı S = r + W
    /// (W koridorun iç genişliği, r iç yarıçap); r biçimi söyler: 0 keskin, 1.5 m pahlı, 2 m ve üstü kavisli. Ayrıca
    /// kaydedilmez, kutudan okunur. Yay merkezi iki açık yüzün köşesidir.
    /// </summary>
    public readonly struct CorridorTurn
    {
        /// <summary>İç yarıçaplar (1/16 m): denenme sırasıyla 6, 4, 2 m kavis, 1.5 m pah, keskin.</summary>
        public const int Large = 96, Medium = 64, Small = 32, Chamfer = 24, Sharp = 0;

        /// <summary>Çeyrek dairenin dilim sayısı.</summary>
        public const int Slices = 16;

        private CorridorTurn(int radius, int width, in Vec3 center, in Vec3 a, in Vec3 b, double height)
        {
            RadiusUnits = radius;
            WidthUnits = width;
            Center = center;
            FaceA = a;
            FaceB = b;
            Height = height;
        }

        public int RadiusUnits { get; }
        public int WidthUnits { get; }

        /// <summary>Yayın merkezi, zeminde (metre).</summary>
        public Vec3 Center { get; }

        /// <summary>İki açık yüzün dış normalleri.</summary>
        public Vec3 FaceA { get; }
        public Vec3 FaceB { get; }
        public double Height { get; }

        public bool IsCurved => RadiusUnits >= Small;
        public double Radius => StructureUnits.ToMeters(RadiusUnits);
        public double Width => StructureUnits.ToMeters(WidthUnits);

        /// <summary>Koridorun orta çizgisindeki yay noktası; part 0 A yüzünde, 1 B yüzünde.</summary>
        public Vec3 Middle(double part) => OnArc(Center, FaceA, FaceB, Radius + Width * 0.5, part);

        public static Vec3 OnArc(in Vec3 center, in Vec3 a, in Vec3 b, double radius, double part)
        {
            double angle = part * Math.PI * 0.5;
            return center - b * (radius * Math.Cos(angle)) - a * (radius * Math.Sin(angle));
        }

        public static bool TryGet(in PrismRoom room, out CorridorTurn turn)
        {
            turn = default;
            IReadOnlyList<RoomOpening> list = room.ExtraOpenings;
            if (list.Count != 2 || room.Shape != RoomShape.Rectangle || room.YawDegrees != 0 || room.HalfWidth != room.HalfDepth) return false;
            if (!IsFullHeight(room, list[0]) || !IsFullHeight(room, list[1]) || list[0].Width != list[1].Width) return false;

            Vec3 a = NormalOf(list[0].Edge), b = NormalOf(list[1].Edge);
            if (Math.Abs(Vec3.Dot(a, b)) > 0.5) return false;

            // Açıklık, öbür açık yüzün karşısındaki köşeye dayanır.
            int width = list[0].Width * StructureUnits.PerMeter / 100, half = room.HalfWidth, beside = half - width / 2;
            if ((int)Math.Round(Vec3.Dot(AlongOf(list[0].Edge), b)) * list[0].Offset != -beside) return false;
            if ((int)Math.Round(Vec3.Dot(AlongOf(list[1].Edge), a)) * list[1].Offset != -beside) return false;

            double h = StructureUnits.ToMeters(half);
            Vec3 center = new Vec3(room.CenterXMeters, room.FloorYMeters, room.CenterZMeters) + (a + b) * h;
            turn = new CorridorTurn(2 * half - width, width, center, a, b, room.HeightMeters);
            return true;
        }

        /// <summary>Kapaksız ve zeminden tavana açıklık mı (koridorun tam kesit geçidi)?</summary>
        public static bool IsFullHeight(in PrismRoom room, in RoomOpening o) =>
            o.Surface == OpeningSurface.Wall && o.Cover == CoverStyle.None && o.Cut == EdgeState.Open && o.Sill == 0 &&
            o.Height * StructureUnits.PerMeter == room.Height * 100;

        /// <summary>Kenarın dış normali (0 güney, 1 doğu, 2 kuzey, 3 batı).</summary>
        public static Vec3 NormalOf(int edge) =>
            edge == 0 ? new Vec3(0, 0, -1) : edge == 1 ? new Vec3(1, 0, 0) : edge == 2 ? new Vec3(0, 0, 1) : new Vec3(-1, 0, 0);

        /// <summary>Açıklık kaymasının arttığı yön.</summary>
        public static Vec3 AlongOf(int edge) =>
            edge == 0 ? new Vec3(1, 0, 0) : edge == 1 ? new Vec3(0, 0, 1) : edge == 2 ? new Vec3(-1, 0, 0) : new Vec3(0, 0, -1);
    }
}
