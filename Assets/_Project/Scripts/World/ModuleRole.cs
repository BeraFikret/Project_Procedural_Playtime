namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Modülün tesisteki rolü (DESIGN.md bölüm 18). Bake "rol:&lt;ad&gt;" etiketi yazar. Rolün prefab'ı yoksa gri şablon
    /// gelir. Şimdilik oda, destek ve merkez büyür; koridor, kontrol noktası ve iniş gri kalır (sonraki aşama).
    /// </summary>
    public enum ModuleRole
    {
        Oda = 0,
        Destek = 1,
        Merkez = 2,
        Koridor = 3,
        KontrolNoktasi = 4,
        Inis = 5,
    }
}
