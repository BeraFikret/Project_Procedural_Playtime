namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Bir lab bloğunun koridor iskeleti. Hepsi yapısı gereği en az bir kapalı döngü içerir.</summary>
    public enum LabSkeletonKind
    {
        /// <summary>İki paralel omurga, aralarında 3-5 kaburga.</summary>
        SpineRibs = 0,

        /// <summary>Dikdörtgen halka koridor, ortada iki sıralı oda adası.</summary>
        Ring = 1,

        /// <summary>3-4 × 3-4 koridor ızgarası.</summary>
        Grid = 2,
    }
}
