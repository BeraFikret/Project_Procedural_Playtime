using System.Collections.Generic;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Sıradaki açma isteği. Sıra: istek karesi, eşitse kapı kimliği (çağrı sırasından bağımsız).</summary>
    internal readonly struct DoorRequest
    {
        public static readonly IComparer<DoorRequest> ByOrder = new OrderComparer();

        public DoorRequest(DoorAddress address, int frame, long timestamp, int requester, bool force)
        {
            Address = address;
            Frame = frame;
            Timestamp = timestamp;
            Requester = requester;
            Force = force;
        }

        public DoorAddress Address { get; }
        public int Frame { get; }

        /// <summary>İsteğin Stopwatch zamanı (E'den kapının kıpırdamasına kadar geçen süre için).</summary>
        public long Timestamp { get; }

        /// <summary>İsteyen (0 = oyuncu; ileride canavarlar ve öbür oyuncular).</summary>
        public int Requester { get; }

        /// <summary>Zorla açma (şimdilik normal açma gibi).</summary>
        public bool Force { get; }

        private sealed class OrderComparer : IComparer<DoorRequest>
        {
            public int Compare(DoorRequest a, DoorRequest b)
            {
                int byFrame = a.Frame.CompareTo(b.Frame);
                return byFrame != 0 ? byFrame : a.Address.DoorId.CompareTo(b.Address.DoorId);
            }
        }
    }
}
