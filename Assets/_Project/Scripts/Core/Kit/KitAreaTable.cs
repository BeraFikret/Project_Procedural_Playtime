using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Alan başına kit verisi. Satırı olmayan alan yıpranmamış, tavasız ve borusuzdur.</summary>
    public sealed class KitAreaTable
    {
        private readonly Dictionary<string, KitAreaRule> byArea = new Dictionary<string, KitAreaRule>();

        public KitAreaTable(IEnumerable<KitAreaRule> rules)
        {
            foreach (KitAreaRule rule in rules)
            {
                if (string.IsNullOrEmpty(rule.AreaId) || byArea.ContainsKey(rule.AreaId))
                {
                    throw new ArgumentException($"Kit alan tablosu: '{rule.AreaId}' boş ya da iki kez yazılmış.", nameof(rules));
                }

                byArea.Add(rule.AreaId, rule);
            }
        }

        public KitAreaRule Get(string areaId) =>
            areaId != null && byArea.TryGetValue(areaId, out KitAreaRule rule) ? rule : new KitAreaRule(areaId, 0, 0, 0);

        /// <summary>Başlangıç verisi.</summary>
        public static KitAreaTable Default { get; } = new KitAreaTable(new[]
        {
            new KitAreaRule(FacilityCatalog.HalkaAcik, 0, 0, 0),
            new KitAreaRule(FacilityCatalog.Personel, 10, 40, 30),
            new KitAreaRule(FacilityCatalog.Lojistik, 35, 80, 80),
            new KitAreaRule(FacilityCatalog.UstDuzey, 0, 15, 0),
            new KitAreaRule(FacilityCatalog.Gizli, 50, 80, 60),
            new KitAreaRule(FacilityCatalog.EskiTesis, 100, 90, 90),
        });
    }
}
