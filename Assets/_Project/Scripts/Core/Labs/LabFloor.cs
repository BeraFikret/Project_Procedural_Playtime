using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Üretilmiş bir lab katı: hücreleri yerel sıralarıyla ve oda tipleri. Değişmez.</summary>
    public sealed class LabFloor
    {
        private readonly StructureCell[] byLocal;
        private readonly LabRoomType[] kinds;
        private readonly StructureCell[] cells;
        private readonly FurnitureSlot[] furniture;

        public int Floor { get; }
        public LabDepartmentType Department { get; }

        /// <summary>Hücreler, yerel sıra artan.</summary>
        public IReadOnlyList<StructureCell> Cells => cells;

        /// <summary>Kattaki bütün mobilya yuvaları (oda sırası). Her yuvanın gri kutusu hücresinin katılarında.</summary>
        public IReadOnlyList<FurnitureSlot> Furniture => furniture;

        public LabFloor(int floor, LabDepartmentType department, StructureCell[] byLocal, LabRoomType[] kinds,
            FurnitureSlot[] furniture = null)
        {
            Floor = floor;
            Department = department;
            this.byLocal = byLocal;
            this.kinds = kinds;
            this.furniture = furniture ?? new FurnitureSlot[0];
            var list = new List<StructureCell>();
            foreach (StructureCell cell in byLocal)
            {
                if (cell != null) list.Add(cell);
            }

            cells = list.ToArray();
        }

        /// <summary>Yerel sıradaki hücre; yoksa null.</summary>
        public StructureCell AtLocal(int local) => local >= 0 && local < byLocal.Length ? byLocal[local] : null;

        /// <summary>Yerel sıradaki odanın tipi; oda değilse null.</summary>
        public LabRoomType KindAt(int local) => kinds[local];
    }
}
