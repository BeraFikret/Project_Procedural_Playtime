namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Büyümüş bir tesis parçasının türü, sektörü, katı ve büyüdüğü kapının rolü (harita, HUD). Değişmez.</summary>
    public readonly struct FacilityPieceInfo
    {
        public FacilityPieceInfo(FacilityPieceKind kind, ulong sector, int floor, bool checkpoint, ulong target, DoorRole grownFrom,
            FacilityLinkKind link = FacilityLinkKind.Horizontal, ulong otherSector = 0)
        {
            Link = link;
            OtherSector = otherSector;
            Kind = kind;
            Sector = sector;
            Floor = floor;
            Checkpoint = checkpoint;
            Target = target;
            GrownFrom = grownFrom;
        }

        public FacilityPieceKind Kind { get; }
        public ulong Sector { get; }
        public int Floor { get; }

        /// <summary>Bağlantının başında kontrol noktası var mı?</summary>
        public bool Checkpoint { get; }

        /// <summary>Bağlantının açtığı sektör (yoksa 0).</summary>
        public ulong Target { get; }

        public DoorRole GrownFrom { get; }

        /// <summary>Bağlantının türü (yatay, merdiven, kare şaft).</summary>
        public FacilityLinkKind Link { get; }

        /// <summary>Geri bağlanmada hedef kapının sektörü.</summary>
        public ulong OtherSector { get; }
    }
}
