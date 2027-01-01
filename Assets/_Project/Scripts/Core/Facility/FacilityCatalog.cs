using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Interiors;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesis yerleşiminin verisi: alanlar (yönlü komşuluk, yasak komşular, alt bölümler), sektör boyları, bağlantı
    /// türleri, sektör içi iniş kuralları, çevre kuralları, taşıyıcı ayak kuralı, sayılar ve başlangıç alanı. Kurulurken denetlenir; hatalar
    /// Türkçedir. Kodda alan adıyla karar yoktur, her şey burada. Değişmez. Başlangıç verisi docs/LORE.md'deki
    /// tablolardır (komşuluk ve yasaklar docs/hedef/referans_uretici.py'den).
    /// </summary>
    public sealed class FacilityCatalog
    {
        /// <summary>Kat başına en çok oda.</summary>
        public const int MaxRoomsPerFloor = 12;

        private readonly FacilityArea[] areas;
        private readonly FacilitySizeClass[] sizes;
        private readonly FacilityLinkType[] links;
        private readonly LandingRule[] landings;
        private readonly FacilityContextRule[] contextRules;
        private readonly Dictionary<string, int> areaIndex = new Dictionary<string, int>();

        public IReadOnlyList<FacilityArea> Areas => areas;
        public IReadOnlyList<FacilitySizeClass> Sizes => sizes;
        public IReadOnlyList<FacilityLinkType> LinkTypes => links;
        public IReadOnlyList<LandingRule> LandingRules => landings;
        public IReadOnlyList<FacilityContextRule> ContextRules => contextRules;
        public FacilityTuning Tuning { get; }

        /// <summary>Gerçek bina kurallarının sayıları (kat koridoru, çıkmaz, iki çıkış).</summary>
        public FacilityBuildingRules Building { get; }

        /// <summary>Taşıyıcı ayağın kuralı (DESIGN.md bölüm 19); alanı boşsa ayak gelmez.</summary>
        public FacilitySupportRule Support { get; }

        /// <summary>Taşıyıcı ayağın galerisinin türü (ilk Gallery türü); yoksa null.</summary>
        public FacilityLinkType GalleryType { get; }

        /// <summary>Spawn sektörünün alanı.</summary>
        public string StartAreaId { get; }

        public FacilityCatalog(IEnumerable<FacilityArea> areas, IEnumerable<FacilitySizeClass> sizes, IEnumerable<FacilityLinkType> links,
            IEnumerable<LandingRule> landings, string startAreaId, IEnumerable<FacilityContextRule> contextRules = null,
            FacilityTuning tuning = null, FacilitySupportRule support = null,
            FacilityBuildingRules building = null)
        {
            this.areas = new List<FacilityArea>(areas ?? new FacilityArea[0]).ToArray();
            this.sizes = new List<FacilitySizeClass>(sizes ?? new FacilitySizeClass[0]).ToArray();
            this.links = new List<FacilityLinkType>(links ?? new FacilityLinkType[0]).ToArray();
            this.landings = new List<LandingRule>(landings ?? new LandingRule[0]).ToArray();
            this.contextRules = new List<FacilityContextRule>(contextRules ?? DefaultContextRules()).ToArray();
            Tuning = tuning ?? FacilityTuning.Default;
            Support = support ?? FacilitySupportRule.Default;
            Building = building ?? FacilityBuildingRules.Default;
            foreach (FacilityLinkType link in this.links)
            {
                if (link != null && link.IsGallery && link.Weight > 0)
                {
                    GalleryType = link;
                    break;
                }
            }

            StartAreaId = startAreaId ?? string.Empty;
            for (int i = 0; i < this.areas.Length; i++)
            {
                if (this.areas[i] != null && !areaIndex.ContainsKey(this.areas[i].Id)) areaIndex.Add(this.areas[i].Id, i);
            }

            List<string> errors = Validate();
            if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors));
        }

        /// <summary>Kurmayı dener; hata varsa false ve Türkçe hatalar.</summary>
        public static bool TryCreate(IEnumerable<FacilityArea> areas, IEnumerable<FacilitySizeClass> sizes, IEnumerable<FacilityLinkType> links,
            IEnumerable<LandingRule> landings, string startAreaId, out FacilityCatalog catalog, out List<string> errors,
            IEnumerable<FacilityContextRule> contextRules = null, FacilityTuning tuning = null, FacilitySupportRule support = null,
            FacilityBuildingRules building = null)
        {
            try
            {
                catalog = new FacilityCatalog(areas, sizes, links, landings, startAreaId, contextRules, tuning, support, building);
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

        public int IndexOf(string areaId) => areaId != null && areaIndex.TryGetValue(areaId, out int i) ? i : -1;

        public FacilityArea Area(string areaId)
        {
            int i = IndexOf(areaId);
            return i >= 0 ? areas[i] : null;
        }

        /// <summary>Sektör içi iniş türü: satırlar sırayla, ilk tutan; hiçbiri tutmazsa iniş yok.</summary>
        public LandingKind LandingFor(string areaId, int rooms, int floor, out LandingRule rule)
        {
            foreach (LandingRule row in landings)
            {
                if (!row.Matches(areaId, rooms, floor)) continue;

                rule = row;
                return row.Kind;
            }

            rule = null;
            return LandingKind.None;
        }

        /// <summary>
        /// from'dan to'ya bu yönde geçiş komşuluk tablosunda var mı? "Yan" satırı merdivenle de gerçekleşebilir; aşağı ve
        /// yukarı satırları yalnızca o yönde. Geçiş iki yönde de yürünür: to'nun satırı ters yönde de sayılır.
        /// </summary>
        public bool IsTransition(string from, string to, FacilityDirection actual)
        {
            FacilityArea a = Area(from), b = Area(to);
            if (a == null || b == null) return false;

            foreach (FacilityAreaLink link in a.Neighbours)
            {
                if (link.AreaId == to && link.Weight > 0 && (link.Direction == actual || link.Direction == FacilityDirection.Side)) return true;
            }

            FacilityDirection back = Reverse(actual);
            foreach (FacilityAreaLink link in b.Neighbours)
            {
                if (link.AreaId == from && link.Weight > 0 && (link.Direction == back || link.Direction == FacilityDirection.Side)) return true;
            }

            return false;
        }

        /// <summary>İki alan yan yana gelemez mi (birinin yasak listesinde öbürü var)?</summary>
        public bool AreForbidden(string a, string b)
        {
            FacilityArea x = Area(a), y = Area(b);
            return x != null && y != null && (x.Forbids(b) || y.Forbids(a));
        }

        public static FacilityDirection Reverse(FacilityDirection d) =>
            d == FacilityDirection.Down ? FacilityDirection.Up : d == FacilityDirection.Up ? FacilityDirection.Down : FacilityDirection.Side;

        private List<string> Validate()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            if (areas.Length == 0) errors.Add("Tesis verisi: hiç alan yok.");
            foreach (FacilityArea area in areas)
            {
                if (area == null)
                {
                    errors.Add("Tesis verisi: alan listesinde boş eleman var.");
                    continue;
                }

                if (string.IsNullOrEmpty(area.Id)) errors.Add("Tesis verisi: kimliği boş bir alan var.");
                else if (!ids.Add(area.Id)) errors.Add($"Tesis verisi: alan kimliği tekrar ediyor: {area.Id}");
                if (area.MinRooms < 1 || area.MaxRooms < area.MinRooms) errors.Add($"{area.Id}: oda sayısı aralığı geçersiz ({area.MinRooms}-{area.MaxRooms}).");
                if (area.SupportPerMille < 0 || area.SupportPerMille > 1000) errors.Add($"{area.Id}: destek oranı 0 ile 1000 (binde) arasında olmalı.");
                if (area.VerticalPerMille < 0 || area.VerticalPerMille > 1000) errors.Add($"{area.Id}: dikey olasılığı 0 ile 1000 (binde) arasında olmalı.");
                bool any = false;
                foreach (FacilityAreaLink link in area.Neighbours)
                {
                    if (Area(link.AreaId) == null) errors.Add($"{area.Id}: komşu alan yok: {link.AreaId}");
                    if (link.Weight < 0) errors.Add($"{area.Id}: komşu ağırlığı negatif ({link.AreaId}).");
                    if (link.Direction != FacilityDirection.Side && link.Direction != FacilityDirection.Down && link.Direction != FacilityDirection.Up)
                    {
                        errors.Add($"{area.Id}: komşunun yönü geçersiz ({link.AreaId}); yan, aşağı ya da yukarı olmalı.");
                    }

                    if (link.Weight > 0) any = true;
                }

                if (!any) errors.Add($"{area.Id}: gidilebilecek komşusu yok (ağırlığı 0'dan büyük satır yok); dünya burada biter.");
                foreach (string id in area.Forbidden)
                {
                    if (Area(id) == null) errors.Add($"{area.Id}: yasak komşu alan yok: {id}");
                    else if (id == area.Id) errors.Add($"{area.Id}: alan kendi kendine yasak olamaz.");
                }

                var subIds = new HashSet<string>();
                foreach (FacilitySubSection sub in area.SubSections)
                {
                    if (sub == null || string.IsNullOrEmpty(sub.Id)) errors.Add($"{area.Id}: kimliği boş bir alt bölüm var.");
                    else if (!subIds.Add(sub.Id)) errors.Add($"{area.Id}: alt bölüm kimliği tekrar ediyor: {sub.Id}");
                    else if (sub.Weight < 0) errors.Add($"{area.Id}/{sub.Id}: alt bölüm ağırlığı negatif.");
                }
            }

            FacilityArea start = Area(StartAreaId);
            if (start == null) errors.Add($"Tesis verisi: başlangıç alanı yok: {StartAreaId}");

            if (sizes.Length == 0) errors.Add("Tesis verisi: sektör boyu yok.");
            foreach (FacilitySizeClass size in sizes)
            {
                if (size == null) errors.Add("Tesis verisi: sektör boyu listesinde boş eleman var.");
                else if (size.MinRooms < 1 || size.MaxRooms < size.MinRooms || size.MaxRooms > 2 * MaxRoomsPerFloor || size.Weight < 0 || size.Links < 1)
                {
                    errors.Add($"{size.Id}: sektör boyu geçersiz (oda {size.MinRooms}-{size.MaxRooms}, en çok {2 * MaxRoomsPerFloor}; ağırlık {size.Weight}, bağlantı {size.Links}; en az 1 bağlantı).");
                }
            }

            if (links.Length == 0) errors.Add("Tesis verisi: bağlantı türü yok.");
            bool openHorizontal = false;
            foreach (FacilityLinkType link in links)
            {
                if (link == null)
                {
                    errors.Add("Tesis verisi: bağlantı listesinde boş eleman var.");
                    continue;
                }

                if (!link.IsVertical && (link.Min < 8 || link.Max < link.Min || link.Max > 400))
                {
                    errors.Add($"{link.Id}: yatay bağlantının uzunluğu geçersiz ({link.Min}-{link.Max} m; 8-400).");
                }

                if (link.IsVertical && (link.Min < 1 || link.Max < link.Min || link.Max > 16))
                {
                    errors.Add($"{link.Id}: dikey bağlantının kat sayısı geçersiz ({link.Min}-{link.Max}; 1-16).");
                }

                // Kesit bir kata (8 m) sığmalı: kutu döşemeden (0.5 m) tavanın üstüne kadar en çok 8 m.
                if (link.InnerWidthMeters < 2.5 || link.InnerWidthMeters > MaxSectionWidthMeters || link.InnerHeightMeters < 2.5 ||
                    link.InnerHeightMeters > MaxSectionHeightMeters)
                {
                    errors.Add($"{link.Id}: kesit genişliği 2.5-{MaxSectionWidthMeters} m, yüksekliği 2.5-{MaxSectionHeightMeters} m arasında olmalı " +
                        $"({link.InnerWidthMeters} × {link.InnerHeightMeters}; yükseklik bir kata sığmalı).");
                }

                foreach (string id in link.Areas)
                {
                    if (Area(id) == null) errors.Add($"{link.Id}: izinli alan yok: {id}");
                }

                if (link.Kind == FacilityLinkKind.Horizontal && link.Areas.Count == 0 && link.Weight > 0) openHorizontal = true;
            }

            if (links.Length > 0 && !openHorizontal) errors.Add("Tesis verisi: bütün alanlara açık (izinli alanı boş) bir yatay bağlantı türü olmalı.");
            ValidateSupport(errors);
            FacilityBuildingRules g = Building;
            if (g.FloorCorridorMinMeters < 16 || g.FloorCorridorMaxMeters < g.FloorCorridorMinMeters || g.FloorCorridorSlots < 0 ||
                g.FloorCorridorSlots > g.FloorCorridorMinMeters / 8 * 2 || g.DeadEndMeters < 4 || g.TwoExitRooms < 1)
            {
                errors.Add("Tesis verisi: bina kurallarının sayıları geçersiz (kat koridoru en az 16 m; yuva sayısı boyuna sığmalı).");
            }

            foreach (LandingRule rule in landings)
            {
                if (rule == null) errors.Add("Tesis verisi: iniş kurallarında boş satır var.");
                else foreach (string id in rule.Areas)
                {
                    if (Area(id) == null) errors.Add($"{rule.Id}: iniş kuralında alan yok: {id}");
                }
            }

            var ruleIds = new HashSet<string>();
            foreach (FacilityContextRule rule in contextRules)
            {
                if (rule == null)
                {
                    errors.Add("Tesis verisi: çevre kurallarında boş satır var.");
                    continue;
                }

                if (!ruleIds.Add(rule.Id)) errors.Add($"Tesis verisi: çevre kuralı kimliği tekrar ediyor: {rule.Id}");
                if (rule.Max < rule.Min) errors.Add($"{rule.Id}: çevre kuralının aralığı geçersiz ({rule.Min}-{rule.Max}).");
                if (rule.FactorPerMille < 0 || rule.OtherFactorPerMille < 0) errors.Add($"{rule.Id}: çevre kuralının etkisi negatif olamaz.");
                foreach (string id in rule.Areas)
                {
                    if (Area(id) == null) errors.Add($"{rule.Id}: çevre kuralında alan yok: {id}");
                }
            }

            return errors;
        }

        /// <summary>Bağlantı kesitinin en büyük iç ölçüleri (metre): büyük galeri 10 × 7 m; yükseklik bir kata sığar.</summary>
        public const double MaxSectionWidthMeters = 12.0;
        public const double MaxSectionHeightMeters = 7.25;

        private void ValidateSupport(List<string> errors)
        {
            FacilitySupportRule s = Support;
            foreach (string id in s.Areas)
            {
                if (Area(id) == null) errors.Add($"{s.Id}: ayak kuralında alan yok: {id}");
            }

            if (!s.Enabled) return;

            if (GalleryType == null) errors.Add($"{s.Id}: ayağın kapıları büyük galeriye açılır; Gallery türünde bir bağlantı türü gerekir.");
            if (s.MinRooms < 0 || s.LoadHorizontalMeters <= 0 || s.LoadVerticalMeters <= 0 || s.SpacingMeters < 0 || s.PullMeters < 0 || s.AreaGapMeters < 0)
            {
                errors.Add($"{s.Id}: ayak kuralının sayıları geçersiz (oda {s.MinRooms}, pencere {s.LoadHorizontalMeters}/{s.LoadVerticalMeters} m, " +
                    $"aralık {s.SpacingMeters} m, çekim {s.PullMeters} m, alan payı {s.AreaGapMeters} m).");
            }

            if (s.AboveMin < 0 || s.AboveMax < s.AboveMin || s.AboveMax > 7) errors.Add($"{s.Id}: üstteki kapı sayısı 0-7 olmalı ({s.AboveMin}-{s.AboveMax}).");
            if (s.FarDoorsMin < 0 || s.FarDoorsMax < s.FarDoorsMin || s.FarDoorsMax > 4) errors.Add($"{s.Id}: galerinin yan kapısı 0-4 olmalı ({s.FarDoorsMin}-{s.FarDoorsMax}).");
            foreach (int b in s.BelowSteps)
            {
                if (b < 1 || b > 31) errors.Add($"{s.Id}: alttaki kapı aralığı 1-31 olmalı ({b}).");
            }

            foreach (int m in s.ApproachMeters)
            {
                if (m < 16 || m > 400) errors.Add($"{s.Id}: yaklaşma galerisi 16-400 m olmalı ({m}).");
            }

            foreach (FacilitySupportSize size in s.Sizes)
            {
                if (size == null || size.DiameterMeters < 64 || size.DiameterMeters > 400 || size.DiameterMeters % 8 != 0 || size.Sides % 4 != 0 ||
                    size.Sides < 12 || size.Sides > 64 || size.IntervalMeters % 8 != 0 || size.IntervalMeters < 16 || size.IntervalMeters > 120)
                {
                    errors.Add($"{s.Id}: ayak boyu geçersiz ({size}); çap 64-400 m ve 8'in katı, kenar 4'ün katı (12-64), aralık 8'in katı (16-120 m).");
                }
            }

            ValidateOpening(s, errors);
        }

        // Ucu açık şaft: uzantılar, sonsuz düşüş ve küpler birbirini görmemeli (taşınma görünmez kalsın).
        private static void ValidateOpening(FacilitySupportRule s, List<string> errors)
        {
            FacilitySupportOpening o = s.Open;
            if (!o.IsOpen)
            {
                if (o.TopExtensionMeters != 0 || o.BottomExtensionMeters != 0) errors.Add($"{s.Id}: iki uzantı da 0 (kapaklı) ya da ikisi de pozitif olmalı.");
                return;
            }

            if (o.TopExtensionMeters < 16 || o.BottomExtensionMeters < 16) errors.Add($"{s.Id}: uzantılar en az 16 m olmalı.");
            if (o.WrapStepMeters <= 0 || o.WrapStepMeters % 32 != 0) errors.Add($"{s.Id}: taşıma adımı 32 m'nin (chunk) pozitif katı olmalı ({o.WrapStepMeters}).");
            if (o.WrapRepeats < 0 || o.MaxFallSpeed <= 0) errors.Add($"{s.Id}: taşınma sayısı negatif, düşme hızı sıfır olmamalı.");
            if (o.TopFogEndMeters <= 0 || o.TopFogEndMeters > o.FogNearEndMeters) errors.Add($"{s.Id}: tepedeki sis 0 ile yaklaşmış sis arasında olmalı ({o.TopFogEndMeters} m).");
            if (o.TopStartMeters + o.TopFogEndMeters > o.TopExtensionMeters)
            {
                errors.Add($"{s.Id}: tepeye taşınınca borunun üst ucu görünür ({o.TopStartMeters} + {o.TopFogEndMeters} > {o.TopExtensionMeters} m).");
            }

            if (o.TopStartMeters - o.TopFogEndMeters < o.Hanging.AboveMeters)
            {
                errors.Add($"{s.Id}: tepeye taşınınca küpler görünür ({o.TopStartMeters} - {o.TopFogEndMeters} < {o.Hanging.AboveMeters} m).");
            }

            if (o.WrapStepMeters >= o.WrapDepthMeters) errors.Add($"{s.Id}: taşınma adımı derinlikten küçük olmalı ({o.WrapStepMeters} ≥ {o.WrapDepthMeters} m).");

            // Sis: D-FogFrom'da normal, D-FogFull'da en yakın; taşınmanın iki ucu da sabit bölgede olmalı (sis taşınmada değişmez).
            if (o.FogFromMeters < 0 || o.FogFullMeters <= o.FogFromMeters) errors.Add($"{s.Id}: sis aralığı geçersiz ({o.FogFromMeters}-{o.FogFullMeters} m).");
            if (o.FogNearEndMeters <= 0 || o.FogNearEndMeters > o.ViewMeters) errors.Add($"{s.Id}: yaklaşmış sis 0 ile görüş arasında olmalı ({o.FogNearEndMeters} m).");
            if (o.WrapTargetMeters < o.FogFullMeters)
            {
                errors.Add($"{s.Id}: taşınma sonrası derinlik sisin sabit bölgesinde değil ({o.WrapTargetMeters} < {o.FogFullMeters} m).");
            }

            if (o.WrapDepthMeters + o.FogNearEndMeters > o.BottomExtensionMeters)
            {
                errors.Add($"{s.Id}: taşınma bölgesinden borunun ucu görünür ({o.WrapDepthMeters} + {o.FogNearEndMeters} > {o.BottomExtensionMeters} m).");
            }

            if (o.WrapClearMeters < 0) errors.Add($"{s.Id}: taşınma sonrası en alt kapı sisin içinde ({o.WrapTargetMeters} < {o.FogNearEndMeters} m).");

            HangingRule h = o.Hanging;
            if (!h.Enabled) return;

            // (taşınma sonrası derinlik - en alt küpün derinliği) ≥ yaklaşmış sis bitişi.
            if (h.BelowMeters > o.WrapClearMeters)
            {
                errors.Add($"{s.Id}: küpler en alt kapının en çok {o.WrapClearMeters} m altına inebilir ({o.WrapTargetMeters} - {h.BelowMeters} < {o.FogNearEndMeters} m; taşınmadan sonra görünürdü).");
            }

            if (h.SizePerMille > 300 || h.VariationPercent < 0 || h.VariationPercent > 50 || h.GridUnits <= 0) errors.Add($"{s.Id}: küp ölçüsü geçersiz.");
            if (h.SlotMeters < 4 || h.SpacingMeters < 0) errors.Add($"{s.Id}: küp dilimi en az 4 m, aralığı negatif olmamalı.");
            if (h.SparseChancePercent < 0 || h.SparseChancePercent > 100 || h.FullChancePercent < 0 || h.FullChancePercent > 100)
            {
                errors.Add($"{s.Id}: küp olasılıkları 0-100 olmalı.");
            }

            if (h.Variants < 1 || h.Attempts < 1) errors.Add($"{s.Id}: küp varyasyonu ve denemesi en az 1 olmalı.");
        }

        public const string HalkaAcik = "halka_acik";
        public const string Personel = "personel";
        public const string Lojistik = "lojistik";
        public const string UstDuzey = "ust_duzey";
        public const string Gizli = "gizli";
        public const string EskiTesis = "eski_tesis";

        /// <summary>Gizli'nin alt bölümleri.</summary>
        public const string Laboratuvar = "laboratuvar";
        public const string Yetimhane = "yetimhane";

        private const FacilityDirection S = FacilityDirection.Side;
        private const FacilityDirection D = FacilityDirection.Down;
        private const FacilityDirection U = FacilityDirection.Up;

        /// <summary>Başlangıç alanları (docs/LORE.md, "Alanlar" ve "Komşuluk").</summary>
        public static List<FacilityArea> DefaultAreas() => new List<FacilityArea>
        {
            new FacilityArea(HalkaAcik, "Halka Açık", 0, 0xFF7F27, 3, 20, 200,
                Links((HalkaAcik, S, 3), (Personel, D, 3), (Personel, S, 2)), new[] { Gizli, UstDuzey, EskiTesis }, 200),
            new FacilityArea(Personel, "Personel", 1, 0x880015, 3, 20, 200,
                Links((Personel, S, 3), (Personel, D, 1), (Personel, U, 1), (Lojistik, D, 3), (HalkaAcik, U, 2), (HalkaAcik, S, 1)), null, 350),
            new FacilityArea(Lojistik, "Lojistik", 1, 0xED1C24, 3, 20, 150,
                Links((Lojistik, S, 2), (Lojistik, D, 1), (UstDuzey, S, 3), (Gizli, D, 2), (Personel, U, 3)), null, 800),
            new FacilityArea(UstDuzey, "Üst Düzey", 2, 0x3F48CC, 3, 20, 200,
                Links((UstDuzey, S, 3), (UstDuzey, D, 2), (Gizli, D, 3), (Lojistik, S, 1)), new[] { HalkaAcik }, 350),
            new FacilityArea(Gizli, "Gizli", 3, 0x22B14C, 3, 20, 200,
                Links((Gizli, S, 3), (Gizli, D, 3), (Gizli, U, 1), (UstDuzey, U, 1), (Lojistik, U, 1), (EskiTesis, D, 1)), new[] { HalkaAcik }, 350,
                new[] { new FacilitySubSection(Laboratuvar, "Laboratuvar", "Laboratuvar", 1), new FacilitySubSection(Yetimhane, "Yetimhane", "Yetimhane", 1) }),
            new FacilityArea(EskiTesis, "Eski Tesis", 4, 0xA349A4, 3, 20, 100,
                Links((EskiTesis, S, 4), (EskiTesis, D, 1)), new[] { HalkaAcik, Personel }, 250),
        };

        public static List<FacilitySizeClass> DefaultSizes() => new List<FacilitySizeClass>
        {
            new FacilitySizeClass("kucuk", 3, 6, 4, false, 2),
            new FacilitySizeClass("orta", 7, 12, 4, true, 2),
            new FacilitySizeClass("buyuk", 13, 20, 2, true, 3),
        };

        public static List<FacilityLinkType> DefaultLinks() => new List<FacilityLinkType>
        {
            new FacilityLinkType("koridor", "bağlantı koridoru", FacilityLinkKind.Horizontal, 8, 40, 5.0, 4.0, null, 1),
            new FacilityLinkType("lojistik_kanal", "lojistik kanalı", FacilityLinkKind.Horizontal, 60, 120, 5.0, 4.0, new[] { Lojistik }, 3),
            new FacilityLinkType("merdiven", "merdiven", FacilityLinkKind.Stairs, 1, 3, 4.0, 3.0, null, 3),
            new FacilityLinkType("kare_saft", "kare şaft", FacilityLinkKind.Shaft, 4, 8, 4.0, 3.0, null, 1),
            new FacilityLinkType("buyuk_galeri", "büyük galeri", FacilityLinkKind.Gallery, 50, 150, 10.0, 7.0, null, 1),
        };

        public static List<LandingRule> DefaultLandings() => new List<LandingRule>
        {
            new LandingRule("tek-kat", null, 0, MaxRoomsPerFloor, LandingKind.None, "12 ve daha az oda: sektör tek kattır."),
            new LandingRule("iki-kat", null, MaxRoomsPerFloor + 1, int.MaxValue, LandingKind.Stairs, "13+ oda: iki kat, aralarında merdiven."),
        };

        /// <summary>Çevre kuralları (docs/LORE.md, "Çevreye bakma").</summary>
        public static List<FacilityContextRule> DefaultContextRules() => new List<FacilityContextRule>
        {
            new FacilityContextRule("yalnizlik", FacilityContextRuleKind.OwnRooms, 0, 11, 3000, 250, null,
                "Aynı alandan 12'den az oda: bölüm önce kendini kurar."),
            new FacilityContextRule("kalabalik", FacilityContextRuleKind.OwnRooms, 36, int.MaxValue, 150, 1000, null,
                "Aynı alandan 35'ten çok oda: büyüyen bölüm bir yerde biter."),
            new FacilityContextRule("katilma", FacilityContextRuleKind.OtherRooms, 1, 20, 2000, 1000, null,
                "Komşu alandan 1-20 oda: yakındaki bölüme katılınır."),
            new FacilityContextRule("katilma-siniri", FacilityContextRuleKind.OtherRooms, 36, int.MaxValue, 200, 1000, null,
                "Komşu alandan 35'ten çok oda: kalabalık bölüm daha da büyümez."),
            new FacilityContextRule("lojistik-yok", FacilityContextRuleKind.AreaAbsent, 0, 0, 2000, 1000, new[] { Lojistik },
                "Çevrede hiç Lojistik yok: her yere mal taşınmalı."),
            new FacilityContextRule("alt-bolum", FacilityContextRuleKind.SameSubSection, 1, int.MaxValue, 3000, 1000, null,
                "Yakında aynı alt bölüm var: benzer yerler kümelenir."),
            new FacilityContextRule("cikmaz-seyrek", FacilityContextRuleKind.DeadEnd, 0, 119, 120, 1000, null,
                "Doluluk %12'nin altında: çıkmaz seyrek."),
            new FacilityContextRule("cikmaz-orta", FacilityContextRuleKind.DeadEnd, 120, 279, 300, 1000, null,
                "Doluluk %12-28: ara sıra çıkmaz."),
            new FacilityContextRule("cikmaz-dolu", FacilityContextRuleKind.DeadEnd, 280, 1000, 400, 1000, null,
                "Doluluk %28'in üstünde: yer azaldı, çıkmaz sık."),
            new FacilityContextRule("saft-kalabalik", FacilityContextRuleKind.ShaftWhenDense, 280, int.MaxValue, 1000, 1000, null,
                "Çevre kalabalık: merdiven yerine kare şaft (kalabalığın üstünden ya da altından geçer)."),
            new FacilityContextRule("saft-lojistik", FacilityContextRuleKind.ShaftForArea, 0, 0, 1000, 1000, new[] { Lojistik, EskiTesis },
                "Lojistik ve Eski Tesis'e dikey iniş şaftla olur."),
            new FacilityContextRule("derin-giris", FacilityContextRuleKind.DeepEntry, 0, 0, 1000, 1000, new[] { EskiTesis },
                "Eski Tesis mühürlüdür: başka alandan ona en derin şaftla inilir."),
            new FacilityContextRule("tikanmama", FacilityContextRuleKind.OpenLinks, 3, int.MaxValue, 2000, 1000, null,
                "Yakında 3'ten az açılmamış bağlantı kapısı: çıkmaz yok, yeni sektör en az 2 bağlantı kapısı açar."),
        };

        public static FacilityCatalog Default { get; } =
            new FacilityCatalog(DefaultAreas(), DefaultSizes(), DefaultLinks(), DefaultLandings(), HalkaAcik);

        private static FacilityAreaLink[] Links(params (string Id, FacilityDirection Direction, int Weight)[] list)
        {
            var result = new FacilityAreaLink[list.Length];
            for (int i = 0; i < list.Length; i++) result[i] = new FacilityAreaLink(list[i].Id, list[i].Direction, list[i].Weight);
            return result;
        }
    }
}
