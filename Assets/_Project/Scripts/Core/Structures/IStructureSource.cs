using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// "Bu bölgede hangi odalar var?" sorusunun cevabı. Saf fonksiyon olmalıdır: sonuç ve sırası
    /// yalnızca (worldSeed, bounds) değerine bağlıdır.
    /// </summary>
    public interface IStructureSource
    {
        /// <summary>Listeyi temizler ve bölgeye değen odalarla doldurur.</summary>
        void Query(int worldSeed, Aabb bounds, List<PrismRoom> output);
    }
}
