using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Şafttan çıkan oda kolu: şaft → koridor → oda, isteğe bağlı olarak → koridor → oda (derinlik en çok 2).
    /// Odalar yerleştirilmiştir (dünya konumu).
    /// </summary>
    public sealed class ChamberChain
    {
        /// <summary>Şaft kapısının portal listesindeki sırası.</summary>
        public int PortalIndex { get; }

        /// <summary>45 derecelik yön (0 = +X, saat yönünün tersine).</summary>
        public int Direction8 { get; }

        /// <summary>Platformun ve odaların zemini (1/16 m).</summary>
        public int FloorY { get; }

        public PrismRoom Corridor { get; }
        public PrismRoom Room { get; private set; }
        public int RoomEntry { get; }

        public bool HasSecond { get; private set; }
        public int RoomExit { get; private set; }
        public PrismRoom SecondCorridor { get; private set; }
        public PrismRoom SecondRoom { get; private set; }
        public int SecondRoomEntry { get; private set; }

        /// <summary>Koldaki oda sayısı (1 ya da 2).</summary>
        public int Depth => HasSecond ? 2 : 1;

        public ChamberChain(int portalIndex, int direction8, int floorY, PrismRoom corridor, PrismRoom room, int roomEntry)
        {
            PortalIndex = portalIndex;
            Direction8 = direction8;
            FloorY = floorY;
            Corridor = corridor;
            Room = room;
            RoomEntry = roomEntry;
        }

        /// <summary>Odanın exit kenarına kapı açar ve ikinci koridorla odayı bağlar.</summary>
        public void AddSecond(int roomExit, PrismRoom corridor, PrismRoom room, int roomEntry)
        {
            HasSecond = true;
            RoomExit = roomExit;
            Room = Room.WithEdge(roomExit, EdgeState.Door);
            SecondCorridor = corridor;
            SecondRoom = room;
            SecondRoomEntry = roomEntry;
        }
    }
}
