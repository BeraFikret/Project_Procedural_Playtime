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

        // 4-6 (lab odası, lab koridoru, merdiven çekirdeği) M8'de kaldırıldı.

        /// <summary>Koridorların kesiştiği kavşak ya da köşe (büyüme parçası).</summary>
        Junction = 7,

        /// <summary>İnsan ölçekli merdiven boşluğu (büyüme parçası).</summary>
        Stairwell = 8,
    }
}
