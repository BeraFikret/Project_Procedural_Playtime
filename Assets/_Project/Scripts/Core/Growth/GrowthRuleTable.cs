using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Veriden kurallar: satırlar sırayla denenir, eşleşen her satırın ağırlığı hedefine eklenir. Hedef bir şablon
    /// kimliği ya da "tag:etiket"tir; etiket, kataloğun o etiketli şablonlarına açılır. Değişmez.
    /// </summary>
    public sealed class GrowthRuleTable : IGrowthRules
    {
        private readonly GrowthRule[] rules;
        private readonly GrowthCatalog catalog;

        public IReadOnlyList<GrowthRule> Rules => rules;

        /// <param name="catalog">"tag:" hedeflerini açmak için.</param>
        public GrowthRuleTable(IEnumerable<GrowthRule> rules, GrowthCatalog catalog)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.rules = new List<GrowthRule>(rules).ToArray();
            foreach (GrowthRule rule in this.rules)
            {
                if (rule == null) throw new ArgumentException("Kural listesinde boş satır var.", nameof(rules));
                if (rule.Weight < 0) throw new ArgumentException($"Kuralın ağırlığı negatif: {rule}", nameof(rules));
            }
        }

        public void GetWeights(in GrowthQuery query, List<GrowthWeight> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            foreach (GrowthRule rule in rules)
            {
                if (rule.Weight == 0 || !rule.Matches(query)) continue;

                if (!rule.Target.StartsWith(GrowthRule.TagPrefix, StringComparison.Ordinal))
                {
                    Add(output, rule.Target, rule.Weight);
                    continue;
                }

                string tag = rule.Target.Substring(GrowthRule.TagPrefix.Length);
                foreach (IGrowthTemplate template in catalog.Templates)
                {
                    if (template.Tag == tag) Add(output, template.Id, rule.Weight);
                }
            }
        }

        private static void Add(List<GrowthWeight> output, string id, int weight)
        {
            for (int i = 0; i < output.Count; i++)
            {
                if (output[i].TemplateId != id) continue;

                output[i] = new GrowthWeight(id, output[i].Weight + weight);
                return;
            }

            output.Add(new GrowthWeight(id, weight));
        }

        /// <summary>
        /// Başlangıç tablosu: iskeletten çoğunlukla koridor; koridordan oda ve kavşak; odalardan koridor. Büyük oda
        /// 60 m'nin altında, merdiven boşluğu 20 m'nin altında. Hazır modüller ("module" etiketi) her yerde.
        /// </summary>
        public static GrowthRuleTable CreateDefault(GrowthCatalog catalog)
        {
            const string Any = GrowthRule.Any;
            var rules = new List<GrowthRule>
            {
                // İskelet: şaft, trunk, spawn.
                new GrowthRule("shaft", Any, GrowthTemplates.Corridor, 6),
                new GrowthRule("shaft", Any, GrowthTemplates.Corner, 2),
                new GrowthRule("shaft", Any, GrowthTemplates.Junction, 2),
                new GrowthRule("shaft", Any, GrowthTemplates.SmallRoom, 2),
                new GrowthRule("shaft", Any, GrowthTemplates.MediumRoom, 1),
                new GrowthRule("trunk", Any, GrowthTemplates.Corridor, 5),
                new GrowthRule("trunk", Any, GrowthTemplates.Corner, 2),
                new GrowthRule("trunk", Any, GrowthTemplates.Junction, 2),
                new GrowthRule("trunk", Any, GrowthTemplates.SmallRoom, 2),
                new GrowthRule("trunk", Any, GrowthTemplates.MediumRoom, 2),
                new GrowthRule("trunk", Any, GrowthTemplates.Stairwell, 1, 20),
                new GrowthRule("spawn", Any, GrowthTemplates.Corridor, 4),
                new GrowthRule("spawn", Any, GrowthTemplates.SmallRoom, 2),

                // Parçalar.
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.Corridor, 3),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.Corner, 3),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.Junction, 3),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.SmallRoom, 3),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.MediumRoom, 2),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.LargeRoom, 1, 60),
                new GrowthRule(GrowthTemplates.CorridorTag, Any, GrowthTemplates.Stairwell, 2, 20),
                new GrowthRule(GrowthTemplates.JunctionTag, Any, GrowthTemplates.Corridor, 4),
                new GrowthRule(GrowthTemplates.JunctionTag, Any, GrowthTemplates.Corner, 1),
                new GrowthRule(GrowthTemplates.JunctionTag, Any, GrowthTemplates.SmallRoom, 3),
                new GrowthRule(GrowthTemplates.JunctionTag, Any, GrowthTemplates.MediumRoom, 2),
                new GrowthRule(GrowthTemplates.JunctionTag, Any, GrowthTemplates.Stairwell, 1, 20),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.Corridor, 5),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.Corner, 2),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.Junction, 2),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.SmallRoom, 1),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.MediumRoom, 1),
                new GrowthRule(GrowthTemplates.RoomTag, Any, GrowthTemplates.LargeRoom, 1, 60),
                new GrowthRule(GrowthTemplates.StairwellTag, Any, GrowthTemplates.Corridor, 5),
                new GrowthRule(GrowthTemplates.StairwellTag, Any, GrowthTemplates.Corner, 2),
                new GrowthRule(GrowthTemplates.StairwellTag, Any, GrowthTemplates.SmallRoom, 2),

                // Hazır modüller (prefab + bake + kütüphane).
                new GrowthRule(Any, Any, GrowthRule.TagPrefix + GrowthTemplates.ModuleTag, 2),
            };
            return new GrowthRuleTable(rules, catalog);
        }
    }
}
