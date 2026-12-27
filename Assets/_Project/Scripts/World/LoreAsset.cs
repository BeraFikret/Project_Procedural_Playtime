using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Lore;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Tesis verisi Inspector'da düzenlenebilir (DESIGN.md bölüm 18): alanlar (AreaAsset, Prefabs/Alanlar/&lt;Alan&gt;/),
    /// sektör bağlantısı türleri, iniş kuralları ve kural satırları. Yeni asset başlangıç verisiyle (docs/LORE.md)
    /// dolar; alan listesi boşsa başlangıç alanları kullanılır. Kural, bağlantı türü ya da iniş kuralı eklemek için kod
    /// gerekmez: satır eklenir.
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectProceduralPlaytime/Lore Data", fileName = "LoreData")]
    public sealed class LoreAsset : ScriptableObject
    {
        [Tooltip("Alana uyan modülün ağırlığı gri odalara göre (binde; 3000 = x3).")]
        [SerializeField] private int moduleWeightPerMille = 3000;
        [Tooltip("Başlangıç sektörünün alanı.")]
        [SerializeField] private string startArea = FacilityCatalog.HalkaAcik;
        [Tooltip("Boşsa başlangıç alanları (docs/LORE.md).")]
        [SerializeField] private List<AreaAsset> areas = new List<AreaAsset>();
        [SerializeField] private List<LinkTypeData> linkTypes = new List<LinkTypeData>();
        [SerializeField] private List<LandingRuleData> landingRules = new List<LandingRuleData>();
        [SerializeField] private List<LoreRuleData> rules = new List<LoreRuleData>();

        public IReadOnlyList<AreaAsset> Areas => areas;

        private void Reset() => Fill(LoreCatalog.Default, FacilityCatalog.Default);

        /// <summary>Asset'i verilen kataloglarla doldurur (alan asset'leri ayrıca atanır: SetAreas).</summary>
        public void Fill(LoreCatalog catalog, FacilityCatalog facility)
        {
            moduleWeightPerMille = catalog.ModuleWeightPerMille;
            rules = new List<LoreRuleData>();
            foreach (LoreRule r in catalog.Rules) rules.Add(LoreRuleData.From(r));
            facility = facility ?? FacilityCatalog.Default;
            startArea = facility.StartAreaId;
            linkTypes = new List<LinkTypeData>();
            foreach (FacilityLinkType t in facility.LinkTypes) linkTypes.Add(LinkTypeData.From(t));
            landingRules = new List<LandingRuleData>();
            foreach (LandingRule l in facility.LandingRules) landingRules.Add(LandingRuleData.From(l));
        }

        public void SetAreas(IEnumerable<AreaAsset> list) => areas = new List<AreaAsset>(list);

        /// <summary>Tesis kataloğu; veri geçersizse false ve Türkçe hatalar.</summary>
        public bool TryBuildFacility(out FacilityCatalog catalog, out List<string> errors)
        {
            errors = new List<string>();
            catalog = null;
            try
            {
                var a = new List<FacilityArea>();
                foreach (AreaAsset asset in areas)
                {
                    if (asset != null) a.Add(asset.ToArea());
                }

                FacilityCatalog d = FacilityCatalog.Default;
                IEnumerable<FacilityArea> list = a.Count > 0 ? a : (IEnumerable<FacilityArea>)d.Areas;
                var l = new List<FacilityLinkType>();
                foreach (LinkTypeData t in linkTypes) l.Add(t.ToLinkType());
                var r = new List<LandingRule>();
                foreach (LandingRuleData x in landingRules) r.Add(x.ToRule());
                catalog = new FacilityCatalog(list, d.Sizes, l.Count > 0 ? l : (IEnumerable<FacilityLinkType>)d.LinkTypes,
                    r.Count > 0 ? r : (IEnumerable<LandingRule>)d.LandingRules, string.IsNullOrEmpty(startArea) ? d.StartAreaId : startArea);
                return true;
            }
            catch (ArgumentException exception)
            {
                errors.AddRange(exception.Message.Split('\n'));
                return false;
            }
        }

        /// <summary>Kural kataloğu (alan kimlikleri facility'ye göre denetlenir); veri geçersizse false ve Türkçe hatalar.</summary>
        public bool TryBuildCatalog(out LoreCatalog catalog, out List<string> errors, FacilityCatalog facility = null)
        {
            errors = new List<string>();
            catalog = null;
            try
            {
                var r = new List<LoreRule>();
                foreach (LoreRuleData d in rules) r.Add(d.ToRule());
                catalog = new LoreCatalog(r, moduleWeightPerMille, facility ?? FacilityCatalog.Default);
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
