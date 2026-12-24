using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Hücrenin içini dolduran, istendikçe üretilen katılar (şaft içi köprüler, merdivenler, kule). Yalnızca
    /// istenen yüksekliğin bantları üretilir; sonuç (seed, hücre, bant)'ın saf fonksiyonudur.
    /// </summary>
    public interface ICellInterior
    {
        /// <summary>output'a (temizlemeden) bölgeye değebilecek katıları ekler; ısınınca bellek ayırmaz.</summary>
        void AddSolids(Aabb region, List<ConvexSolid> output);
    }
}
