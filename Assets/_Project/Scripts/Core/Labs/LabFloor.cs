using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Üretilmiş bir lab katı: hücreleri yerel sıralarıyla ve oda tipleri. Değişmez.</summary>
    public sealed class LabFloor
    {
        private readonly StructureCell[] byLocal;
        private readonly LabRoomKind[] kinds;
        private readonly StructureCell[] cells;

        public int Floor { get; }
        public LabDepartment Department { get; }

        /// <summary>Hücreler, yerel sıra artan.</summary>
        public IReadOnlyList<StructureCell> Cells => cells;

        public LabFloor(int floor, LabDepartment department, StructureCell[] byLocal, LabRoomKind[] kinds)
        {
            Floor = floor;
            Department = department;
            this.byLocal = byLocal;
            this.kinds = kinds;
            var list = new List<StructureCell>();
            foreach (StructureCell cell in byLocal)
            {
                if (cell != null) list.Add(cell);
            }

            cells = list.ToArray();
        }

        /// <summary>Yerel sıradaki hücre; yoksa null.</summary>
        public StructureCell AtLocal(int local) => local >= 0 && local < byLocal.Length ? byLocal[local] : null;

        /// <summary>Yerel sıradaki odanın tipi (oda değilse anlamsız).</summary>
        public LabRoomKind KindAt(int local) => kinds[local];
    }
}
