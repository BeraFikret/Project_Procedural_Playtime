using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyüme kuralları: derinlik, ebeveynin etiketi ve soket türünden şablon ağırlıkları. Saf fonksiyon olmalıdır.
    /// Lore kuralları bunu uygulayan yeni bir sınıfla gelir; motor değişmez.
    /// </summary>
    public interface IGrowthRules
    {
        /// <summary>Listeyi temizler ve ağırlıklarla doldurur (sıra kararın parçasıdır).</summary>
        void GetWeights(in GrowthQuery query, List<GrowthWeight> output);
    }
}
