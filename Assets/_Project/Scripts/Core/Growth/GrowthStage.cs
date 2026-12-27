namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Kararın hangi aşamada verildiği (raporlar ve "neden bu geldi?" için).</summary>
    public enum GrowthStage
    {
        /// <summary>Kural (a): tam karşıdaki boş sokete bağlandı.</summary>
        Connected = 0,

        /// <summary>Kural (b): kuralların sırasından (sığmayanlar atlanarak).</summary>
        Ordered = 1,

        /// <summary>Kural (c): sıradaki hiçbir tür sığmadı, en küçük parçalardan biri.</summary>
        Fallback = 2,

        /// <summary>Kural (d): kilit.</summary>
        Locked = 3,
    }
}
