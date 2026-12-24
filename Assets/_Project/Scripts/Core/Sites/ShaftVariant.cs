namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// ESKİ (M5): artık kullanılmıyor; yerine ShaftForm + ShaftSize (M6a). Dosya Unity Editor'de silinmeli
    /// (.meta dosyası onunla birlikte gitsin).
    /// </summary>
    [System.Obsolete("ShaftForm ve ShaftSize kullanın.")]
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
