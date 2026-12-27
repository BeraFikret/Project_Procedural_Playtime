namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Ölçüsü kayıttaki yerleşim metninden kurulan şablon (tesis koridorları, bağlantılar, merdivenler): aynı metin
    /// her zaman aynı biçimi verir. GetVersion(0) örnek bir biçimdir (ısınma ve denetim için).
    /// </summary>
    public interface ILayoutTemplate : IGrowthTemplate
    {
        GrowthShape Build(string layout);
    }
}
