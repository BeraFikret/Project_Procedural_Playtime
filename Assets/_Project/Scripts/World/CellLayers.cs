using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hücrelerin ışık katmanı (rendering layer 1-7): gölgesiz lamba yalnızca kendi hücresinin katmanını aydınlatır,
    /// duvardan sızmaz. Görünen ve kapı arkasında hazır hücreler sırayla boyanır: NearMeters'tan yakın iki hücre aynı
    /// katmanı almaz. Hücre görünür kaldıkça katmanı değişmez. Yalnızca görüntü; dünyaya etkisi yoktur.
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

            // Önce rengi duranlar, sonra yeniler (görünenler önce).
            cells.Clear();
            for (int i = 0; i < rendered.Count; i++) if (colors.ContainsKey(rendered[i].Id)) cells.Add(rendered[i]);
            for (int i = 0; i < prepared.Count; i++) if (colors.ContainsKey(prepared[i].Id)) cells.Add(prepared[i]);
            for (int i = 0; i < rendered.Count; i++) Paint(rendered[i]);
            for (int i = 0; i < prepared.Count; i++) Paint(prepared[i]);
        }

        // Yakında kullanılmayan ilk renk; hepsi kullanılıyorsa en uzakta kullanılan.
        private void Paint(StructureCell cell)
        {
            if (colors.ContainsKey(cell.Id)) return;

            for (int c = 0; c < Count; c++) nearest[c] = float.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                int color = colors[cells[i].Id];
                nearest[color] = Mathf.Min(nearest[color], Distance(cell.Bounds, cells[i].Bounds));
            }

            int best = 0;
            for (int c = 0; c < Count; c++)
            {
                if (nearest[c] > NearMeters)
                {
                    best = c;
                    break;
                }

                if (nearest[c] > nearest[best]) best = c;
            }

            colors.Add(cell.Id, best);
            cells.Add(cell);
        }

        public static float Distance(Aabb a, Aabb b)
        {
            float x = Gap(a.Min.X, a.Max.X, b.Min.X, b.Max.X), y = Gap(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y), z = Gap(a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z);
            return Mathf.Sqrt(x * x + y * y + z * z);
        }

        private static float Gap(double minA, double maxA, double minB, double maxB) => Mathf.Max(0f, (float)System.Math.Max(minA - maxB, minB - maxA));
    }
}
