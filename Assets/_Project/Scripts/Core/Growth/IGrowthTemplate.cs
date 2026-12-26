namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyüyebilen parça türü: prosedürel parça ya da hazır modül. En çok 3 sürümü vardır; sürüm kapının açılma
    /// sırasından seçilir, tür sıradan bağımsızdır.
    /// </summary>
    public interface IGrowthTemplate
    {
        /// <summary>Kurallar ve kayıt bu kimliği kullanır.</summary>
        string Id { get; }

        /// <summary>HUD'da görünen Türkçe ad.</summary>
        string Name { get; }

        /// <summary>Çocuklarına sorulan kurallarda ebeveyn etiketi.</summary>
        string Tag { get; }

        int VersionCount { get; }

        GrowthShape GetVersion(int version);
    }
}
