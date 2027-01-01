using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Koridorun ikinci katı (DESIGN.md bölüm 22): zemindeki su. Birinci kitin kararlarını yalnızca okur, kendi hash
    /// kanallarını kullanır. Seçimler tamsayıdır; suyun kenar çizgisi yalnızca görünümdür. Thread-safe değildir.
    /// </summary>
    internal sealed class KitDecorPlanner
    {
        private const int M = KitPlanner.M;
        private const int Bay = KitPlanner.FrameSpacing;

        private const int RimPoints = 28, BaysPerCluster = 3;
        private const double RimStep = 0.06, WallGap = 0.03, ColumnGap = 0.05, MinRim = 0.12;
        private const int FilmMinLength = 8 * M;

        private readonly KitPlanner plan;
        private readonly List<KitWater> waters = new List<KitWater>(16);
        private KitDecorRule rule;

        public KitDecorPlanner(KitPlanner plan)
        {
            this.plan = plan;
        }

        public KitWater[] Waters => waters.Count == 0 ? Array.Empty<KitWater>() : waters.ToArray();

        public void Clear() => waters.Clear();

        /// <param name="wearShare">Parçanın yıpranmasının alanınkine oranı (yüzde, 50-150).</param>
        public void AddCorridor(ulong cellId, KitDecorRule rule, int start, int wearShare)
        {
            this.rule = rule;
            AddWater(plan.History.HashOf(cellId, HashChannel.KitWater), start, wearShare);
        }

        private void AddWater(ulong hash, int start, int wearShare)
        {
            if (plan.Length >= FilmMinLength && SiteRandom.Pick(hash, 0, 10000) < rule.FilmPercent * wearShare)
            {
                AddFilm();
                return;
            }

            if (rule.PuddlePercent <= 0) return;

            // Kümeler: her üç bölmeden biri ıslak (iki kat), ikisi kuru (yarım); ortalama değişmez.
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                int cluster = SiteRandom.Pick(hash, 100 + bay / BaysPerCluster, 3) == 0 ? 200 : 50;
                int draw = 1000 + 16 * bay;
                if (SiteRandom.Pick(hash, draw, 1000000) >= rule.PuddlePercent * wearShare * cluster) continue;

                int at = Math.Max(M, Math.Min(plan.Length - M, t + SiteRandom.Pick(hash, draw + 1, 2 * M) - M));
                int s = M / 2 + SiteRandom.Pick(hash, draw + 2, Math.Max(1, plan.Width - M));
                AddPuddle(SiteRandom.Draw(hash, draw + 3), KitPlanner.Meters(at), KitPlanner.Meters(s));
            }
        }

        private void AddPuddle(ulong hash, double t, double s)
        {
            double along = 0.7 + 1.3 * Unit(hash, 0), across = 0.5 + 0.28 * KitPlanner.Meters(plan.Width) * Unit(hash, 1);
            across = Math.Min(across, 2.2);
            if (IsBlocked(t, s)) return;

            double p1 = Tau * Unit(hash, 2), p2 = Tau * Unit(hash, 3), p3 = Tau * Unit(hash, 4);
            var rim = new Vec3[RimPoints];
            for (int i = 0; i < RimPoints; i++)
            {
                double a = Tau * i / RimPoints;
                double wave = 1.0 + 0.2 * Math.Sin(2 * a + p1) + 0.14 * Math.Sin(3 * a + p2) + 0.1 * Math.Sin(5 * a + p3);
                double dt = Math.Cos(a) * along, ds = Math.Sin(a) * across, length = Math.Sqrt(dt * dt + ds * ds), wanted = length * wave, reach = 0.0;
                dt /= length;
                ds /= length;
                while (reach < wanted && !IsBlocked(t + dt * (reach + RimStep), s + ds * (reach + RimStep))) reach += RimStep;
                if (reach < MinRim) return; // Duvar dibinde ince şerit kalmasın.

                reach = Math.Min(reach, wanted);
                rim[i] = plan.At(t + dt * reach, s + ds * reach, 0);
            }

            waters.Add(KitWater.Puddle(plan.At(t, s, 0), rim));
        }

        private bool IsBlocked(double t, double s)
        {
            double width = KitPlanner.Meters(plan.Width);
            if (t < WallGap || t > KitPlanner.Meters(plan.Length) - WallGap || s < WallGap || s > width - WallGap) return true;

            foreach (KitPlanner.Frame f in plan.Frames)
            {
                if (Math.Abs(t - KitPlanner.Meters(f.T)) > KitPlanner.ColumnWidth * 0.5 + ColumnGap) continue;
                if (f.Left && s < KitPlanner.ColumnDepth + ColumnGap || f.Right && s > width - KitPlanner.ColumnDepth - ColumnGap) return true;
            }

            return false;
        }

        private void AddFilm()
        {
            double length = KitPlanner.Meters(plan.Length), width = KitPlanner.Meters(plan.Width);
            var sills = new List<Aabb>();
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                if (o.Wall >= 2) continue;
                sills.Add(Box(plan.AtWall(o.Wall, KitPlanner.Meters(o.Low), 0, 0), plan.AtWall(o.Wall, KitPlanner.Meters(o.High), 0, 0)));
            }

            sills.Add(Box(plan.At(0, 0, 0), plan.At(0, width, 0)));
            sills.Add(Box(plan.At(length, 0, 0), plan.At(length, width, 0)));
            waters.Add(KitWater.Film(Box(plan.At(0, 0, 0), plan.At(length, width, 0)), sills.ToArray()));
        }

        private const double Tau = Math.PI * 2.0;

        private static Aabb Box(Vec3 a, Vec3 b) => Aabb.Union(new Aabb(a, a), new Aabb(b, b));

        private static double Unit(ulong hash, int draw) => WorldHash.ToUnitDouble(SiteRandom.Draw(hash, draw));
    }
}
