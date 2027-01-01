namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Parçanın organik kuralla bir kez verilen kararları. LeftSide: tavanın yanı, girişten uzaklaşan yöne göre sol
    /// (boru karşı duvardadır).
    /// </summary>
    public readonly struct KitPieceState
    {
        public KitPieceState(string areaId, int wear, bool hasTray, bool hasPipe, bool leftSide, KitRoomSet roomSet = KitRoomSet.None)
        {
            RoomSet = roomSet;
            AreaId = areaId;
            Wear = wear;
            HasTray = hasTray;
            HasPipe = hasPipe;
            LeftSide = leftSide;
        }

        public string AreaId { get; }

        /// <summary>Yıpranma, 0-100.</summary>
        public int Wear { get; }

        public bool HasTray { get; }
        public bool HasPipe { get; }
        public bool LeftSide { get; }

        /// <summary>Gri odanın takımı; aynı sektörde bir önceki odanınkiyle aynı olmaz.</summary>
        public KitRoomSet RoomSet { get; }
    }
}
