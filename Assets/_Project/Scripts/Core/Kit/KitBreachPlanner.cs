using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Kopuklar (DESIGN.md bölüm 23): molozun geldiği tavan ve duvar oyukları. Kiriş, lamba, kanal, tava, boru, tutamak ve
    /// açıklıkla çakışmayan ilk yere konur; çizim mesh'indeki deliği de verir. Seçim tamsayıdır. Thread-safe değildir.
    /// </summary>
    internal sealed class KitBreachPlanner
    {
        private const int M = KitPlanner.M, Cm = M / 100, Step = M / 10;
        private const int EndGap = M / 2, WallGap = 5 * Cm, Gap = 4 * Cm;
        private const int Reach = 12;
        private const int WallHalf = 60 * Cm, WallHalfHeight = 45 * Cm;

        // Tavan oyukları: parça, modelin x ve z yarı boyu (cm).
        private static readonly (KitPart Part, int X, int Z)[] Ceilings = { (KitPart.Tavan_Krater_A, 80, 60), (KitPart.Tavan_Krater_B, 50, 40) };

        // Duvar oyuğunun orta yüksekliği (cm): tutamağın üstünde, tavanın ve borunun altında.
        private static readonly int[] WallHeights = { 155, 170, 185, 145 };

        private readonly KitPlanner plan;
        private readonly List<(int T0, int T1, int S0, int S1, int Y0, int Y1)> blocked = new List<(int, int, int, int, int, int)>(64);

        public KitBreachPlanner(KitPlanner plan)
        {
            this.plan = plan;
        }

        public List<KitHole> Holes { get; } = new List<KitHole>(8);

        public void Clear()
        {
            Holes.Clear();
            blocked.Clear();
        }

        /// <summary>Yerinde duran her şeyi (yerdeki eşya hariç) engel sayar; bütün sabit parçalardan sonra çağrılır.</summary>
        public void Begin()
        {
            blocked.Clear();
            int w = plan.Width, h = plan.Height;
            foreach (KitPlanner.Frame f in plan.Frames) blocked.Add((f.T - M / 4, f.T + M / 4, 0, w, h - 35 * Cm, h));
            foreach (KitPlanner.Frame f in plan.Frames)
            {
                if (f.Left) blocked.Add((f.T - M / 4, f.T + M / 4, 0, M / 4, 0, h));
                if (f.Right) blocked.Add((f.T - M / 4, f.T + M / 4, w - M / 4, w, 0, h));
            }

            foreach (KitPlacement p in plan.Placements)
            {
                if (!TryGetBox(p.Part, out Aabb local)) continue;

                Aabb box = p.BoundsOf(local);
                plan.Local(box.Min, out double ta, out double sa, out double ya);
                plan.Local(box.Max, out double tb, out double sb, out double yb);
                blocked.Add((Low(Math.Min(ta, tb)), High(Math.Max(ta, tb)), Low(Math.Min(sa, sb)), High(Math.Max(sa, sb)), Low(ya), High(yb)));
            }
        }

        private static int Low(double meters) => (int)Math.Floor(meters * M + 0.01);
        private static int High(double meters) => (int)Math.Ceiling(meters * M - 0.01);

        /// <summary>Tavan oyuğu: (t, s)'ye en yakın sığan yer, en çok 1.2 m kayar.</summary>
        public bool TryAddCeiling(ulong h, int t, int s)
        {
            if (plan.HasCeilingHole || plan.IsBunker) return false;

            int firstTurn = SiteRandom.Pick(h, 0, 2), firstPart = SiteRandom.Pick(h, 1, 2);
            for (int i = 0; i < 2; i++)
            {
                (KitPart part, int x, int z) = Ceilings[(firstPart + i) & 1];
                for (int k = 0; k < 2; k++)
                {
                    bool isAlong = ((firstTurn + k) & 1) == 0;
                    int halfT = (isAlong ? x : z) * Cm, halfS = (isAlong ? z : x) * Cm;
                    if (!TryFindCeiling(t, s, halfT, halfS, out int at, out int across)) continue;

                    AddCeiling(part, at, across, halfT, halfS, isAlong, SiteRandom.Pick(h, 2, 2) == 0);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Yıkıntının üstündeki büyük oyuk: yeri bellidir.</summary>
        public void AddCeilingAt(int t, int s) => AddCeiling(KitPart.Tavan_Krater_A, t, s, 80 * Cm, 60 * Cm, true, true);

        private void AddCeiling(KitPart part, int t, int s, int halfT, int halfS, bool isAlong, bool forward)
        {
            int h = plan.Height;
            plan.Add(new KitPlacement(part, plan.At(KitPlanner.Meters(t), KitPlanner.Meters(s), KitPlanner.Meters(h)), plan.TurnsAlong(forward) + (isAlong ? 0 : 1)));
            blocked.Add((t - halfT, t + halfT, s - halfS, s + halfS, h - 46 * Cm, h));
            AddHole(plan.At(KitPlanner.Meters(t - halfT), KitPlanner.Meters(s - halfS), KitPlanner.Meters(h)),
                plan.At(KitPlanner.Meters(t + halfT), KitPlanner.Meters(s + halfS), KitPlanner.Meters(h)), 1);
        }

        private bool TryFindCeiling(int t, int s, int halfT, int halfS, out int at, out int across)
        {
            at = across = 0;
            long best = long.MaxValue;
            int y0 = plan.Height - 46 * Cm;
            for (int i = -Reach; i <= Reach; i++)
            {
                for (int k = -Reach; k <= Reach; k++)
                {
                    int a = t + i * Step, b = s + k * Step;
                    long d = (long)i * i + (long)k * k;
                    if (d >= best || a - halfT < EndGap || a + halfT > plan.Length - EndGap || b - halfS < WallGap || b + halfS > plan.Width - WallGap) continue;
                    if (IsBlocked(a - halfT, a + halfT, b - halfS, b + halfS, y0, plan.Height)) continue;
                    (at, across, best) = (a, b, d);
                }
            }

            return best < long.MaxValue;
        }

        /// <summary>Duvar oyuğu: yan duvarda, t'ye en yakın sığan yer, en çok 1.2 m kayar.</summary>
        public bool TryAddWall(ulong h, int t, int side)
        {
            if (plan.IsBunker) return false;

            int first = SiteRandom.Pick(h, 0, WallHeights.Length), s0 = side == 0 ? 0 : plan.Width - 14 * Cm, s1 = s0 + 14 * Cm;
            for (int i = 0; i <= Reach; i++)
            {
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    int at = t + sign * i * Step;
                    if (at - WallHalf < EndGap || at + WallHalf > plan.Length - EndGap || HitsOpening(side, at)) continue;
                    for (int k = 0; k < WallHeights.Length; k++)
                    {
                        int y = WallHeights[(first + k) % WallHeights.Length] * Cm;
                        if (IsBlocked(at - WallHalf, at + WallHalf, s0, s1, y - WallHalfHeight, y + WallHalfHeight)) continue;

                        AddWall(side, at, y);
                        return true;
                    }
                }
            }

            return false;
        }

        private void AddWall(int side, int t, int y)
        {
            plan.Add(new KitPlacement(KitPart.Duvar_Krater, plan.AtWall(side, KitPlanner.Meters(t), 0, KitPlanner.Meters(y)), plan.WallTurns(side)));
            blocked.Add((t - WallHalf, t + WallHalf, side == 0 ? 0 : plan.Width - M / 2, side == 0 ? M / 2 : plan.Width, y - WallHalfHeight, y + WallHalfHeight));
            AddHole(plan.AtWall(side, KitPlanner.Meters(t - WallHalf), 0, KitPlanner.Meters(y - WallHalfHeight)),
                plan.AtWall(side, KitPlanner.Meters(t + WallHalf), 0, KitPlanner.Meters(y + WallHalfHeight)), plan.AlongX ? 2 : 0);
        }

        private bool HitsOpening(int side, int t)
        {
            foreach (KitPlanner.Opening o in plan.Openings) if (o.Wall == side && o.High > t - WallHalf - M / 4 && o.Low < t + WallHalf + M / 4) return true;
            return false;
        }

        private void AddHole(Vec3 a, Vec3 b, int axis) => Holes.Add(new KitHole(Aabb.Union(new Aabb(a, a), new Aabb(b, b)), axis));

        private bool IsBlocked(int t0, int t1, int s0, int s1, int y0, int y1)
        {
            foreach (var b in blocked)
            {
                if (t1 + Gap > b.T0 && t0 - Gap < b.T1 && s1 + Gap > b.S0 && s0 - Gap < b.S1 && y1 > b.Y0 && y0 < b.Y1) return true;
            }

            return false;
        }

        // Duvarda ve tavanda duran parçaların yaklaşık kutusu, modelin ekseninde (eni ölçeklenen parçada payla).
        private static bool TryGetBox(KitPart part, out Aabb box)
        {
            double x, z0 = 0, z1 = 0, y0, y1;
            switch (part)
            {
                case KitPart.Lamba_Floresan:
                case KitPart.Lamba_Tavan_Bozuk:
                    (x, y0, y1, z0, z1) = (0.62, -0.16, 0.16, -0.2, 0);
                    break;
                case KitPart.Ampul_Ciplak: (x, y0, y1, z0, z1) = (0.15, -0.7, 0, -0.15, 0.15); break;
                case KitPart.Kanal_Duz:
                case KitPart.Kanal_Flans:
                case KitPart.Kanal_Agiz:
                    (x, y0, y1, z0, z1) = (0.55, -0.73, 0.0, -0.34, 0.34);
                    break;
                case KitPart.Kablo_Tava:
                case KitPart.Kablo_Demet:
                case KitPart.Kablo_Tava_Ayak:
                    (x, y0, y1, z0, z1) = (0.5, -0.24, 0.08, -0.36, 0);
                    break;
                case KitPart.Boru_Duz:
                case KitPart.Boru_Kelepce:
                    (x, y0, y1, z0, z1) = (0.5, -0.06, 0.06, -0.16, 0);
                    break;
                case KitPart.Boru_Vana: (x, y0, y1, z0, z1) = (0.25, -0.25, 0.25, -0.3, 0.25); break;
                case KitPart.Izgara: (x, y0, y1, z0, z1) = (0.32, -0.25, 0.25, -0.08, 0); break;
                case KitPart.Tutamak_Duz: (x, y0, y1, z0, z1) = (0.5, 0.5, 0.95, -0.12, 0); break;
                case KitPart.Fan_Govde: (x, y0, y1, z0, z1) = (0.47, -0.47, 0.47, -0.3, 0.1); break;
                case KitPart.Kablo_Sarkan_A:
                case KitPart.Kablo_Sarkan_B:
                case KitPart.Kablo_Sarkan_C:
                    (x, y0, y1, z0, z1) = (0.3, -0.2, 0, -0.1, 0.1); // Yalnızca asıldığı yer: kopuk ona değmeden yanında açılır.
                    break;
                default:
                    box = default;
                    return false;
            }

            box = new Aabb(new Vec3(-x, y0, z0), new Vec3(x, y1, z1));
            return true;
        }
    }
}
