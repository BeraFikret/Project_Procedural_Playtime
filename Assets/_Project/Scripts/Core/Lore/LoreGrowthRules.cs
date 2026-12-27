using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Lore kuralları (IGrowthRules): temel ağırlıklar eski tablodan (GrowthRuleTable) gelir, sonra katalogdaki her
    /// kural satırı şartları tutuyorsa uygulanır. Çarpanlar çarpılır; yasak hepsini ezer; "önce dene" hedefi sıranın
    /// başına alır; "not" yalnızca bilgidir. Bütün seçenekler yasaklanırsa en düşük öncelikli yasaktan başlayarak
    /// gevşetilir, liste hiç boş kalmaz.
    /// <para>
    /// Hazır modül yalnızca bölge etiketi (katman, grup ya da departman kimliği) kapının bölgesine uyuyorsa aday olur;
    /// ağırlığı satırın ağırlığı × ModuleWeightPerMille × derinlik eğrisi. Bölge etiketi olmayan modül büyümeye girmez.
    /// </para>
    /// Saf fonksiyondur (sorgunun alanlarından); son çağrının açıklaması Applied / Relaxed'dadır. Bellek ayırmaz
    /// (tamponlar ısınınca). Thread-safe değildir.
    /// </summary>
    public sealed class LoreGrowthRules : IGrowthRules
    {
        private readonly IGrowthRules baseRules;
        private readonly Dictionary<string, int> templateIndex = new Dictionary<string, int>();
        private readonly ModuleDefinition[] modules;
        private readonly IGrowthTemplate[] templates;

        // [kural][şablon]: kuralın hedefi bu şablon mu (kurulurken bir kez; kararda metin karşılaştırması yok).
        private readonly bool[][] targets;
        private readonly List<int> indexes = new List<int>();
        private readonly List<long> weights = new List<long>();
        private readonly List<int> forbidden = new List<int>();
        private readonly List<int> preferred = new List<int>();
        private readonly List<bool> excluded = new List<bool>();
        private readonly List<LoreRule> applied = new List<LoreRule>();
        private readonly List<LoreRule> relaxed = new List<LoreRule>();

        public LoreCatalog Lore { get; }

        /// <summary>Son çağrıda şartı tutan kurallar (öncelik sırasıyla; notlar dahil).</summary>
        public IReadOnlyList<LoreRule> Applied => applied;

        /// <summary>Son çağrıda her şey yasaklandığı için gevşetilen yasaklar.</summary>
        public IReadOnlyList<LoreRule> Relaxed => relaxed;

        public LoreGrowthRules(IGrowthRules baseRules, GrowthCatalog catalog, LoreCatalog lore)
        {
            this.baseRules = baseRules ?? throw new ArgumentNullException(nameof(baseRules));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            Lore = lore ?? throw new ArgumentNullException(nameof(lore));
            templates = new IGrowthTemplate[catalog.Templates.Count];
            modules = new ModuleDefinition[templates.Length];
            for (int t = 0; t < templates.Length; t++)
            {
                templates[t] = catalog.Templates[t];
                templateIndex[templates[t].Id] = t;
                modules[t] = ModuleOf(templates[t]);
            }

            targets = new bool[lore.Rules.Count][];
            for (int r = 0; r < targets.Length; r++)
            {
                targets[r] = new bool[templates.Length];
                for (int t = 0; t < templates.Length; t++) targets[r][t] = LoreCondition.MatchesAny(lore.Rules[r].Targets, templates[t]);
            }
        }

        /// <summary>Şablon hazır modülse tanımı; değilse null.</summary>
        public static ModuleDefinition ModuleOf(IGrowthTemplate template) =>
            template.Tag == GrowthTemplates.ModuleTag && template.GetVersion(0) is ModuleGrowthShape shape ? shape.Module : null;

        /// <summary>Modülün bölge etiketi var mı (yoksa büyümeye girmez)?</summary>
        public static bool HasRegionTag(ModuleDefinition module, LoreCatalog lore)
        {
            foreach (string tag in module.Tags)
            {
                if (lore.IsRegionId(tag)) return true;
            }

            return false;
        }

        /// <summary>Modülün bölge etiketlerinden biri bu bölgede mi?</summary>
        public static bool FitsRegion(ModuleDefinition module, in RegionLabel region, LoreCatalog lore)
        {
            foreach (string tag in module.Tags)
            {
                if (lore.IsRegionId(tag) && region.Has(tag)) return true;
            }

            return false;
        }

        public void GetWeights(in GrowthQuery query, List<GrowthWeight> output)
        {
            baseRules.GetWeights(query, output);
            applied.Clear();
            relaxed.Clear();
            weights.Clear();
            forbidden.Clear();
            preferred.Clear();
            excluded.Clear();
            indexes.Clear();
            for (int i = 0; i < output.Count; i++) AddScratch(query, output[i].TemplateId, output[i].Weight);

            for (int r = 0; r < Lore.Rules.Count; r++)
            {
                LoreRule rule = Lore.Rules[r];
                if (!rule.Condition.Matches(query)) continue;

                applied.Add(rule);
                if (rule.Effect == LoreEffect.Note) continue;
                if (rule.Effect == LoreEffect.PreferFirst) AddMissingTargets(query, r, output);

                for (int i = 0; i < output.Count; i++)
                {
                    int t = indexes[i];
                    if (excluded[i] || t < 0 || !targets[r][t] || !rule.Condition.AppliesToTarget(query, templates[t])) continue;

                    switch (rule.Effect)
                    {
                        case LoreEffect.Multiply:
                            weights[i] = weights[i] * rule.FactorPerMille / LoreRule.PerMille;
                            break;
                        case LoreEffect.Forbid:
                            forbidden[i] = Math.Max(forbidden[i], rule.Priority);
                            break;
                        case LoreEffect.PreferFirst:
                            preferred[i] = Math.Max(preferred[i], Math.Max(1, rule.Priority + 1));
                            break;
                    }
                }
            }

            int threshold = Relax();
            for (int i = 0; i < output.Count; i++)
            {
                bool allowed = !excluded[i] && forbidden[i] <= threshold;
                int w = allowed ? (int)Math.Min(weights[i], int.MaxValue) : 0;
                output[i] = new GrowthWeight(output[i].TemplateId, w, allowed ? preferred[i] : 0);
            }
        }

        // Seçilebilir bir şey kalmadıysa yasakları en düşük öncelikliden başlayarak kaldırır; izin eşiğini döndürür
        // (yasak önceliği eşiğe eşit ya da küçükse serbest). Yasak yoksa int.MinValue.
        private int Relax()
        {
            const int None = int.MinValue;
            int lowest = int.MaxValue;
            bool any = false;
            for (int i = 0; i < weights.Count; i++)
            {
                if (excluded[i] || (weights[i] <= 0 && preferred[i] == 0)) continue;
                if (forbidden[i] == None) return None;

                any = true;
                lowest = Math.Min(lowest, forbidden[i]);
            }

            if (!any) return None;

            foreach (LoreRule rule in applied)
            {
                if (rule.Effect == LoreEffect.Forbid && rule.Priority <= lowest) relaxed.Add(rule);
            }

            return lowest;
        }

        private void AddScratch(in GrowthQuery query, string id, int baseWeight)
        {
            long w = (long)baseWeight * LoreRule.PerMille;
            bool isExcluded = false;
            int t = templateIndex.TryGetValue(id, out int found) ? found : -1;
            indexes.Add(t);
            ModuleDefinition module = t >= 0 ? modules[t] : null;
            if (module != null)
            {
                if (!FitsRegion(module, query.Region, Lore)) isExcluded = true;
                else w = w * Lore.ModuleWeightPerMille / LoreRule.PerMille * module.DepthCurve.WeightAt(query.DepthMeters);
            }

            weights.Add(isExcluded ? 0 : w);
            forbidden.Add(int.MinValue);
            preferred.Add(0);
            excluded.Add(isExcluded);
        }

        // "Önce dene" hedefi temel listede yoksa (ağırlığı 0) eklenir; yalnızca önce denenmek için.
        private void AddMissingTargets(in GrowthQuery query, int rule, List<GrowthWeight> output)
        {
            for (int t = 0; t < templates.Length; t++)
            {
                if (!targets[rule][t] || indexes.Contains(t)) continue;

                output.Add(new GrowthWeight(templates[t].Id, 0));
                AddScratch(query, templates[t].Id, 0);
            }
        }
    }
}
