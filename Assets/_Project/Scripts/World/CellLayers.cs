using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hücrelerin ışık katmanı (rendering layer 1-7): gölgesiz lamba yalnızca kendi hücresinin katmanını aydınlatır,
    /// duvardan sızmaz. Görünen ve kapı arkasında hazır hücreler sırayla boyanır: NearMeters'tan yakın iki hücre aynı
    /// katmanı almaz. Görünen hücrenin katmanı durur; yalnızca yeni görünene renk kalmadığında bir komşusu başka renge geçer.
    /// Bekleyenler görünenlerden sonra boyanır ve yer açar. Yalnızca görüntü; dünyaya etkisi yoktur.
    /// </summary>
    internal sealed class CellLayers
    {
        public const float NearMeters = 12f;
        private const int Count = 7;

        private readonly Dictionary<ulong, int> colors = new Dictionary<ulong, int>();
        private readonly List<StructureCell> cells = new List<StructureCell>();
        private readonly HashSet<ulong> wanted = new HashSet<ulong>();
        private readonly List<ulong> gone = new List<ulong>();
        private readonly float[] nearest = new float[Count];
        private readonly HashSet<ulong> visible = new HashSet<ulong>();

        /// <summary>Hücrenin katmanı; listede değilse (çizilmiyorsa) kimliğinden.</summary>
        public uint Of(ulong cellId) => 1u << (1 + (colors.TryGetValue(cellId, out int color) ? color : (int)(Core.Hashing.WorldHash.Mix64(cellId) % Count)));

        public void Sync(List<StructureCell> rendered, List<StructureCell> prepared)
        {
            wanted.Clear();
            for (int i = 0; i < rendered.Count; i++) wanted.Add(rendered[i].Id);
            for (int i = 0; i < prepared.Count; i++) wanted.Add(prepared[i].Id);
            gone.Clear();
            foreach (ulong id in colors.Keys) if (!wanted.Contains(id)) gone.Add(id);
            for (int i = 0; i < gone.Count; i++) colors.Remove(gone[i]);

            // Sıra: görünür kalanlar, yeni görünenler, bekleyenler. Son ikisi eski rengini ancak çakışmıyorsa korur.
            cells.Clear();
            for (int i = 0; i < rendered.Count; i++) if (visible.Contains(rendered[i].Id) && colors.ContainsKey(rendered[i].Id)) cells.Add(rendered[i]);
            for (int i = 0; i < rendered.Count; i++) if (!visible.Contains(rendered[i].Id) || !colors.ContainsKey(rendered[i].Id)) Paint(rendered[i]);
            for (int i = 0; i < prepared.Count; i++) Paint(prepared[i]);
            visible.Clear();
            for (int i = 0; i < rendered.Count; i++) visible.Add(rendered[i].Id);
        }

        // Kendi rengi (boştaysa), yakında kullanılmayan ilk renk, bir komşunun boşaltabildiği renk; olmazsa en uzakta kullanılan.
        private void Paint(StructureCell cell)
        {
            FindNearest(cell, -1);
            int best = colors.TryGetValue(cell.Id, out int old) && nearest[old] > NearMeters ? old : Free();
            if (best < 0) best = MakeRoom(cell);
            if (best < 0)
            {
                FindNearest(cell, -1);
                best = 0;
                for (int c = 1; c < Count; c++) if (nearest[c] > nearest[best]) best = c;
            }

            colors[cell.Id] = best;
            cells.Add(cell);
        }

        private int Free()
        {
            for (int c = 0; c < Count; c++) if (nearest[c] > NearMeters) return c;
            return -1;
        }

        // Rengi yakında tek hücrede kullanılan ve o hücresi başka renge geçebilen renk; hücreyi geçirir.
        private int MakeRoom(StructureCell cell)
        {
            for (int c = 0; c < Count; c++)
            {
                int only = -1, users = 0;
                for (int i = 0; i < cells.Count && users < 2; i++)
                {
                    if (colors[cells[i].Id] != c || Distance(cell.Bounds, cells[i].Bounds) > NearMeters) continue;
                    only = i;
                    users++;
                }

                if (users != 1) continue;
                FindNearest(cells[only], only);
                int other = Free();
                if (other < 0) continue;

                colors[cells[only].Id] = other;
                return c;
            }

            return -1;
        }

        // Her rengin bu hücreye en yakın kullanımı (except: sayılmayan sıra).
        private void FindNearest(StructureCell cell, int except)
        {
            for (int c = 0; c < Count; c++) nearest[c] = float.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                if (i == except) continue;
                int color = colors[cells[i].Id];
                nearest[color] = Mathf.Min(nearest[color], Distance(cell.Bounds, cells[i].Bounds));
            }

        }

        public static float Distance(Aabb a, Aabb b)
        {
            float x = Gap(a.Min.X, a.Max.X, b.Min.X, b.Max.X), y = Gap(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y), z = Gap(a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z);
            return Mathf.Sqrt(x * x + y * y + z * z);
        }

        private static float Gap(double minA, double maxA, double minB, double maxB) => Mathf.Max(0f, (float)System.Math.Max(minA - maxB, minB - maxA));
    }
}
