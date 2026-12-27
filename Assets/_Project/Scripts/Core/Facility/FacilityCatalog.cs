using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesis yerleşiminin verisi: alanlar, sektör boyları, bağlantı türleri, iniş kuralları ve başlangıç alanı.
    /// Kurulurken denetlenir; hatalar Türkçedir. Kodda alan adıyla karar yoktur, her şey burada. Değişmez.
    /// Başlangıç verisi docs/LORE.md'deki tablodur.
    /// </summary>
    public sealed class FacilityCatalog
    {
        /// <summary>Kat başına en çok oda.</summary>
        public const int MaxRoomsPerFloor = 12;

        private readonly FacilityArea[] areas;
        private readonly FacilitySizeClass[] sizes;
        private readonly FacilityLinkType[] links;
        private readonly LandingRule[] landings;
        private readonly Dictionary<string, int> areaIndex = new Dictionary<string, int>();

        public IReadOnlyList<FacilityArea> Areas => areas;
        public IReadOnlyList<FacilitySizeClass> Sizes => sizes;
        public IReadOnlyList<FacilityLinkType> LinkTypes => links;
        public IReadOnlyList<LandingRule> LandingRules => landings;

        /// <summary>Spawn sektörünün alanı.</summary>
        public string StartAreaId { get; }

        public FacilityCatalog(IEnumerable<FacilityArea> areas, IEnumerable<FacilitySizeClass> sizes, IEnumerable<FacilityLinkType> links,
            IEnumerable<LandingRule> landings, string startAreaId)
        {
            this.areas = new List<FacilityArea>(areas ?? new FacilityArea[0]).ToArray();
            this.sizes = new List<FacilitySizeClass>(sizes ?? new FacilitySizeClass[0]).ToArray();
            this.links = new List<FacilityLinkType>(links ?? new FacilityLinkType[0]).ToArray();
            this.landings = new List<LandingRule>(landings ?? new LandingRule[0]).ToArray();
            StartAreaId = startAreaId ?? string.Empty;
            for (int i = 0; i < this.areas.Length; i++)
            {
                if (this.areas[i] != null && !areaIndex.ContainsKey(this.areas[i].Id)) areaIndex.Add(this.areas[i].Id, i);
            }

            List<string> errors = Validate();
            if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors));
        }

        /// <summary>from'dan to'ya sektör bağlantısıyla (yatay) gidilebilir mi? OnlyBelow alan yalnızca kendi türünden yatay açılır.</summary>
        public static bool IsHorizontal(FacilityArea from, FacilityArea to) => to != null && (!to.OnlyBelow || (from != null && from.OnlyBelow));

        /// <summary>Kurmayı dener; hata varsa false ve Türkçe hatalar.</summary>
        public static bool TryCreate(IEnumerable<FacilityArea> areas, IEnumerable<FacilitySizeClass> sizes, IEnumerable<FacilityLinkType> links,
            IEnumerable<LandingRule> landings, string startAreaId, out FacilityCatalog catalog, out List<string> errors)
        {
            try
            {
                catalog = new FacilityCatalog(areas, sizes, links, landings, startAreaId);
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

        /// <summary>İniş türü: satırlar sırayla, ilk tutan; hiçbiri tutmazsa iniş yok.</summary>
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
                bool anyHorizontal = false;
                foreach (FacilityAreaLink link in area.Neighbours)
                {
                    FacilityArea other = Area(link.AreaId);
                    if (other == null) errors.Add($"{area.Id}: komşu alan yok: {link.AreaId}");
                    else if (IsHorizontal(area, other) && link.Weight > 0) anyHorizontal = true;
                    if (link.Weight < 0) errors.Add($"{area.Id}: komşu ağırlığı negatif ({link.AreaId}).");
                }

                if (!anyHorizontal) errors.Add($"{area.Id}: yatay bağlanabileceği bir komşusu yok (OnlyBelow alana yalnızca OnlyBelow alandan yatay gidilir); dünya burada biter.");
            }

            FacilityArea start = Area(StartAreaId);
            if (start == null) errors.Add($"Tesis verisi: başlangıç alanı yok: {StartAreaId}");
            else if (start.OnlyBelow) errors.Add("Tesis verisi: başlangıç alanı yalnızca-altta bir alan olamaz.");

            if (sizes.Length == 0) errors.Add("Tesis verisi: sektör boyu yok.");
            foreach (FacilitySizeClass size in sizes)
            {
                if (size == null) errors.Add("Tesis verisi: sektör boyu listesinde boş eleman var.");
                else if (size.MinRooms < 1 || size.MaxRooms < size.MinRooms || size.Weight < 0 || size.Links < 2)
                {
                    errors.Add($"{size.Id}: sektör boyu geçersiz (oda {size.MinRooms}-{size.MaxRooms}, ağırlık {size.Weight}, bağlantı {size.Links}; en az 2 bağlantı).");
                }
            }

            if (links.Length == 0) errors.Add("Tesis verisi: bağlantı türü yok.");
            foreach (FacilityLinkType link in links)
            {
                if (link == null)
                {
                    errors.Add("Tesis verisi: bağlantı listesinde boş eleman var.");
                    continue;
                }

                if (link.MinLengthMeters < 8 || link.MaxLengthMeters < link.MinLengthMeters || link.MaxLengthMeters > 400)
                {
                    errors.Add($"{link.Id}: bağlantı uzunluğu geçersiz ({link.MinLengthMeters}-{link.MaxLengthMeters} m; 8-400).");
                }

                if (link.InnerWidthMeters < 2.5 || link.InnerWidthMeters > 5.0 || link.InnerHeightMeters < 2.5 || link.InnerHeightMeters > 5.0)
                {
                    errors.Add($"{link.Id}: kesit 2.5-5 m arasında olmalı ({link.InnerWidthMeters} × {link.InnerHeightMeters}).");
                }

                foreach (string id in link.Areas)
                {
                    if (Area(id) == null) errors.Add($"{link.Id}: izinli alan yok: {id}");
                }
            }

            foreach (LandingRule rule in landings)
            {
                if (rule == null) errors.Add("Tesis verisi: iniş kurallarında boş satır var.");
                else foreach (string id in rule.Areas)
                {
                    if (Area(id) == null) errors.Add($"{rule.Id}: iniş kuralında alan yok: {id}");
                }
            }

            return errors;
        }

        public const string HalkaAcik = "halka_acik";
        public const string Yetimhane = "yetimhane";
        public const string Personel = "personel";
        public const string Teknik = "teknik";
        public const string Laboratuvar = "laboratuvar";
        public const string Gizli = "gizli";
        public const string EskiTesis = "eski_tesis";

        /// <summary>Başlangıç alanları (docs/LORE.md, "Alanlar").</summary>
        public static List<FacilityArea> DefaultAreas() => new List<FacilityArea>
        {
            new FacilityArea(HalkaAcik, "Halka Açık", 0, 0xEFE3C2, 4, 40, 150, Links((Yetimhane, 1), (Personel, 1))),
            new FacilityArea(Yetimhane, "Yetimhane", 0, 0xF2C230, 4, 40, 200, Links((HalkaAcik, 1), (Personel, 1))),
            new FacilityArea(Personel, "Personel", 1, 0x52B05A, 4, 40, 200,
                Links((HalkaAcik, 1), (Yetimhane, 1), (Laboratuvar, 1), (Teknik, 1))),
            new FacilityArea(Teknik, "Teknik/Lojistik", 1, 0xF08A24, 4, 40, 250, Links((Personel, 1), (Laboratuvar, 1), (Gizli, 1))),
            new FacilityArea(Laboratuvar, "Laboratuvar", 2, 0x3C7DD9, 4, 40, 250, Links((Personel, 1), (Teknik, 1), (Gizli, 1))),
            new FacilityArea(Gizli, "Gizli", 3, 0x8E44AD, 4, 40, 200, Links((Laboratuvar, 1), (Teknik, 1), (EskiTesis, 1)),
                deepPerMille: 400),
            new FacilityArea(EskiTesis, "Eski Tesis", 3, 0x7F8C8D, 4, 18, 100, Links((EskiTesis, 1)), onlyBelow: true),
        };

        public static List<FacilitySizeClass> DefaultSizes() => new List<FacilitySizeClass>
        {
            new FacilitySizeClass("kucuk", 4, 8, 3, false, 2),
            new FacilitySizeClass("orta", 10, 18, 4, true, 2),
            new FacilitySizeClass("buyuk", 20, 40, 2, true, 3),
        };

        public static List<FacilityLinkType> DefaultLinks() => new List<FacilityLinkType>
        {
            new FacilityLinkType("koridor", "bağlantı koridoru", 24, 60, 4.0, 3.0, null, 2),
            new FacilityLinkType("servis_tuneli", "servis tüneli", 60, 160, 5.0, 4.0, new[] { Teknik, Laboratuvar, Gizli }, 1),
        };

        public static List<LandingRule> DefaultLandings() => new List<LandingRule>
        {
            new LandingRule("kucuk-tek-kat", null, 0, 8, LandingKind.None, "8 ve daha az oda: iniş yok, ortadan tek koridor."),
            new LandingRule("yasal-merdiven", new[] { HalkaAcik, Yetimhane, Personel }, 9, int.MaxValue, LandingKind.Stairs,
                "Halka açık ve personel binası: 2 katlı normal merdiven."),
            new LandingRule("kisitli-merdiven", new[] { Laboratuvar, Teknik, Gizli }, 9, 19, LandingKind.Stairs,
                "Kısıtlı bölümün orta sektörü: merdiven."),
            new LandingRule("kisitli-saft", new[] { Laboratuvar, Teknik, Gizli }, 20, int.MaxValue, LandingKind.SquareShaft,
                "Kısıtlı bölümün büyük sektörü: çok katlı, ortası açık kare şaft.", 0, 0),
            new LandingRule("kisitli-saft-alt-kat", new[] { Laboratuvar, Teknik, Gizli }, 20, int.MaxValue, LandingKind.None,
                "Alt katlara kare şaft zaten iner.", 1),
            new LandingRule("varsayilan-merdiven", null, 9, int.MaxValue, LandingKind.Stairs, "Diğer sektörler: merdiven."),
        };

        public static FacilityCatalog Default { get; } =
            new FacilityCatalog(DefaultAreas(), DefaultSizes(), DefaultLinks(), DefaultLandings(), HalkaAcik);

        private static FacilityAreaLink[] Links(params (string Id, int Weight)[] list)
        {
            var result = new FacilityAreaLink[list.Length];
            for (int i = 0; i < list.Length; i++) result[i] = new FacilityAreaLink(list[i].Id, list[i].Weight);
            return result;
        }
    }
}
