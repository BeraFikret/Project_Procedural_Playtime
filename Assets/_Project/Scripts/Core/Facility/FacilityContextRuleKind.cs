namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Çevre kuralının türü (sektör bağlantısı açılınca okunan çevreye göre; DESIGN.md bölüm 18).</summary>
    public enum FacilityContextRuleKind
    {
        /// <summary>Kendi alanından [Min, Max] oda: kendi alanı x Factor, başka alana geçiş x OtherFactor.</summary>
        OwnRooms = 0,

        /// <summary>Aday (başka) alandan [Min, Max] oda: o alan x Factor.</summary>
        OtherRooms = 1,

        /// <summary>Areas'taki aday alandan çevrede hiç oda yok: o alan x Factor.</summary>
        AreaAbsent = 2,

        /// <summary>Aynı alt bölümden çevrede [Min, Max] oda: o alt bölüm x Factor.</summary>
        SameSubSection = 3,

        /// <summary>Doluluk (binde) [Min, Max) aralığında: çıkmaz olasılığı Factor (binde).</summary>
        DeadEnd = 4,

        /// <summary>Doluluk (binde) en az Min: merdiven yerine kare şaft.</summary>
        ShaftWhenDense = 5,

        /// <summary>Hedef alan Areas'ta: merdiven yerine kare şaft.</summary>
        ShaftForArea = 6,

        /// <summary>Çevrede Min'den az açılmamış bağlantı kapısı: çıkmaz yok ve yeni sektör en az Factor bağlantı kapısı açar.</summary>
        OpenLinks = 7,

        /// <summary>Başka alandan Areas'taki alana dikey girişte bağlantı türünün en çok kat sayısı kullanılır (derin giriş).</summary>
        DeepEntry = 8,
    }
}
