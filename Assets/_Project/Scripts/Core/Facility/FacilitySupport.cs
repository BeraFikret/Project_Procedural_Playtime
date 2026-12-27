using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kayıttan kurulan bir taşıyıcı ayak (DESIGN.md bölüm 19): önce planlanmıştır (yaklaşma galerisinin uzak kapısının
    /// arkasında hacmi parseldir), o kapı açılınca kurulur. Merkez ve kutu kök çerçevede (1/16 m). Kapılar yukarıdan
    /// aşağıya; giriş Layout.Entry. sıradadır.
    /// </summary>
    public sealed class FacilitySupport
    {
        private readonly List<ulong> doors = new List<ulong>();
        private readonly List<int> doorY = new List<int>();

        public FacilitySupport(int index, ulong entryDoor, ulong sector, FacilitySupportLayout layout, int centerX, int centerZ, in GridBox box)
        {
            Index = index;
            EntryDoor = entryDoor;
            Sector = sector;
            Layout = layout;
            CenterX = centerX;
            CenterZ = centerZ;
            Box = box;
        }

        /// <summary>Ayakların kayıttaki sırası.</summary>
        public int Index { get; }

        /// <summary>Yaklaşma galerisinin uzak kapısı (ayağın giriş soketi).</summary>
        public ulong EntryDoor { get; }

        /// <summary>Yaklaşma galerisinin açıldığı sektör (ayağın alanı onun alanıdır).</summary>
        public ulong Sector { get; }

        public FacilitySupportLayout Layout { get; }
        public int CenterX { get; }
        public int CenterZ { get; }
        public GridBox Box { get; }

        /// <summary>Kurulmuş mu (giriş kapısı açıldı)? Değilse hacmi parseldir.</summary>
        public bool IsBuilt => PieceIndex >= 0;

        public int PieceIndex { get; private set; } = -1;

        /// <summary>Kapıların soket kimlikleri ve eşik yükseklikleri (kurulunca; yukarıdan aşağıya).</summary>
        public IReadOnlyList<ulong> Doors => doors;
        public IReadOnlyList<int> DoorY => doorY;

        internal void MarkBuilt(int pieceIndex, IReadOnlyList<ulong> ids, IReadOnlyList<int> ys)
        {
            PieceIndex = pieceIndex;
            doors.Clear();
            doorY.Clear();
            doors.AddRange(ids);
            doorY.AddRange(ys);
        }

        /// <summary>Kapının sırası (yoksa -1).</summary>
        public int DoorIndex(ulong id) => doors.IndexOf(id);

        /// <summary>Merkezler arası yatay uzaklığın karesi (1/16 m).</summary>
        public long DistanceSquared(int x, int z)
        {
            long dx = x - CenterX, dz = z - CenterZ;
            return dx * dx + dz * dz;
        }

        public override string ToString() => $"{Layout} @ ({CenterX / 16.0:F0}, {CenterZ / 16.0:F0}){(IsBuilt ? string.Empty : " (planlı)")}";
    }
}
