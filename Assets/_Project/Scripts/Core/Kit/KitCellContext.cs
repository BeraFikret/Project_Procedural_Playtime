using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Hücrenin planı için parçasından gelen bilgi.</summary>
    public readonly struct KitCellContext
    {
        public KitCellContext(KitCoverage coverage, KitPieceState piece, double fromX, double fromZ, bool hasValve, ulong pieceId = 0, bool isTrackway = false, ulong stairDoor = 0,
            CorridorProfile profile = CorridorProfile.Plain)
        {
            PieceId = pieceId;
            Profile = profile;
            IsTrackway = isTrackway;
            StairDoor = stairDoor;
            Coverage = coverage;
            Piece = piece;
            FromX = fromX;
            FromZ = fromZ;
            HasValve = hasValve;
        }

        /// <summary>Koridorun kesiti (DESIGN.md bölüm 25).</summary>
        public CorridorProfile Profile { get; }

        public KitCoverage Coverage { get; }
        public KitPieceState Piece { get; }

        /// <summary>Hücreye gelinen nokta (parçanın girişi ya da önceki kutusunun ortası, metre): sol ve sağ buna göredir.</summary>
        public double FromX { get; }
        public double FromZ { get; }

        /// <summary>Koridorun vanası bu hücrede mi?</summary>
        public bool HasValve { get; }

        /// <summary>Parçanın kimliği (ilk hücresi): parça boyunca süren kararlar (ray, havalandırma) buna bağlıdır.</summary>
        public ulong PieceId { get; }

        /// <summary>Ray döşenebilir mi (lojistik kanalı, büyük galeri)?</summary>
        public bool IsTrackway { get; }

        /// <summary>Hücreye merdiven, şaft ya da ayaktan girilen kapı (yoksa 0). Kayıtta önce gelen parçadan bilinir.</summary>
        public ulong StairDoor { get; }
    }
}
