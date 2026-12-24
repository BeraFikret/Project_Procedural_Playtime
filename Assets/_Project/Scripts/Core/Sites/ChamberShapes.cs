using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Uç oda biçimleri (M4a'nın geçici oda kaynağından taşındı): yaw'lı dikdörtgen, yuvarlak N-gen ve
    /// sekizgen; net yükseklik 2.5-40 m. Bütün kararlar tamsayıdır ve odanın kimliğinden gelir. Yuvarlak
    /// odada kenar sayısı 360'ı bölen bir çift sayıdır; böylece her kenarın normali tam derecedir ve ikinci
    /// koridor tamsayı yaw ile çıkabilir.
    /// </summary>
    public static class ChamberShapes
    {
        /// <summary>Oda duvarı (0.3 m), 1/16 m'ye yukarı yuvarlanmış.</summary>
        public const int WallUnits = 5;

        private static readonly int[] RoundSides = { 12, 18, 20, 24, 30 };

        // Dikdörtgen ve sekizgenin batı kenarı, yuvarlakta N/2. kenar: normali yerel -X.
        private const int RectangleWest = 3;
        private const int OctagonWest = 6;

        private const int DoorEdgeMin = 45; // 2.8 m

        // Odanın her kararı kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private enum Draw
        {
            Kind = 1,
            HalfWidth = 2,
            HalfDepth = 3,
            Chamfer = 4,
            Sides = 5,
            Radius = 6,
            HeightClass = 7,
            Height = 8,
        }

        /// <summary>
        /// Odayı kurar: yaw verilen açıdır (koridorun gidiş yönü), giriş kapısı yaw + 180'e bakar. Yükseklik
        /// maxHeight'ı aşamaz; 2.5 m bile sığmıyorsa false.
        /// </summary>
        public static bool TryCreate(ulong id, int yaw, int floorY, int maxHeight, out ChamberRoom room)
        {
            room = default;
            int height = PickHeight(id, maxHeight);
            if (height < PrismRoom.MinHeight) return false;

            yaw = IntTrig.Normalize(yaw);
            int kind = Range(id, Draw.Kind, 0, 9);
            if (kind < 4)
            {
                int halfWidth = Range(id, Draw.HalfWidth, 32, 320);
                int halfDepth = Range(id, Draw.HalfDepth, 32, 320);
                PrismRoom template = PrismRoom.CreateRectangle(id, 0, 0, halfWidth, halfDepth, yaw, floorY, height)
                    .WithEdge(RectangleWest, EdgeState.Door);
                room = new ChamberRoom(template, RectangleWest, halfWidth + WallUnits, false,
                    halfWidth + WallUnits, halfDepth + WallUnits, 0);
            }
            else if (kind < 7)
            {
                int radius = Range(id, Draw.Radius, 96, 448);
                int fitting = 0;
                foreach (int sides in RoundSides) if (StructureUnits.PolygonEdge(radius, sides) >= DoorEdgeMin) fitting++;
                int n = 0;
                int pick = SiteRandom.Pick(SiteRandom.Draw(id, (int)Draw.Sides), fitting);
                foreach (int sides in RoundSides)
                {
                    if (StructureUnits.PolygonEdge(radius, sides) < DoorEdgeMin) continue;
                    if (pick-- == 0) n = sides;
                }

                PrismRoom template = PrismRoom.CreateRound(id, 0, 0, radius, n, yaw, floorY, height, halfStep: true)
                    .WithEdge(n / 2, EdgeState.Door);
                room = new ChamberRoom(template, n / 2, RoundApothem(radius, n), true, 0, 0, radius + 2 * WallUnits);
            }
            else
            {
                int halfWidth = Range(id, Draw.HalfWidth, 48, 320);
                int halfDepth = Range(id, Draw.HalfDepth, 48, 320);
                int chamfer = Range(id, Draw.Chamfer, 16, Math.Min(halfWidth, halfDepth) / 2);
                PrismRoom template = PrismRoom.CreateOctagon(id, 0, 0, halfWidth, halfDepth, chamfer, yaw, floorY, height)
                    .WithEdge(OctagonWest, EdgeState.Door);
                room = new ChamberRoom(template, OctagonWest, halfWidth + WallUnits, false,
                    halfWidth + WallUnits, halfDepth + WallUnits, 0);
            }

            return room.Template.GetEdge(room.EntryEdge) == EdgeState.Door;
        }

        /// <summary>exits'i temizleyip girişten başka, kapı sığan kenarlarla doldurur (sabit sırayla).</summary>
        public static void GetExits(in ChamberRoom room, List<ChamberExit> exits)
        {
            if (exits == null) throw new ArgumentNullException(nameof(exits));

            exits.Clear();
            PrismRoom t = room.Template;
            int across = t.HalfDepth + WallUnits;
            int along = t.HalfWidth + WallUnits;
            switch (t.Shape)
            {
                case RoomShape.Rectangle:
                    Add(t, exits, 1, 0, along);
                    Add(t, exits, 2, 90, across);
                    Add(t, exits, 0, 270, across);
                    break;
                case RoomShape.Octagon:
                    // Pahın dış yüzü: (w + d - c) / kök 2. Pahın ortası (w - c/2, d - c/2) olduğu için w ≠ d iken
                    // normalden yana kayar; koridor oradan çıkar.
                    int chamfer = (int)(((long)(t.HalfWidth + t.HalfDepth - t.Chamfer) * IntTrig.Cos(45)) >> 16) + WallUnits;
                    Add(t, exits, 2, 0, along);
                    Add(t, exits, 3, 45, chamfer, ChamferTangent(t, 45));
                    Add(t, exits, 4, 90, across);
                    Add(t, exits, 5, 135, chamfer, ChamferTangent(t, 135));
                    Add(t, exits, 7, 225, chamfer, ChamferTangent(t, 225));
                    Add(t, exits, 0, 270, across);
                    Add(t, exits, 1, 315, chamfer, ChamferTangent(t, 315));
                    break;
                default:
                    int apothem = RoundApothem(t.HalfWidth, t.SideCount);
                    for (int e = 0; e < t.SideCount; e++)
                    {
                        if (e != room.EntryEdge) Add(t, exits, e, 360 * e / t.SideCount, apothem);
                    }

                    break;
            }
        }

        private static void Add(in PrismRoom room, List<ChamberExit> exits, int edge, int angle, int apothem, int tangent = 0)
        {
            if (room.WithEdge(edge, EdgeState.Door).GetEdge(edge) == EdgeState.Door)
            {
                exits.Add(new ChamberExit(edge, angle, apothem, tangent));
            }
        }

        // Pah ortasının (±(w - c/2), ±(d - c/2)) normale dik bileşeni; sol yön (-sin a, cos a). İki katıyla
        // hesaplanır, tamsayı kalsın diye.
        private static int ChamferTangent(in PrismRoom t, int angle)
        {
            long x2 = (IntTrig.Cos(angle) > 0 ? 1 : -1) * (2L * t.HalfWidth - t.Chamfer);
            long z2 = (IntTrig.Sin(angle) > 0 ? 1 : -1) * (2L * t.HalfDepth - t.Chamfer);
            return (int)((-IntTrig.Sin(angle) * x2 + IntTrig.Cos(angle) * z2) >> 17);
        }

        private static int RoundApothem(int radius, int sides) =>
            (int)(((long)radius * StructureUnits.CosQ16(sides)) >> 16) + WallUnits;

        // Alçak (2.5-3 m), normal (3.25-6 m) ya da yüksek salon (8-40 m); en çok maxHeight.
        private static int PickHeight(ulong id, int maxHeight)
        {
            int cap = Math.Min(PrismRoom.MaxHeight, maxHeight) / PrismRoom.VerticalStep * PrismRoom.VerticalStep;
            if (cap < PrismRoom.MinHeight) return 0;

            int heightClass = Range(id, Draw.HeightClass, 0, 9);
            int min = heightClass < 3 ? PrismRoom.MinHeight : heightClass < 7 ? 52 : 128;
            int max = heightClass < 3 ? 48 : heightClass < 7 ? 96 : PrismRoom.MaxHeight;
            max = Math.Min(max, cap);
            min = Math.Min(min, max);
            return Range(id, Draw.Height, min / PrismRoom.VerticalStep, max / PrismRoom.VerticalStep) * PrismRoom.VerticalStep;
        }

        // [min, max] aralığında (iki uç dahil).
        private static int Range(ulong id, Draw draw, int min, int max) =>
            min + SiteRandom.Pick(WorldHash.Mix64(id ^ WorldHash.Mix64((ulong)draw)), max - min + 1);
    }
}
