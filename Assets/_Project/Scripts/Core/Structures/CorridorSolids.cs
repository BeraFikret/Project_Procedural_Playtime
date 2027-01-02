using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Koridorun dikdörtgen odasına eklenen katılar (DESIGN.md bölüm 25): dönüş kutusunun kavisi ya da pahı, sığınak kesitinin
    /// üst köşeleri, alt eğimi ve kaburgaları. Yalnızca odanın ölçüsünden ve açıklıklarından hesaplanır; karar içermez.
    /// </summary>
    public static class CorridorSolids
    {
        /// <summary>Alt eğim: yatay ve dikey (metre).</summary>
        public const double SlopeWidth = 0.3, SlopeHeight = 0.9;

        /// <summary>Açıklığın iki yanında düz duvar nişinin payı.</summary>
        public const double NicheMargin = 0.3;

        /// <summary>Kaburga: eni, çıkıntısı, aralığı.</summary>
        public const double RibWidth = 0.3, RibDepth = 0.12, RibSpacing = 5.0;

        /// <summary>Tonozun yay dilimi.</summary>
        public const int VaultSlices = 8;

        private const double MinPiece = 0.2, GuardDepth = 0.18, GuardHeight = 1.6, GuardTaper = 0.3;
        private static readonly double[] RibShifts = { 0.0, 0.5, -0.5 };

        /// <summary>Sekizgenin pahı ya da tonozun yarıçapı (metre).</summary>
        public static double CornerOf(CorridorProfile profile, double width) => profile == CorridorProfile.Vault ? width * 0.375 : width * 0.25;

        /// <summary>Odanın katıları; gerekmiyorsa null.</summary>
        public static ConvexSolid[] Create(in PrismRoom room, CorridorProfile profile)
        {
            if (profile == CorridorProfile.None) return null;

            var list = new List<ConvexSolid>();
            if (CorridorTurn.TryGet(room, out CorridorTurn turn)) AddTurn(turn, list);
            else if (profile != CorridorProfile.Plain) AddBunker(room, profile, list);
            return list.Count == 0 ? null : list.ToArray();
        }

        // ---------- Dönüş ----------

        private static void AddTurn(in CorridorTurn turn, List<ConvexSolid> list)
        {
            if (turn.RadiusUnits == 0) return;

            Vec3 c = turn.Center, a = turn.FaceA, b = turn.FaceB, up = new Vec3(0, turn.Height, 0);
            double r = turn.Radius, s = r + turn.Width;
            Vec3 corner = c - (a + b) * s;
            if (!turn.IsCurved)
            {
                double cut = s - turn.Width * 0.5;
                list.Add(ConvexSolid.CreatePrism(new[] { c, c - b * r, c - a * r }, up));
                list.Add(ConvexSolid.CreatePrism(new[] { corner, corner + a * cut, corner + b * cut }, up));
                return;
            }

            const int N = CorridorTurn.Slices;
            var inner = new Vec3[N + 2];
            inner[0] = c;
            for (int i = 0; i <= N; i++) inner[i + 1] = CorridorTurn.OnArc(c, a, b, r, i / (double)N);
            list.Add(ConvexSolid.CreatePrism(inner, up, smoothFrom: 1, smoothCount: N, smoothCenter: c));
            for (int i = 0; i < N; i++)
            {
                Vec3 p = CorridorTurn.OnArc(c, a, b, s, i / (double)N), q = CorridorTurn.OnArc(c, a, b, s, (i + 1) / (double)N);
                list.Add(ConvexSolid.CreatePrism(new[] { corner, p, q }, up, smoothFrom: 1, smoothCount: 1, smoothCenter: c));
            }
        }

        // ---------- Sığınak kesiti ----------

        /// <summary>Koridorun ekseni X mi? Tam kesit geçidi olan yüz ekseni verir; yoksa uzun kenar.</summary>
        public static bool IsAlongX(in PrismRoom room)
        {
            foreach (RoomOpening o in room.ExtraOpenings) if (CorridorTurn.IsFullHeight(room, o)) return o.Edge == 1 || o.Edge == 3;
            return room.HalfWidth >= room.HalfDepth;
        }

        // Kesit çerçevesi: t eksen boyunca, s enine, y yukarı; yan 1'de s aynalanır.
        private readonly struct Frame
        {
            public Frame(in PrismRoom room, bool alongX)
            {
                double hx = StructureUnits.ToMeters(room.HalfWidth), hz = StructureUnits.ToMeters(room.HalfDepth);
                Origin = new Vec3(room.CenterXMeters - hx, room.FloorYMeters, room.CenterZMeters - hz);
                AlongX = alongX;
                Length = 2 * (alongX ? hx : hz);
                Width = 2 * (alongX ? hz : hx);
                Height = room.HeightMeters;
            }

            public Vec3 Origin { get; }
            public bool AlongX { get; }
            public double Length { get; }
            public double Width { get; }
            public double Height { get; }

            public Vec3 At(double t, int side, in Vec2 p)
            {
                double s = side == 0 ? p.S : Width - p.S;
                return Origin + (AlongX ? new Vec3(t, p.Y, s) : new Vec3(s, p.Y, t));
            }

            public Vec3 Along(double length) => AlongX ? new Vec3(length, 0, 0) : new Vec3(0, 0, length);
        }

        private readonly struct Vec2
        {
            public Vec2(double s, double y)
            {
                S = s;
                Y = y;
            }

            public double S { get; }
            public double Y { get; }
        }

        private static void AddBunker(in PrismRoom room, CorridorProfile profile, List<ConvexSolid> list)
        {
            var f = new Frame(room, IsAlongX(room));
            double corner = CornerOf(profile, f.Width);
            Vec2[] arc = ArcOf(profile, f.Height, corner);
            var gaps = new List<(double Low, double High)>();
            var all = new List<(double Low, double High)>();
            bool joinStart = false, joinEnd = false;
            foreach (RoomOpening o in room.ExtraOpenings)
            {
                if (o.IsHorizontal) continue;
                bool isEnd = f.AlongX == (o.Edge == 1 || o.Edge == 3);
                if (!isEnd || !CorridorTurn.IsFullHeight(room, o)) continue;
                if (o.Edge == 1 || o.Edge == 2) joinEnd = true;
                else joinStart = true;
            }

            for (int side = 0; side < 2; side++)
            {
                CollectGaps(room, f, side, gaps);
                all.AddRange(gaps);
                double from = 0.0;
                for (int i = 0; i <= gaps.Count; i++)
                {
                    double to = i < gaps.Count ? gaps[i].Low : f.Length;
                    if (to - from >= MinPiece) AddSide(f, side, from, to, arc, list);
                    if (i < gaps.Count) from = Math.Max(from, gaps[i].High);
                }
            }

            // Kaburgalar: dönüşle birleşen uçta bir, aralarda 4-6 m'de bir; kapı nişine denk gelen kayar ya da konmaz.
            if (joinStart) AddRib(f, 0.0, arc, list);
            if (joinEnd) AddRib(f, f.Length - RibWidth, arc, list);
            int bays = BaysOf(f.Length);
            for (int i = 1; i < bays; i++)
            {
                foreach (double shift in RibShifts)
                {
                    double at = f.Length * i / bays + shift - RibWidth * 0.5;
                    if (HitsGap(all, at, at + RibWidth)) continue;

                    AddRib(f, at, arc, list);
                    break;
                }
            }
        }

        /// <summary>Kaburgaların böldüğü aralık sayısı (lambalar aralıkların ortasındadır).</summary>
        public static int BaysOf(double length) => Math.Max(1, (int)Math.Round(length / RibSpacing));

        private static bool HitsGap(List<(double Low, double High)> gaps, double from, double to)
        {
            foreach ((double low, double high) in gaps) if (to > low && from < high) return true;
            return false;
        }

        // Yan duvardaki açıklıkların nişleri (payla), baştan sona sıralı.
        private static void CollectGaps(in PrismRoom room, in Frame f, int side, List<(double Low, double High)> gaps)
        {
            gaps.Clear();
            int edge = f.AlongX ? (side == 0 ? 0 : 2) : side == 0 ? 3 : 1;
            foreach (RoomOpening o in room.ExtraOpenings)
            {
                if (o.IsHorizontal || o.Edge != edge) continue;

                double at = f.Length * 0.5 + StructureUnits.ToMeters(o.Edge < 2 ? o.Offset : -o.Offset), half = o.Width / 200.0 + NicheMargin;
                gaps.Add((at - half, at + half));
            }

            gaps.Sort((a, b) => a.Low.CompareTo(b.Low));
        }

        // Üst köşenin kesiti: duvardan tavana, sekizgende tek parça, tonozda yay.
        private static Vec2[] ArcOf(CorridorProfile profile, double height, double corner)
        {
            if (profile != CorridorProfile.Vault) return new[] { new Vec2(0, height - corner), new Vec2(corner, height) };

            var arc = new Vec2[VaultSlices + 1];
            for (int i = 0; i <= VaultSlices; i++)
            {
                double angle = i * Math.PI * 0.5 / VaultSlices;
                arc[i] = new Vec2(corner - corner * Math.Cos(angle), height - corner + corner * Math.Sin(angle));
            }

            return arc;
        }

        private static void AddSide(in Frame f, int side, double from, double to, Vec2[] arc, List<ConvexSolid> list)
        {
            Vec3 along = f.Along(to - from);
            var top = new Vec2(0, f.Height);
            bool isVault = arc.Length > 2;
            Vec3 axis = isVault ? f.At(from, side, new Vec2(arc[arc.Length - 1].S, arc[0].Y)) : default;
            for (int i = 0; i + 1 < arc.Length; i++)
            {
                var section = new[] { f.At(from, side, top), f.At(from, side, arc[i]), f.At(from, side, arc[i + 1]) };
                list.Add(ConvexSolid.CreatePrism(section, along, smoothFrom: 1, smoothCount: isVault ? 1 : 0, smoothCenter: axis));
            }

            list.Add(ConvexSolid.CreatePrism(new[]
            {
                f.At(from, side, new Vec2(0, 0)), f.At(from, side, new Vec2(SlopeWidth, 0)), f.At(from, side, new Vec2(0, SlopeHeight)),
            }, along, SolidRole.Visual));

            // Eğime yaslanan kapsülün yer kontrolü zemini değil eğimi görür ve koşarken durur: oyuncu eğime değmeden önce dik,
            // görünmez bir levhaya değer. Uçları niş tarafına inceliyor; üstüne zıplanamayacak kadar yüksek.
            double taper = Math.Min(GuardTaper, (to - from) * 0.5 - 0.01);
            list.Add(ConvexSolid.CreatePrism(new[]
            {
                f.At(from, side, default), f.At(from + taper, side, new Vec2(GuardDepth, 0)),
                f.At(to - taper, side, new Vec2(GuardDepth, 0)), f.At(to, side, default),
            }, new Vec3(0, GuardHeight, 0), SolidRole.Guard));
        }

        // Kesiti izleyen kaburga: yalnızca görünür (oyuncu 12 cm'lik çıkıntıya takılmasın).
        private static void AddRib(in Frame f, double at, Vec2[] arc, List<ConvexSolid> list)
        {
            var line = new List<Vec2>(arc.Length + 2) { new Vec2(SlopeWidth, 0), new Vec2(0, SlopeHeight) };
            line.AddRange(arc);
            line.Add(new Vec2(f.Width * 0.5, f.Height));
            int n = line.Count;
            var inner = new Vec2[n];
            for (int i = 0; i < n; i++)
            {
                Vec2 before = i > 0 ? NormalOf(line[i - 1], line[i]) : default, after = i < n - 1 ? NormalOf(line[i], line[i + 1]) : default;
                if (i == 0) inner[i] = new Vec2(line[i].S + RibDepth / after.S, 0);
                else if (i == n - 1) inner[i] = new Vec2(line[i].S, line[i].Y - RibDepth);
                else
                {
                    double k = RibDepth / (1.0 + before.S * after.S + before.Y * after.Y);
                    inner[i] = new Vec2(line[i].S + (before.S + after.S) * k, line[i].Y + (before.Y + after.Y) * k);
                }
            }

            Vec3 along = f.Along(RibWidth);
            for (int side = 0; side < 2; side++)
            {
                for (int i = 0; i + 1 < n; i++)
                {
                    var section = new[] { f.At(at, side, line[i]), f.At(at, side, line[i + 1]), f.At(at, side, inner[i + 1]), f.At(at, side, inner[i]) };
                    list.Add(ConvexSolid.CreatePrism(section, along, SolidRole.Visual, true));
                }
            }
        }

        // Kesit çizgisi yukarı giderken iç taraf: (dy, -ds).
        private static Vec2 NormalOf(in Vec2 a, in Vec2 b)
        {
            double s = b.S - a.S, y = b.Y - a.Y, length = Math.Sqrt(s * s + y * y);
            return new Vec2(y / length, -s / length);
        }
    }
}
