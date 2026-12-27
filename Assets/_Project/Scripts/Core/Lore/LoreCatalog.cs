using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Kural verisi (düz veri; Unity tarafında LoreAsset'ten kurulur): kural satırları ve hazır modüllerin ağırlığı.
    /// LoreGrowthRules yalnızca bunu okur. Kurulurken denetlenir; hatalar Türkçe. Değişmez. Alanlar FacilityCatalog'dadır;
    /// hikâye ve gerekçeler docs/LORE.md'de.
    /// </summary>
    public sealed class LoreCatalog
    {
        private readonly LoreRule[] rules;

        /// <summary>Kurallar, öncelik sırasıyla (büyükten küçüğe; eşitse verildiği sıra).</summary>
        public IReadOnlyList<LoreRule> Rules => rules;

        /// <summary>Uyan modülün ağırlığı, gri şablonun satırına göre bu kadar (binde; 3000 = x3).</summary>
        public int ModuleWeightPerMille { get; }

        /// <param name="areas">Verilirse kuralların alan kimlikleri onunla denetlenir.</param>
        public LoreCatalog(IEnumerable<LoreRule> rules, int moduleWeightPerMille = 3000, Facility.FacilityCatalog areas = null)
        {
            var ruleList = new List<LoreRule>(rules ?? new LoreRule[0]);
            var errors = new List<string>();
            var ids = new HashSet<string>();
            for (int i = 0; i < ruleList.Count; i++)
            {
                LoreRule rule = ruleList[i];
                if (rule == null)
                {
                    errors.Add($"Lore: {i}. kural boş.");
                    continue;
                }

                if (!ids.Add(rule.Id)) errors.Add($"Lore: kural kimliği tekrar ediyor: {rule.Id}");
                if (areas == null) continue;

                foreach (string area in rule.Condition.Areas)
                {
                    if (areas.Area(area) == null) errors.Add($"Lore: {rule.Id} kuralında bilinmeyen alan: {area}");
                }

                foreach (string area in rule.Condition.ParentAreas)
                {
                    if (areas.Area(area) == null) errors.Add($"Lore: {rule.Id} kuralında bilinmeyen alan: {area}");
                }
            }

            if (moduleWeightPerMille < 0) errors.Add("Lore: modül ağırlığı negatif olamaz.");
            if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors));

            // Öncelik sırası (kararlı): büyük öncelik önce, eşitse verildiği sıra.
            var order = new List<int>();
            for (int i = 0; i < ruleList.Count; i++) order.Add(i);
            order.Sort((a, b) => ruleList[a].Priority != ruleList[b].Priority ? ruleList[b].Priority.CompareTo(ruleList[a].Priority) : a.CompareTo(b));
            this.rules = new LoreRule[order.Count];
            for (int i = 0; i < order.Count; i++) this.rules[i] = ruleList[order[i]];
            ModuleWeightPerMille = moduleWeightPerMille;
        }

        /// <summary>Aynı modül ağırlığıyla başka kural listesi (alanlar denetlenmez).</summary>
        public LoreCatalog WithRules(IEnumerable<LoreRule> list) => new LoreCatalog(list, ModuleWeightPerMille);

        public static bool TryCreate(IEnumerable<LoreRule> rules, int moduleWeightPerMille, Facility.FacilityCatalog areas,
            out LoreCatalog catalog, out List<string> errors)
        {
            try
            {
                catalog = new LoreCatalog(rules, moduleWeightPerMille, areas);
                errors = new List<string>();
                return true;
            }
            catch (ArgumentException exception)
            {
                catalog = null;
                errors = new List<string>(exception.Message.Split('\n'));
                return false;
            }
        }

        /// <summary>Başlangıç kuralları (docs/LORE.md, "Kurallar ve gerekçeleri").</summary>
        public static List<LoreRule> DefaultRules()
        {
            string corridors = GrowthRule.TagPrefix + GrowthTemplates.CorridorTag;
            string junctions = GrowthRule.TagPrefix + GrowthTemplates.JunctionTag;
            string modules = GrowthRule.TagPrefix + GrowthTemplates.ModuleTag;
            return new List<LoreRule>
            {
                new LoreRule("2-kontrollu", new LoreCondition { AccessIncreases = true }, LoreEffect.Note, null,
                    "Erişim artıyor: yalnızca belli personel girer, başta kontrol noktası.", mark: "kontrol noktası"),
                new LoreRule("3-ritim", new LoreCondition { PathStreak = new[] { corridors, junctions }, StreakLength = 3 }, LoreEffect.Forbid,
                    new[] { corridors, junctions }, "Ritim: art arda üç geçitten sonra bir yere varılmalı.", priority: 20),
                new LoreRule("4-buyuk-alan", new LoreCondition { PathAny = new[] { GrowthTemplates.LargeRoom }, PathWindow = 4 },
                    LoreEffect.Forbid, new[] { GrowthTemplates.LargeRoom }, "Büyük alan özel hissettirsin.", priority: 30),
                new LoreRule("5-ofis", new LoreCondition { Areas = new[] { Facility.FacilityCatalog.HalkaAcik, Facility.FacilityCatalog.Personel },
                        Roles = new[] { "R" } }, LoreEffect.Multiply,
                    new[] { Facility.FacilityTemplates.Room }, "Halka açık fabrika ve personel: küçük ofis odaları.", 3000),
                new LoreRule("6-deney", new LoreCondition { Areas = new[] { Facility.FacilityCatalog.Gizli }, Roles = new[] { "R", "T" } },
                    LoreEffect.Multiply, new[] { modules }, "Gizli bölüm (laboratuvar, yetimhane): odalar hazır düzende kurulur.", 2000),
                new LoreRule("7-eski", new LoreCondition { Areas = new[] { Facility.FacilityCatalog.EskiTesis } }, LoreEffect.Multiply,
                    new[] { modules }, "Eski Tesis: üstü örtülmüş; odaların çoğu boş ve gri.", 300),
                new LoreRule("8-tekrar", new LoreCondition
                    {
                        PathAny = new[] { modules }, PathWindow = 3, TargetInPathWindow = 3,
                    }, LoreEffect.Multiply,
                    new[] { modules }, "Tekrar hissini önlemek.", 100),
                new LoreRule("9-gizli", new LoreCondition { Areas = new[] { Facility.FacilityCatalog.Gizli } }, LoreEffect.Note, null,
                    "Gizli bölüm: kayıtlarda yok.", mark: "gizli"),
            };
        }

        public static LoreCatalog Default { get; } = new LoreCatalog(DefaultRules(), 3000, Facility.FacilityCatalog.Default);
    }
}
