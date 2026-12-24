namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Şaft türü; sayı iç çaptır (metre). Kenar sayısı kenar ~12.5 m olacak şekilde seçilir.</summary>
    public enum ShaftVariant
    {
        /// <summary>İç çap 64 m, 16 kenar (kenar 12.48 m).</summary>
        Spiral64 = 0,

        /// <summary>İç çap 128 m, 32 kenar (kenar 12.55 m).</summary>
        Spiral128 = 1,

        /// <summary>İç çap 256 m, 64 kenar (kenar 12.56 m). Kök şaft budur.</summary>
        Spiral256 = 2,
    }
}
