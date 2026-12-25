using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>
    /// Derinliğe göre seçilme ağırlığı: noktalar arasında tamsayı doğrusal ara değer, uçlarda en yakın noktanın
    /// değeri. Nokta yoksa her derinlikte 1. Yalnızca tamsayı aritmetik (yapısal karar).
    /// </summary>
    public sealed class ModuleDepthCurve
    {
        private readonly ModuleDepthPoint[] points;

        public static ModuleDepthCurve Constant { get; } = new ModuleDepthCurve(new ModuleDepthPoint[0]);

        public IReadOnlyList<ModuleDepthPoint> Points => points;

        public ModuleDepthCurve(IReadOnlyList<ModuleDepthPoint> points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));

            this.points = new ModuleDepthPoint[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i].Weight < 0) throw new ArgumentException($"Derinlik eğrisi: {i}. noktanın ağırlığı negatif.", nameof(points));
                if (i > 0 && points[i].DepthMeters <= points[i - 1].DepthMeters)
                {
                    throw new ArgumentException("Derinlik eğrisi: noktalar artan derinlik sırasında olmalı.", nameof(points));
                }

                this.points[i] = points[i];
            }
        }

        /// <param name="depthMeters">Spawn'ın altında metre (yukarısı negatif).</param>
        public int WeightAt(int depthMeters)
        {
            if (points.Length == 0) return 1;
            if (depthMeters <= points[0].DepthMeters) return points[0].Weight;

            for (int i = 1; i < points.Length; i++)
            {
                if (depthMeters > points[i].DepthMeters) continue;

                ModuleDepthPoint a = points[i - 1], b = points[i];
                long span = b.DepthMeters - a.DepthMeters;
                long t = depthMeters - a.DepthMeters;
                return (int)(a.Weight + (b.Weight - a.Weight) * t / span);
            }

            return points[points.Length - 1].Weight;
        }
    }
}
