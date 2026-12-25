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

        /// <summary>Lab bloğunun odası (M6b).</summary>
        Lab = 4,

        /// <summary>Lab bloğunun koridor parçası.</summary>
        LabCorridor = 5,

        /// <summary>Lab bloğunun katları arasındaki merdiven çekirdeği.</summary>
        StairCore = 6,

        /// <summary>Lab koridorlarının kesiştiği kavşak.</summary>
        Junction = 7,
        /// <summary>Trunk'ın ara parçasından yan kapıyla açılan kavşak holü (M6b aşama D).</summary>
        TrunkHall = 8,
    }
}
