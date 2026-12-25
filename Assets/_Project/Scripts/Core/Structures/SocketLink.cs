namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>İki parçanın eşleşmiş soketleri (parça sırası ve soket sırası).</summary>
    public readonly struct SocketLink
    {
        public int PieceA { get; }
        public int SocketA { get; }
        public int PieceB { get; }
        public int SocketB { get; }

        public SocketLink(int pieceA, int socketA, int pieceB, int socketB)
        {
            PieceA = pieceA;
            SocketA = socketA;
            PieceB = pieceB;
            SocketB = socketB;
        }

        public override string ToString() => $"{PieceA}.{SocketA} <-> {PieceB}.{SocketB}";
    }
}
