using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hücrenin ~8 m'lik bir dilimindeki yanan lambalar. Uzakta (70 m'den sonra) hepsi Merged'in yerinde tek ışıktır;
    /// gücü üyelerin toplamıdır. Lambası yanmayan dilim hiç oluşmaz: karanlık kalır.
    /// </summary>
    internal sealed class LampSlice
    {
        private LampSlice(LampSource[] members, LampSource merged, Bounds cell)
        {
            Cell = cell;
            Members = members;
            Merged = merged;
        }

        public LampSource[] Members { get; }

        /// <summary>Lambaların hücresi.</summary>
        public Bounds Cell { get; }

        /// <summary>Üyelerin güçle ağırlıklı ortası ve ortalama yönü (Steady/Flickering: toplam).</summary>
        public LampSource Merged { get; }

        /// <summary>sources'ı hücre içinde size metrelik küplere ayırır (dilimler hücrenin köşesinden sayılır).</summary>
        public static LampSlice[] Split(LampSource[] sources, Bounds cell, float size)
        {
            var groups = new SortedDictionary<int, List<LampSource>>();
            Vector3Int counts = Vector3Int.Max(Vector3Int.one, Vector3Int.RoundToInt(cell.size / size));
            int own = -1;
            foreach (LampSource s in sources)
            {
                // Projektör ve fan başka ışıkla birleşmez: biçimleri ayrıdır.
                if (s.Kind > KitLampKind.Bulb)
                {
                    groups.Add(own--, new List<LampSource> { s });
                    continue;
                }

                Vector3 t = s.Position - cell.min;
                int key = 0;
                for (int axis = 0; axis < 3; axis++)
                {
                    int i = Mathf.Clamp((int)(t[axis] / Mathf.Max(0.01f, cell.size[axis]) * counts[axis]), 0, counts[axis] - 1);
                    key = key * counts[axis] + i;
                }

                if (!groups.TryGetValue(key, out List<LampSource> group)) groups.Add(key, group = new List<LampSource>());
                group.Add(s);
            }

            var result = new List<LampSlice>();
            foreach (List<LampSource> group in groups.Values) result.Add(new LampSlice(group.ToArray(), Merge(group), cell));
            return result.ToArray();
        }

        private static LampSource Merge(List<LampSource> group)
        {
            LampSource first = group[0];
            if (group.Count == 1) return first;

            Vector3 position = Vector3.zero, direction = Vector3.zero;
            float steady = 0f, flickering = 0f;
            foreach (LampSource s in group)
            {
                float power = s.Steady + s.Flickering;
                position += s.Position * power;
                direction += s.Direction * power;
                steady += s.Steady;
                flickering += s.Flickering;
            }

            direction = direction.magnitude > 0.3f * (steady + flickering) ? direction.normalized : Vector3.down;
            return new LampSource(Core.Hashing.WorldHash.Mix64(first.Id ^ 0x51CEUL), first.CellId, position / (steady + flickering), direction, first.Height, steady, flickering,
                first.Phase, first.Tint, first.IsPair);
        }
    }
}
