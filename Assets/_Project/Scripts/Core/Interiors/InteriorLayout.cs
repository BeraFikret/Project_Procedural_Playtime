namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>Şaft içinin dolgu türü; şaft başına hash'le seçilir.</summary>
    public enum InteriorLayout
    {
        /// <summary>Bilinçli boşluk: yalnızca duvar rampası.</summary>
        Empty = 0,

        /// <summary>Şaftı farklı yükseklik ve açılarda geçen 2-4 m'lik köprüler, aralarında merdivenler.</summary>
        Catwalks = 1,

        /// <summary>Sık, çok katlı merdiven labirenti: küçük sahanlıklar, dolu korkuluklar, her yöne merdiven.</summary>
        StairMaze = 2,

        /// <summary>Ortada 24-40 m'lik beton kule, çevresinde balkon halkası ve duvara uzanan köprüler.</summary>
        CentralCore = 3,
    }
}
