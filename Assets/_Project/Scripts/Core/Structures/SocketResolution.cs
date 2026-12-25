using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>SocketResolver'ın çıktısı: parçalar (önce sabitler), bağlantılar ve her soketin son durumu.</summary>
    public sealed class SocketResolution
    {
        private readonly List<SocketPiece> pieces = new List<SocketPiece>();
        private readonly List<SocketLink> links = new List<SocketLink>();

        public IReadOnlyList<SocketPiece> Pieces => pieces;
        public IReadOnlyList<SocketLink> Links => links;

        /// <summary>Sabit parça sayısı (Pieces'in başı).</summary>
        public int FixedCount { get; internal set; }

        internal List<SocketPiece> PieceList => pieces;
        internal List<SocketLink> LinkList => links;

        // Her parçanın her soketi: eşi (parça, soket) ya da -1; kilit durumu kendi Socket'inde.
        internal readonly List<int[]> PartnerPiece = new List<int[]>();
        internal readonly List<int[]> PartnerSocket = new List<int[]>();
        internal readonly List<Socket[]> Final = new List<Socket[]>();

        /// <summary>Soketin son hali (kilitliyse nedeniyle).</summary>
        public Socket GetSocket(int piece, int socket) => Final[piece][socket];

        /// <summary>Soket bağlandı mı; bağlandıysa eşi.</summary>
        public bool TryGetPartner(int piece, int socket, out int partnerPiece, out int partnerSocket)
        {
            partnerPiece = PartnerPiece[piece][socket];
            partnerSocket = PartnerSocket[piece][socket];
            return partnerPiece >= 0;
        }

        internal void Clear()
        {
            pieces.Clear();
            links.Clear();
            PartnerPiece.Clear();
            PartnerSocket.Clear();
            Final.Clear();
            FixedCount = 0;
        }
    }
}
