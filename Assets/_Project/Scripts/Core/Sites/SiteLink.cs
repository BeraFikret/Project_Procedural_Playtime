namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Sitenin bir komşusuna giden trunk.</summary>
    public readonly struct SiteLink
    {
        public SiteDirection Direction { get; }

        /// <summary>Ağaç kenarı mı (değilse ek, döngü yapan bağlantı)?</summary>
        public bool IsTree { get; }

        /// <summary>Koridorun zemini (1/16 m); iki şaftta da kapı platformu bu yükseklikte.</summary>
        public int Y { get; }

        public ulong TrunkId { get; }

        /// <summary>Trunk hücresi bu sitenin mi (doğu ve kuzey trunk'ları sahibin kendisidir)?</summary>
        public bool IsOwned { get; }

        /// <summary>Trunk'ın bu sitenin şaftına bağlanan parçası (sahipte ilk parça = TrunkId, komşuda son parça).</summary>
        public ulong EndCellId { get; }

        public SiteLink(SiteDirection direction, bool isTree, int y, ulong trunkId, bool isOwned, ulong endCellId = 0)
        {
            EndCellId = endCellId == 0 ? trunkId : endCellId;
            Direction = direction;
            IsTree = isTree;
            Y = y;
            TrunkId = trunkId;
            IsOwned = isOwned;
        }
    }
}
