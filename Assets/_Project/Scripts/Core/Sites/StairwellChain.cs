using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Oda yerine insan ölçekli şaft: şaft → koridor → merdiven boşluğu, ve boşluğun alt sahanlıklarındaki
    /// kapılardan → koridor → oda kolları (derinlik en çok 3: koridor, boşluk, kol koridoru ve odası).
    /// </summary>
    public sealed class StairwellChain
    {
        private readonly PrismRoom[] branchCorridors;
        private readonly PrismRoom[] branchRooms;
        private readonly int[] branchRoomEntries;

        /// <summary>Ana şaft kapısının portal listesindeki sırası.</summary>
        public int PortalIndex { get; }
        public int Direction8 { get; }

        /// <summary>Ana şafttaki kapının ve giriş sahanlığının yüksekliği.</summary>
        public int FloorY { get; }

        public PrismRoom Corridor { get; }
        public Stairwell Stairwell { get; }

        /// <summary>Kol i, merdiven boşluğunun kapısı i + 1'den çıkar.</summary>
        public IReadOnlyList<PrismRoom> BranchCorridors => branchCorridors;
        public IReadOnlyList<PrismRoom> BranchRooms => branchRooms;
        public IReadOnlyList<int> BranchRoomEntries => branchRoomEntries;

        public StairwellChain(
            int portalIndex, int direction8, int floorY, PrismRoom corridor, Stairwell stairwell, PrismRoom[] branchCorridors,
            PrismRoom[] branchRooms, int[] branchRoomEntries)
        {
            PortalIndex = portalIndex;
            Direction8 = direction8;
            FloorY = floorY;
            Corridor = corridor;
            Stairwell = stairwell;
            this.branchCorridors = branchCorridors;
            this.branchRooms = branchRooms;
            this.branchRoomEntries = branchRoomEntries;
        }
    }
}
