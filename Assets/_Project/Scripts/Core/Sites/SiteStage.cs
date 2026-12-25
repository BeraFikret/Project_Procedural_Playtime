namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Site üretiminin aşamaları; her aşamada bütün katmanlar Order sırasıyla çalışır.</summary>
    public enum SiteStage
    {
        /// <summary>Yer ayırma ve şaft kapıları (RampPortal); hücre yok.</summary>
        Plan = 0,

        /// <summary>Şaft kurulmuştur (kapı numaraları belli); katmanlar şafta bağlantılarını ekler.</summary>
        Connect = 1,

        /// <summary>Hücreler.</summary>
        Build = 2,
    }
}
