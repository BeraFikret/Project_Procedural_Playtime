using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Lore;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Lore verisi (katmanlar, gruplar, departmanlar, kurallar) Inspector'da düzenlenebilir. Yeni asset başlangıç
    /// verisiyle (docs/LORE.md) dolar. Akış bunu Core'un düz verisine (LoreCatalog) çevirir; atanmamışsa başlangıç
    /// verisi kullanılır. Kural eklemek için kod gerekmez: satır eklenir.
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectProceduralPlaytime/Lore Data", fileName = "LoreData")]
    public sealed class LoreAsset : ScriptableObject
    {
        [SerializeField] private string spawnGroup = "yonetim";
        [SerializeField] private int spawnRadiusMeters = 128;
        [Tooltip("Bölgesine uyan modülün ağırlığı gri odalara göre (binde; 3000 = x3).")]
        [SerializeField] private int moduleWeightPerMille = 3000;
        [SerializeField] private List<LoreLayerData> layers = new List<LoreLayerData>();
        [SerializeField] private List<LoreGroupData> groups = new List<LoreGroupData>();
        [SerializeField] private List<LoreDepartmentData> departments = new List<LoreDepartmentData>();
        [SerializeField] private List<LoreRuleData> rules = new List<LoreRuleData>();

        private void Reset() => Fill(LoreCatalog.Default);

        /// <summary>Asset'i verilen katalogla doldurur (başlangıç verisi ya da testler).</summary>
        public void Fill(LoreCatalog catalog)
        {
            spawnGroup = catalog.SpawnGroupId;
            spawnRadiusMeters = catalog.SpawnRadiusMeters;
            moduleWeightPerMille = catalog.ModuleWeightPerMille;
            layers = new List<LoreLayerData>();
            foreach (LoreLayer l in catalog.Layers)
            {
                bool deep = l.DeepAccessFromMeters != int.MaxValue;
                layers.Add(new LoreLayerData
                {
                    id = l.Id, name = l.Name, topMeters = l.TopMeters, bottomMeters = l.BottomMeters, access = l.Access,
                    deepAccessFromMeters = deep ? l.DeepAccessFromMeters : 0, deepAccess = l.DeepAccess,
                    lightTop = (float)l.LightTop, lightBottom = (float)l.LightBottom,
                });
            }

            groups = new List<LoreGroupData>();
            foreach (LoreGroup g in catalog.Groups)
            {
                groups.Add(new LoreGroupData
                {
                    id = g.Id, name = g.Name, color = g.Color, weight = g.Weight, layers = g.Layers,
                    minDepthMeters = g.MinDepthMeters == int.MinValue ? 0 : g.MinDepthMeters,
                    maxDepthMeters = g.MaxDepthMeters == int.MaxValue ? 0 : g.MaxDepthMeters,
                });
            }

            departments = new List<LoreDepartmentData>();
            foreach (LoreDepartment d in catalog.Departments)
            {
                departments.Add(new LoreDepartmentData { id = d.Id, name = d.Name, group = d.GroupId, weight = d.Weight });
            }

            rules = new List<LoreRuleData>();
            foreach (LoreRule r in catalog.Rules) rules.Add(LoreRuleData.From(r));
        }

        /// <summary>Core kataloğu; veri geçersizse false ve Türkçe hatalar.</summary>
        public bool TryBuildCatalog(out LoreCatalog catalog, out List<string> errors)
        {
            errors = new List<string>();
            catalog = null;
            try
            {
                var l = new List<LoreLayer>();
                foreach (LoreLayerData d in layers)
                {
                    l.Add(new LoreLayer(d.id, d.name, d.topMeters, d.bottomMeters, d.access, d.lightTop, d.lightBottom,
                        d.deepAccessFromMeters > 0 ? d.deepAccessFromMeters : int.MaxValue, d.deepAccess));
                }

                var g = new List<LoreGroup>();
                foreach (LoreGroupData d in groups)
                {
                    g.Add(new LoreGroup(d.id, d.name, d.color, d.weight, d.layers,
                        d.minDepthMeters != 0 ? d.minDepthMeters : int.MinValue, d.maxDepthMeters != 0 ? d.maxDepthMeters : int.MaxValue));
                }

                var dep = new List<LoreDepartment>();
                foreach (LoreDepartmentData d in departments) dep.Add(new LoreDepartment(d.id, d.name, d.group, d.weight));

                var r = new List<LoreRule>();
                foreach (LoreRuleData d in rules) r.Add(d.ToRule());

                catalog = new LoreCatalog(l, g, dep, r, spawnGroup, spawnRadiusMeters, moduleWeightPerMille);
                return true;
            }
            catch (ArgumentException exception)
            {
                errors.AddRange(exception.Message.Split('\n'));
                return false;
            }
        }
    }
}
