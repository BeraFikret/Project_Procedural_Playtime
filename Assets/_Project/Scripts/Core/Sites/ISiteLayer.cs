namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site üretiminin bir katmanı (şaft, trunk, oda kolları, lab blokları...). Durumsuzdur: siteler paralel
    /// üretilir, bütün site durumu SiteContext'tedir. Generate her aşamada (SiteStage) bir kez çağrılır.
    /// </summary>
    public interface ISiteLayer
    {
        /// <summary>Kararlı kimlik; değişirse katmanın rastgele sayıları değişir.</summary>
        string Id { get; }

        /// <summary>Aşama içindeki çalışma sırası (küçük önce; eşitlikte Id).</summary>
        int Order { get; }

        /// <summary>Hash kanalı: SiteContext.LayerHash bunu kullanır. Yeni katmanlar Id'den türetir.</summary>
        int Channel { get; }

        void Generate(SiteContext context);
    }
}
