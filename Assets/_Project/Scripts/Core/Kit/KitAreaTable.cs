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
            areaId != null && byArea.TryGetValue(areaId, out KitAreaRule rule) ? rule : new KitAreaRule(areaId, 0, 0, 0, PlainLight);

        private static readonly KitLighting PlainLight = new KitLighting(4000, 1f, 0.16f, 0, 0);

        /// <summary>Başlangıç verisi.</summary>
        public static KitAreaTable Default { get; } = new KitAreaTable(new[]
        {
            new KitAreaRule(FacilityCatalog.HalkaAcik, 0, 0, 0, new KitLighting(4000, 1f, 0.16f, 0, 0)),
            new KitAreaRule(FacilityCatalog.Personel, 10, 40, 30, new KitLighting(4000, 0.9f, 0.10f, 5, 3)),
            new KitAreaRule(FacilityCatalog.Lojistik, 35, 80, 80, new KitLighting(3500, 0.9f, 0.07f, 15, 6)),
            new KitAreaRule(FacilityCatalog.UstDuzey, 0, 15, 0, new KitLighting(3000, 1f, 0.14f, 0, 0)),
            new KitAreaRule(FacilityCatalog.Gizli, 50, 80, 60, new KitLighting(6000, 0.8f, 0.04f, 30, 8)),
            new KitAreaRule(FacilityCatalog.EskiTesis, 100, 90, 90, new KitLighting(3200, 0.7f, 0.015f, 70, 10)),
        });
    }
}
