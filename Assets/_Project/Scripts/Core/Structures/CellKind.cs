namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Görünürlük hücresinin türü.</summary>
    public enum CellKind
    {
        Room = 0,
        Corridor = 1,
        Shaft = 2,

        /// <summary>İki sitenin şaftını birleştiren uzun, düz koridor.</summary>
        Trunk = 3,
    }
}
