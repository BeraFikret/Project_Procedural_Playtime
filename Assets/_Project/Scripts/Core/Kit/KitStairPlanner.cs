using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Merdiven boşluğunun kiti: her korkuluk katısının (IsRail) orta çizgisinde kit korkuluğu, kolların duvarında eğimli
    /// lambalar, sahanlıkların altında tavan lambası. Merdivenin planını bilmez; hücrenin katılarını okur (1-3 katlı
    /// merdiven ve kare şaft aynı kod).
    /// </summary>
    internal sealed class KitStairPlanner
    {
        /// <summary>Lambanın yüzeyden ışık noktasına derinliği (metre).</summary>
        internal const double LampDepth = 0.08;

        private const double Touch = 0.02;
        private const double LevelTouch = 0.05;

        // Köşede her iki ucun kapağı orta çizgiyi ahşabın dış yüzü kadar geçer; uç parçasının boyu 6 cm'dir.
        private const double CornerReach = 0.045;
        private const double EndLength = 0.06;
        private const double CornerSpan = 0.15;
        private const double WallLampHeight = 2.1;
        private const double WallLampHalf = 0.6;
        private const double MinHeadroom = 2.5;

        // Korkuluk katısının orta çizgisi: ekseni boyunca A'dan B'ye (artan koordinat); Y'ler yürünen yüzey.
        private struct Rail
        {
            public bool AlongX;
            public double A, B, Across;
            public double Ya, Yb;
            public int Inside; // Yürünen yan: enine eksende +1 ya da -1.
            public Aabb Box;
            public double Slope => (Yb - Ya) / (B - A);
            public Vec3 At(double u) => AlongX ? new Vec3(u, Ya + (u - A) * Slope, Across) : new Vec3(Across, Ya + (u - A) * Slope, u);
            public Vec3 End(int end) => At(end == 0 ? A : B);
            public double EndY(int end) => end == 0 ? Ya : Yb;
        }

        private readonly List<Rail> rails = new List<Rail>(32);
        private List<KitPlacement> placements;
        private KitLampStates states;
        private Aabb inner;

        // Yürüme yolunun boyu ve bir metre yükselişe düşen yol.
        private double pathLength, pathPerMeter;

        public void Plan(StructureCell cell, ulong lampHash, int lampChance, List<KitPlacement> placements, List<KitLamp> lamps,
            KitLampStates states, out double path)
        {
            this.placements = placements;
            this.states = states;
            inner = InnerOf(cell);
            CollectRails(cell);
            for (int i = 0; i < rails.Count; i++) AddRail(rails[i]);
            for (int i = 0; i < rails.Count; i++)
            {
                AddEnd(i, 0);
                AddEnd(i, 1);
            }

            MeasurePath(cell);
            path = pathLength;
            AddLamps(cell, lampHash, lampChance, lamps);
            this.placements = null;
            this.states = null;
        }

        private static Aabb InnerOf(StructureCell cell)
        {
            Vec3[] corners = cell.GetFootprint(0).Inner;
            double y0 = double.MaxValue, y1 = double.MinValue;
            for (int i = 0; i < cell.Rooms.Count; i++)
            {
                PrismRoom room = cell.Rooms[i];
                y0 = Math.Min(y0, room.FloorYMeters);
                y1 = Math.Max(y1, room.FloorYMeters + room.HeightMeters);
            }

            var a = new Vec3(corners[0].X, y0, corners[0].Z);
            var b = new Vec3(corners[2].X, y1, corners[2].Z);
            return Aabb.Union(new Aabb(a, a), new Aabb(b, b));
        }

        private void CollectRails(StructureCell cell)
        {
            rails.Clear();
            for (int i = 0; i < cell.Solids.Count; i++)
            {
                ConvexSolid solid = cell.Solids[i];
                if (!solid.IsRail) continue;

                Aabb box = solid.Bounds;
                bool alongX = box.Max.X - box.Min.X >= box.Max.Z - box.Min.Z;
                EndHeights(solid, alongX, false, out double ya, out double yb);
                var rail = new Rail
                {
                    AlongX = alongX,
                    A = alongX ? box.Min.X : box.Min.Z,
                    B = alongX ? box.Max.X : box.Max.Z,
                    Across = alongX ? (box.Min.Z + box.Max.Z) * 0.5 : (box.Min.X + box.Max.X) * 0.5,
                    Ya = ya,
                    Yb = yb,
                    Box = box,
                };
                rail.Inside = InsideOf(cell, rail);
                rails.Add(rail);
            }
        }

        // Katının iki ucundaki alt (ya da üst) yüksekliği.
        private static void EndHeights(ConvexSolid solid, bool alongX, bool top, out double low, out double high)
        {
            double a = alongX ? solid.Bounds.Min.X : solid.Bounds.Min.Z, b = alongX ? solid.Bounds.Max.X : solid.Bounds.Max.Z;
            low = high = top ? double.MinValue : double.MaxValue;
            for (int f = 0; f < solid.Faces.Count; f++)
            {
                ConvexFace face = solid.Faces[f];
                for (int k = 0; k < face.Count; k++)
                {
                    Vec3 p = face.Corner(k);
                    double u = alongX ? p.X : p.Z;
                    if (u - a < 1e-3) low = top ? Math.Max(low, p.Y) : Math.Min(low, p.Y);
                    if (b - u < 1e-3) high = top ? Math.Max(high, p.Y) : Math.Min(high, p.Y);
                }
            }
        }

        // Yürünen yan: korkuluğun üstünde durduğu plakanın ortası ne yanda?
        private static int InsideOf(StructureCell cell, in Rail rail)
        {
            for (int i = 0; i < cell.Solids.Count; i++)
            {
                ConvexSolid solid = cell.Solids[i];
                if (!solid.IsWalkable) continue;

                Aabb s = solid.Bounds, r = rail.Box;
                if (r.Min.X < s.Min.X - Touch || r.Max.X > s.Max.X + Touch || r.Min.Z < s.Min.Z - Touch || r.Max.Z > s.Max.Z + Touch) continue;
                if (Math.Abs(s.Max.Y - Math.Max(rail.Ya, rail.Yb)) > Touch) continue;

                double middle = rail.AlongX ? (s.Min.Z + s.Max.Z) * 0.5 : (s.Min.X + s.Max.X) * 0.5;
                return middle >= rail.Across ? 1 : -1;
            }

            return 1;
        }

        // Ahşap taraf (-Z) yürünen yana: dışarısı öbür yan.
        private static int TurnsOf(in Rail rail) =>
            rail.AlongX ? KitPlacement.TurnsFacing(0, -rail.Inside) : KitPlacement.TurnsFacing(-rail.Inside, 0);

        private static double AlongSign(in Rail rail, int turns)
        {
            Vec3 x = KitPlacement.AxisX(turns);
            return rail.AlongX ? x.X : x.Z;
        }

        private void AddRail(in Rail rail)
        {
            double length = rail.B - rail.A;
            int count = Math.Max(1, (int)Math.Round(length));
            double piece = length / count;
            int turns = TurnsOf(rail);
            double slope = rail.Slope * AlongSign(rail, turns);
            KitPart post = Math.Abs(slope) > 1e-6 ? KitPart.Korkuluk_Dikme_Merdiven : KitPart.Korkuluk_Dikme;
            for (int i = 0; i < count; i++)
            {
                Vec3 at = rail.At(rail.A + (i + 0.5) * piece);
                placements.Add(new KitPlacement(KitPart.Korkuluk_Duz, at, turns, piece, slope));
                placements.Add(new KitPlacement(post, at, turns));
            }
        }

        // Uç: duvara değiyorsa boş; başka korkuluğa değiyorsa orta çizgiler köşede birleştirilir; yoksa uç kapağı.
        private void AddEnd(int index, int end)
        {
            Rail rail = rails[index];
            double u = end == 0 ? rail.A : rail.B;
            double wall = rail.AlongX ? (end == 0 ? inner.Min.X : inner.Max.X) : (end == 0 ? inner.Min.Z : inner.Max.Z);
            if (Math.Abs(u - wall) <= Touch) return;

            int turns = TurnsOf(rail);
            int outward = end == 0 ? -1 : 1;
            for (int k = 0; k < rails.Count; k++)
            {
                if (k == index || !Meets(rail, end, rails[k], out int otherEnd)) continue;

                Rail other = rails[k];
                if (other.AlongX != rail.AlongX)
                {
                    AddFiller(rail.End(end), u, other.Across, rail.AlongX, turns);

                    // Köşe (T birleşimi değil): uç, öbür korkuluğun dış yüzünde kapanır.
                    if (Math.Abs(rail.Across - (otherEnd == 0 ? other.A : other.B)) <= CornerSpan)
                    {
                        Vec3 end0 = rail.End(end);
                        double corner = outward * Math.Max(outward * u, outward * other.Across);
                        AddCap(rail.AlongX ? new Vec3(corner, end0.Y, end0.Z) : new Vec3(end0.X, end0.Y, corner), rail.AlongX, outward, turns, 0.0, CornerReach);
                    }
                }
                else
                {
                    AddCap(rail.End(end), rail.AlongX, outward, turns, rail.Slope, CornerReach);
                    if (index > k) return;

                    // Yan yana iki kol: uçları sahanlığa bakan kısa bir parçayla birleşir.
                    int side = rail.AlongX ? KitPlacement.TurnsFacing(-outward, 0) : KitPlacement.TurnsFacing(0, -outward);
                    AddFiller(rail.End(end), rail.Across, other.Across, !rail.AlongX, side);
                    int toOther = other.Across > rail.Across ? 1 : -1;
                    Vec3 near = rail.End(end);
                    AddCap(near, !rail.AlongX, -toOther, side, 0.0, CornerReach);
                    AddCap(rail.AlongX ? new Vec3(near.X, near.Y, other.Across) : new Vec3(other.Across, near.Y, near.Z), !rail.AlongX, toOther, side, 0.0, CornerReach);
                }

                return;
            }

            AddCap(rail.End(end), rail.AlongX, outward, turns, rail.Slope, EndLength);
        }

        // Uç parçası: at'ten outward yönüne length kadar; ters yöndeyse aynalı mesh (eksi ölçek).
        private void AddCap(Vec3 at, bool alongX, int outward, int turns, double slope, double length)
        {
            Vec3 x = KitPlacement.AxisX(turns);
            double sign = alongX ? x.X : x.Z, scale = length / EndLength;
            placements.Add(new KitPlacement(KitPart.Korkuluk_Uc, at, turns, sign == outward ? scale : -scale, slope * sign));
        }

        // Kısa düz parça: eksende from'dan to'ya, öbür koordinatlar at'ten.
        private void AddFiller(Vec3 at, double from, double to, bool alongX, int turns)
        {
            double size = Math.Abs(to - from);
            if (size < 1e-3) return;

            double middle = (from + to) * 0.5;
            Vec3 p = alongX ? new Vec3(middle, at.Y, at.Z) : new Vec3(at.X, at.Y, middle);
            placements.Add(new KitPlacement(KitPart.Korkuluk_Duz, p, turns, size));
        }

        private static bool Meets(in Rail rail, int end, in Rail other, out int otherEnd)
        {
            double u = end == 0 ? rail.A : rail.B;
            Aabb r = rail.Box, o = other.Box;
            double lowX = rail.AlongX ? u : r.Min.X, highX = rail.AlongX ? u : r.Max.X;
            double lowZ = rail.AlongX ? r.Min.Z : u, highZ = rail.AlongX ? r.Max.Z : u;
            otherEnd = 0;
            if (lowX > o.Max.X + Touch || highX < o.Min.X - Touch || lowZ > o.Max.Z + Touch || highZ < o.Min.Z - Touch) return false;

            double at = rail.AlongX == other.AlongX ? u : rail.Across;
            otherEnd = Math.Abs(at - other.A) <= Math.Abs(at - other.B) ? 0 : 1;
            return Math.Abs(other.EndY(otherEnd) - rail.EndY(end)) <= LevelTouch;
        }

        // Yol: eğimli kolların boyu + sahanlıkların uzun kenarı. Lambanın yoldaki yeri yüksekliğinden bulunur.
        private void MeasurePath(StructureCell cell)
        {
            pathLength = 0.0;
            for (int i = 0; i < cell.Solids.Count; i++)
            {
                ConvexSolid solid = cell.Solids[i];
                if (!solid.IsWalkable) continue;

                Aabb b = solid.Bounds;
                double dx = b.Max.X - b.Min.X, dz = b.Max.Z - b.Min.Z, flat = Math.Max(dx, dz);
                EndHeights(solid, dx >= dz, true, out double y0, out double y1);
                pathLength += Math.Sqrt(flat * flat + (y1 - y0) * (y1 - y0));
            }

            pathPerMeter = pathLength / Math.Max(1.0, inner.Max.Y - inner.Min.Y);
        }

        private void AddLamp(List<KitLamp> lamps, Vec3 at, Vec3 along, Vec3 facing, bool isBroken)
        {
            lamps.Add(new KitLamp(at, along, facing, isBroken ? KitLampState.Broken : KitLampState.Lit));
            states.Add(0, Math.Max(0.0, at.Y - WallLampHeight - inner.Min.Y) * pathPerMeter);
        }

        private void AddLamps(StructureCell cell, ulong hash, int chance, List<KitLamp> lamps)
        {
            int draw = 0;
            for (int i = 0; i < cell.Solids.Count; i++)
            {
                ConvexSolid solid = cell.Solids[i];
                if (!solid.IsWalkable) continue;

                Aabb b = solid.Bounds;
                bool alongX = b.Max.X - b.Min.X >= b.Max.Z - b.Min.Z;
                EndHeights(solid, true, true, out double x0, out double x1);
                EndHeights(solid, false, true, out double z0, out double z1);
                bool slopesX = Math.Abs(x1 - x0) > Touch, slopesZ = Math.Abs(z1 - z0) > Touch;
                if (slopesX || slopesZ)
                {
                    // Kama (merdivenin altındaki dolgu) kol değildir: tabanı düzdür.
                    EndHeights(solid, slopesX, false, out double under0, out double under1);
                    if (Math.Abs(under1 - under0) <= Touch) continue;

                    AddFlightLamps(b, slopesX, slopesX ? x0 : z0, slopesX ? x1 : z1, hash, chance, ref draw, lamps);
                    continue;
                }

                if (b.Min.Y - inner.Min.Y < MinHeadroom) continue;

                bool broken = SiteRandom.Pick(hash, draw++, 10000) < chance;
                var at = new Vec3((b.Min.X + b.Max.X) * 0.5, b.Min.Y, (b.Min.Z + b.Max.Z) * 0.5);
                placements.Add(new KitPlacement(broken ? KitPart.Lamba_Tavan_Bozuk : KitPart.Lamba_Floresan, at, alongX ? 0 : 3, mount: KitMount.Ceiling));
                AddLamp(lamps, at - new Vec3(0, LampDepth, 0), KitPlacement.AxisX(alongX ? 0 : 3), new Vec3(0, -1, 0), broken);
            }
        }

        // Duvara bitişik kolun duvarında, eğim çizgisinin 2.1 m üstünde iki lamba.
        private void AddFlightLamps(in Aabb b, bool alongX, double y0, double y1, ulong hash, int chance, ref int draw, List<KitLamp> lamps)
        {
            double low = alongX ? b.Min.Z - inner.Min.Z : b.Min.X - inner.Min.X;
            double high = alongX ? inner.Max.Z - b.Max.Z : inner.Max.X - b.Max.X;
            if (low > Touch && high > Touch) return;

            bool atLow = low <= Touch;
            double wall = alongX ? (atLow ? inner.Min.Z : inner.Max.Z) : (atLow ? inner.Min.X : inner.Max.X);
            int turns = alongX ? KitPlacement.TurnsFacing(0, atLow ? -1 : 1) : KitPlacement.TurnsFacing(atLow ? -1 : 1, 0);
            double u0 = alongX ? b.Min.X : b.Min.Z, u1 = alongX ? b.Max.X : b.Max.Z;
            double slope = (y1 - y0) / (u1 - u0);
            Vec3 axis = KitPlacement.AxisX(turns);
            double sign = alongX ? axis.X : axis.Z;
            Vec3 inward = KitPlacement.AxisZ(turns) * -1.0;
            for (int i = 0; i < 2; i++)
            {
                double u = u0 + (u1 - u0) * (0.25 + 0.5 * i);
                double y = y0 + (u - u0) * slope + WallLampHeight;
                if (y + Math.Abs(slope) * WallLampHalf + 0.1 > inner.Max.Y) continue;

                bool broken = SiteRandom.Pick(hash, draw++, 10000) < chance;
                Vec3 at = alongX ? new Vec3(u, y, wall) : new Vec3(wall, y, u);
                placements.Add(new KitPlacement(broken ? KitPart.Lamba_Floresan_Bozuk : KitPart.Lamba_Floresan, at, turns, 1.0, slope * sign));
                double run = 1.0 / Math.Sqrt(1.0 + slope * slope);
                var along = alongX ? new Vec3(run, slope * run, 0) : new Vec3(0, slope * run, run);
                AddLamp(lamps, at + inward * LampDepth, along, inward, broken);
            }
        }
    }
}
