using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kayıttan kurulan sektör durumu: plan (değişmez) ve ihtiyaç listesinden düşülenler. Sayılar yalnızca kayıt
    /// satırları sırayla uygulanınca değişir; aynı kayıt aynı durumu verir.
    /// </summary>
    public sealed class FacilitySector
    {
        private readonly int[] floorRooms;
        private readonly bool[] floorBuilt;

        public FacilitySector(FacilitySectorPlan plan, FacilityArea area, int index)
        {
            Plan = plan;
            Area = area;
            Index = index;
            floorRooms = new int[plan.Floors];
            floorBuilt = new bool[plan.Floors];
        }

        public FacilitySectorPlan Plan { get; }
        public FacilityArea Area { get; }

        /// <summary>Kurulma sırası (kayıt sırası).</summary>
        public int Index { get; }

        public ulong Id => Plan.Id;

        /// <summary>Koridorlarının kesiti (DESIGN.md bölüm 25). Kurulurken kayıttaki durumdan hesaplanır; kayda yazılmaz.</summary>
        public CorridorProfile Profile { get; internal set; } = CorridorProfile.Plain;

        /// <summary>Eski Lojistik hattı mı (sığınak kesitli)?</summary>
        public bool IsOld => Profile != CorridorProfile.Plain;

        /// <summary>Kapısı açılmış oda sayısı (oda ve destekli oda kapıları; destek odası sayılmaz).</summary>
        public int RoomsAssigned { get; internal set; }
        public int SupportAssigned { get; internal set; }
        public bool HubBuilt { get; internal set; }
        public int LinksBuilt { get; internal set; }
        public int Loops { get; internal set; }

        /// <summary>Hazır modüllerin bu sektördeki sayısı (maxPerSite sektör başına okunur).</summary>
        public Dictionary<string, int> Modules { get; } = new Dictionary<string, int>();

        public int RoomsAssignedOnFloor(int floor) => floor >= 0 && floor < floorRooms.Length ? floorRooms[floor] : 0;

        public bool FloorBuilt(int floor) => floor >= 0 && floor < floorBuilt.Length && floorBuilt[floor];

        public int RoomsLeftOnFloor(int floor) => System.Math.Max(0, Plan.RoomsOnFloor(floor) - RoomsAssignedOnFloor(floor));

        internal void AddRooms(int floor, int count)
        {
            RoomsAssigned += count;
            if (floor >= 0 && floor < floorRooms.Length) floorRooms[floor] += count;
        }

        internal void MarkFloor(int floor)
        {
            if (floor >= 0 && floor < floorBuilt.Length) floorBuilt[floor] = true;
        }

        public override string ToString() => $"{Area?.Name} #{Index} ({Plan.Rooms} oda, {Plan.Floors} kat)";
    }
}
