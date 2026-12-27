using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Bir noktanın hangi hücrede olduğunu bulur. Tamponunu yeniden kullanır.</summary>
    public sealed class CellLocator
    {
        private const double PointSize = 1e-6;

        private readonly IStructureSource source;
        private readonly int worldSeed;
        private readonly List<StructureCell> candidates = new List<StructureCell>();

        public CellLocator(IStructureSource source, int worldSeed)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.worldSeed = worldSeed;
        }

        /// <summary>
        /// Önce iç çokgeni noktayı içeren, yoksa duvar kalınlığı içeren hücre; eşitlikte küçük Id.
        /// Boşlukta null döner.
        /// </summary>
        /// <param name="current">Son bilinen hücre. Nokta hâlâ onun içindeyse sorgu yapılmaz.</param>
        public StructureCell Find(Vec3 point, StructureCell current = null)
        {
            // Odaların içleri kesişmez; hâlâ içerideysek cevap aynı hücredir (güncel nesnesiyle).
            current = source.Current(worldSeed, current);
            if (current != null && current.ContainsInner(point)) return current;

            source.Query(worldSeed, new Aabb(point, point).Expanded(PointSize), candidates);
            StructureCell best = null;
            bool bestIsInner = false;
            for (int i = 0; i < candidates.Count; i++)
            {
                StructureCell cell = candidates[i];
                if (!cell.ContainsOuter(point)) continue;

                bool isInner = cell.ContainsInner(point);
                bool isBetter = best == null || (isInner == bestIsInner ? cell.Id < best.Id : isInner);
                if (!isBetter) continue;

                best = cell;
                bestIsInner = isInner;
            }

            return best;
        }
    }
}
