namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Şaftın ölçek sınıfı (iç çap ya da kısa kenar).</summary>
    public enum ShaftSize
    {
        /// <summary>Dev: 128-256 m. Kök şaft (Ø 256 m çokgen) budur.</summary>
        Giant = 0,

        /// <summary>Orta: 32-64 m.</summary>
        Medium = 1,

        /// <summary>İnsan ölçekli merdiven boşluğu: 8-24 m; site merkezinde değil, kol odalarının yerinde.</summary>
        Human = 2,
    }
}
