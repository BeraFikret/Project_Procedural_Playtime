using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Lore;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Tesis verisi Inspector'da düzenlenebilir (DESIGN.md bölüm 18): alanlar (AreaAsset, Prefabs/Alanlar/&lt;Alan&gt;/),
    /// sektör bağlantısı türleri, sektör içi iniş kuralları, çevre kuralları, taşıyıcı ayak kuralı, büyümenin sayıları ve
    /// kural satırları. Yeni
    /// asset başlangıç verisiyle (docs/LORE.md) dolar; alan listesi boşsa başlangıç alanları kullanılır. Kural, bağlantı
    /// türü ya da iniş kuralı eklemek için kod gerekmez: satır eklenir.
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectProceduralPlaytime/Lore Data", fileName = "LoreData")]
    public sealed class LoreAsset : ScriptableObject
    {
        /// <summary>Verinin biçimi: daha eski asset'i alan menüsü başlangıç verisiyle yeniler.</summary>
        public const int CurrentVersion = 5;

        [Tooltip("Alana uyan modülün ağırlığı gri odalara göre (binde; 3000 = x3).")]
        [SerializeField] private int moduleWeightPerMille = 3000;
        [Tooltip("Başlangıç sektörünün alanı.")]
        [SerializeField] private string startArea = FacilityCatalog.HalkaAcik;
        [Tooltip("Boşsa başlangıç alanları (docs/LORE.md).")]
        [SerializeField] private List<AreaAsset> areas = new List<AreaAsset>();
        [SerializeField] private List<LinkTypeData> linkTypes = new List<LinkTypeData>();
        [SerializeField] private List<LandingRuleData> landingRules = new List<LandingRuleData>();
        [Tooltip("Çevre kuralları: sektör bağlantısı açılınca okunan çevreye göre (docs/LORE.md, \"Çevreye bakma\").")]
        [SerializeField] private List<ContextRuleData> contextRules = new List<ContextRuleData>();
        [Tooltip("Taşıyıcı ayağın kuralı (DESIGN.md bölüm 19). Kimliği boşsa başlangıç kuralı; alan listesi boşsa ayak yok.")]
        [SerializeField] private SupportRuleData supportRule = new SupportRuleData();
        [Header("Büyümenin sayıları")]
        [Tooltip("Çevre penceresi: yatay yarı genişlik (m).")]
        [SerializeField] private int contextHorizontalMeters = 100;
        [Tooltip("Çevre penceresi: dikey yarı yükseklik (m).")]
        [SerializeField] private int contextVerticalMeters = 48;
        [Tooltip("Geri bağlanmanın erişimi (m).")]
        [SerializeField] private int reconnectMeters = 120;
        [Tooltip("Geri bağlanmada en çok kat farkı (koridor + merdiven + koridor).")]
        [SerializeField] private int reconnectMaxFloors = 4;
        [Tooltip("Odanın ikinci kapısının bağlanabileceği kapıya erişim (m).")]
        [SerializeField] private int roomReachMeters = 40;
        [Tooltip("Merdivenin/şaftın ara katındaki sahanlığın bağlantı kapısı olma olasılığı (binde).")]
        [SerializeField] private int landingDoorPerMille = 400;
        [Tooltip("Tabloda \"yan\" olan alan değişiminin yatay koridorla olma olasılığı (binde).")]
        [SerializeField] private int areaChangeSidePerMille = 300;
        [Tooltip("Bağlanacak kapı yoksa odanın ikinci kapısının destek odası olma olasılığı (binde); kalanı yeni yan koridor.")]
        [SerializeField] private int roomLinkPerMille = 500;
        [Header("Bina kuralları (DESIGN.md bölüm 18)")]
        [Tooltip("Merdiven ve şaft kapısının arkasındaki kat koridorunun boyu (m).")]
        [SerializeField] private int floorCorridorMinMeters = 16;
        [SerializeField] private int floorCorridorMaxMeters = 32;
        [Tooltip("Kat koridorunun yanındaki en az oda yuvası.")]
        [SerializeField] private int floorCorridorSlots = 3;
        [Tooltip("Ucu boş koridorun en uzun boyu (m).")]
        [SerializeField] private int deadEndMeters = 15;
        [Tooltip("Bu kadar ve daha çok odalı sektörün en az iki çıkışı olur; ana koridoru mümkünse halkaya kapanır.")]
        [SerializeField] private int twoExitRooms = 7;
        [SerializeField, HideInInspector] private int dataVersion;
        [SerializeField] private List<LoreRuleData> rules = new List<LoreRuleData>();

        public IReadOnlyList<AreaAsset> Areas => areas;
        public int DataVersion => dataVersion;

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
            contextRules = new List<ContextRuleData>();
            foreach (FacilityContextRule c in facility.ContextRules) contextRules.Add(ContextRuleData.From(c));
            supportRule = SupportRuleData.From(facility.Support);
            FacilityTuning n = facility.Tuning;
            contextHorizontalMeters = n.ContextHorizontalMeters;
            contextVerticalMeters = n.ContextVerticalMeters;
            reconnectMeters = n.ReconnectMeters;
            reconnectMaxFloors = n.ReconnectMaxFloors;
            roomReachMeters = n.RoomReachMeters;
            landingDoorPerMille = n.LandingDoorPerMille;
            areaChangeSidePerMille = n.AreaChangeSidePerMille;
            roomLinkPerMille = n.RoomLinkPerMille;
            FacilityBuildingRules g = facility.Building;
            floorCorridorMinMeters = g.FloorCorridorMinMeters;
            floorCorridorMaxMeters = g.FloorCorridorMaxMeters;
            floorCorridorSlots = g.FloorCorridorSlots;
            deadEndMeters = g.DeadEndMeters;
            twoExitRooms = g.TwoExitRooms;
            dataVersion = CurrentVersion;
        }

        /// <summary>
        /// Biçim 3 → 4: bina kuralları; 4 → 5: çıkmaz olasılıkları. Yalnızca değişen başlangıç satırları (bağlantı koridoru, çıkmaz kuralları)
        /// yenilenir; elle yapılan öbür değişiklikler kalır. Daha eski biçimde false (Fill gerekir).
        /// </summary>
        public bool TryUpgrade()
        {
            if (dataVersion != 3 && dataVersion != 4) return false;

            foreach (FacilityLinkType t in FacilityCatalog.Default.LinkTypes)
            {
                int i = linkTypes.FindIndex(l => l.id == t.Id);
                if (i >= 0 && t.Id == "koridor") linkTypes[i] = LinkTypeData.From(t);
            }

            foreach (FacilityContextRule c in FacilityCatalog.Default.ContextRules)
            {
                int i = contextRules.FindIndex(r => r.id == c.Id);
                if (i >= 0 && c.Kind == FacilityContextRuleKind.DeadEnd) contextRules[i] = ContextRuleData.From(c);
            }

            dataVersion = CurrentVersion;
            return true;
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

                // Eski asset'te büyük galeri satırı yoksa başlangıç satırı eklenir (ayağın kapıları galeriye açılır).
                if (l.Count > 0 && d.GalleryType != null && !l.Exists(t => t.IsGallery)) l.Add(d.GalleryType);
                FacilitySupportRule support = supportRule != null && !string.IsNullOrEmpty(supportRule.id) ? supportRule.ToRule() : null;
                var r = new List<LandingRule>();
                foreach (LandingRuleData x in landingRules) r.Add(x.ToRule());
                var c = new List<FacilityContextRule>();
                foreach (ContextRuleData x in contextRules) c.Add(x.ToRule());
                var tuning = new FacilityTuning(contextHorizontalMeters, contextVerticalMeters, reconnectMeters, reconnectMaxFloors, roomReachMeters,
                    landingDoorPerMille, areaChangeSidePerMille, roomLinkPerMille);
                var building = new FacilityBuildingRules(floorCorridorMinMeters, floorCorridorMaxMeters, floorCorridorSlots, deadEndMeters, twoExitRooms);
                catalog = new FacilityCatalog(list, d.Sizes, l.Count > 0 ? l : (IEnumerable<FacilityLinkType>)d.LinkTypes,
                    r.Count > 0 ? r : (IEnumerable<LandingRule>)d.LandingRules, string.IsNullOrEmpty(startArea) ? d.StartAreaId : startArea,
                    c.Count > 0 ? c : (IEnumerable<FacilityContextRule>)d.ContextRules, tuning, support, building);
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
