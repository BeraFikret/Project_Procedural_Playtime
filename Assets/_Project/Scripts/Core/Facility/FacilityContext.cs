namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Bir sektör bağlantısının çevresi (FacilityState.ReadContext doldurur; tekrar kullanılır, kararda bellek ayrılmaz):
    /// alan ve alt bölüm başına oda sayısı (açılmış + sektör listesinde ayrılmış), doluluk (binde) ve yakındaki açılmamış
    /// bağlantı kapısı sayısı. Yalnızca tamsayı.
    /// </summary>
    public sealed class FacilityContext
    {
        private const int MaxSubSections = 8;

        private readonly int[] rooms;
        private readonly int[] subRooms;

        public FacilityContext(int areaCount)
        {
            rooms = new int[areaCount];
            subRooms = new int[areaCount * MaxSubSections];
        }

        /// <summary>Doluluk: penceredeki sektör kutularının ve bağlantı parçalarının hacmi / pencere hacmi (binde).</summary>
        public int DensityPerMille { get; internal set; }

        /// <summary>Penceredeki açılmamış (ve bağlanmamış) bağlantı kapıları (açılan kapı hariç).</summary>
        public int OpenLinks { get; internal set; }

        /// <summary>Penceredeki sektör sayısı.</summary>
        public int Sectors { get; internal set; }

        public int Rooms(int areaIndex) => areaIndex >= 0 && areaIndex < rooms.Length ? rooms[areaIndex] : 0;

        public int SubRooms(int areaIndex, int subIndex) =>
            areaIndex >= 0 && areaIndex < rooms.Length && subIndex >= 0 && subIndex < MaxSubSections ? subRooms[areaIndex * MaxSubSections + subIndex] : 0;

        internal void Clear()
        {
            System.Array.Clear(rooms, 0, rooms.Length);
            System.Array.Clear(subRooms, 0, subRooms.Length);
            DensityPerMille = 0;
            OpenLinks = 0;
            Sectors = 0;
        }

        internal void AddRooms(int areaIndex, int subIndex, int count)
        {
            if (areaIndex < 0 || areaIndex >= rooms.Length) return;

            rooms[areaIndex] += count;
            if (subIndex >= 0 && subIndex < MaxSubSections) subRooms[areaIndex * MaxSubSections + subIndex] += count;
        }
    }
}
