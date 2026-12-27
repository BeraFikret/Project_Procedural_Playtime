namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Bir kapı açılmaya çalışılınca verilen karar.</summary>
    public enum GrowthOutcome
    {
        /// <summary>Arkasında tam hizalı boş bir soket vardı; ona bağlandı (kural a).</summary>
        Connected = 0,

        /// <summary>Yeni parça büyüdü (kural b/c).</summary>
        Grown = 1,

        /// <summary>Hiçbir parça sığmadı; kapı kalıcı olarak kilitli (kural d).</summary>
        Locked = 2,
    }
}
