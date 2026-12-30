namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Hücrenin planı için parçasından gelen bilgi.</summary>
    public readonly struct KitCellContext
    {
        public KitCellContext(KitCoverage coverage, KitPieceState piece, double fromX, double fromZ, bool hasValve)
        {
            Coverage = coverage;
            Piece = piece;
            FromX = fromX;
            FromZ = fromZ;
            HasValve = hasValve;
        }

        public KitCoverage Coverage { get; }
        public KitPieceState Piece { get; }

        /// <summary>Hücreye gelinen nokta (parçanın girişi ya da önceki kutusunun ortası, metre): sol ve sağ buna göredir.</summary>
        public double FromX { get; }
        public double FromZ { get; }

        /// <summary>Koridorun vanası bu hücrede mi?</summary>
        public bool HasValve { get; }
    }
}
