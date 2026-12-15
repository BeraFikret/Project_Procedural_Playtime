using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// "Bu bölgede hangi hücreler var?" sorusunun cevabı. Saf fonksiyon olmalıdır: sonuç ve sırası
    /// yalnızca (worldSeed, bounds) değerine bağlıdır.
    /// </summary>
    public interface IStructureSource
    {
        /// <summary>Listeyi temizler ve bölgeye değen hücrelerle doldurur.</summary>
        void Query(int worldSeed, Aabb bounds, List<StructureCell> output);

        /// <summary>Portalın arkasındaki hücre; portal hiçbir yere açılmıyorsa false.</summary>
        bool TryGetLinkedCell(int worldSeed, StructureCell from, int portalIndex, out StructureCell linked);
    }
}
