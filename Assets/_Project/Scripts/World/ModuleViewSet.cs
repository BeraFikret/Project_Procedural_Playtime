using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünen modül hücrelerinin prefab içeriği (motorun kurduğu kabuğun içine). Modül başına bir örnek; görünmez
    /// olunca havuza döner. Yeni örnek karede en çok bir tane yaratılır (bütçe); havuzdan alma serbesttir.
    /// </summary>
    internal sealed class ModuleViewSet
    {
        // Hücre -> modül önbelleği bu boyu aşınca temizlenir.
        private const int MaxCachedCells = 4096;

        private readonly Transform parent;
        private readonly SiteStructureSource source;
        private readonly int worldSeed;
        private readonly ModuleLibrary library;
        private readonly Dictionary<ulong, ModulePlacement> byCell = new Dictionary<ulong, ModulePlacement>();
        private readonly Dictionary<ModulePlacement, GameObject> active = new Dictionary<ModulePlacement, GameObject>();
        private readonly Dictionary<string, Stack<GameObject>> pool = new Dictionary<string, Stack<GameObject>>();
        private readonly HashSet<ModulePlacement> wanted = new HashSet<ModulePlacement>();
        private readonly List<ModulePlacement> pending = new List<ModulePlacement>();
        private readonly List<ModulePlacement> released = new List<ModulePlacement>();

        public ModuleViewSet(Transform parent, SiteStructureSource source, int worldSeed, ModuleLibrary library)
        {
            this.parent = parent;
            this.source = source;
            this.worldSeed = worldSeed;
            this.library = library;
        }

        /// <summary>Yaratılan örnekler (havuzdakiler dahil).</summary>
        public int InstanceCount { get; private set; }

        public int ActiveCount => active.Count;

        public long Created { get; private set; }

        public bool TryGetInstance(ModulePlacement placement, out GameObject instance) => active.TryGetValue(placement, out instance);

        /// <summary>Görünen hücrelerin modüllerini işaretler; görünmeyenleri havuza döndürür.</summary>
        public void Sync(List<StructureCell> rendered)
        {
            if (library == null) return;

            wanted.Clear();
            if (byCell.Count > MaxCachedCells) byCell.Clear();
            for (int i = 0; i < rendered.Count; i++)
            {
                StructureCell cell = rendered[i];
                if (!byCell.TryGetValue(cell.Id, out ModulePlacement placement))
                {
                    source.TryGetModule(worldSeed, cell, out placement);
                    byCell.Add(cell.Id, placement);
                }

                if (placement != null) wanted.Add(placement);
            }

            released.Clear();
            foreach (KeyValuePair<ModulePlacement, GameObject> pair in active)
            {
                if (!wanted.Contains(pair.Key)) released.Add(pair.Key);
            }

            foreach (ModulePlacement placement in released)
            {
                GameObject instance = active[placement];
                active.Remove(placement);
                instance.SetActive(false);
                PoolOf(placement.Module.Id).Push(instance);
            }

            pending.Clear();
            foreach (ModulePlacement placement in wanted)
            {
                if (!active.ContainsKey(placement)) pending.Add(placement);
            }
        }

        /// <summary>Bekleyenleri yerleştirir: havuzdan olanlar hemen, yeni örnek karede bir tane.</summary>
        public void Tick()
        {
            bool created = false;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                ModulePlacement placement = pending[i];
                Stack<GameObject> stack = PoolOf(placement.Module.Id);
                GameObject instance;
                if (stack.Count > 0)
                {
                    instance = stack.Pop();
                }
                else
                {
                    if (created) continue;
                    if (!library.TryGetAsset(placement.Module.Id, out ModuleAsset asset) || asset.Prefab == null)
                    {
                        pending.RemoveAt(i);
                        continue;
                    }

                    instance = Object.Instantiate(asset.Prefab, parent, false);
                    instance.name = placement.Module.Id;
                    foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = uint.MaxValue; // Gölgesiz lambalar da aydınlatsın.
                    created = true;
                    InstanceCount++;
                    Created++;
                }

                // Core çeyrek turu (x, z) -> (-z, x): Unity'de Y çevresinde -90°.
                Core.Geometry.Vec3 pivot = placement.PivotMeters;
                instance.transform.SetPositionAndRotation(
                    new Vector3((float)pivot.X, (float)pivot.Y, (float)pivot.Z), Quaternion.Euler(0f, -90f * placement.QuarterTurns, 0f));
                instance.SetActive(true);
                active.Add(placement, instance);
                pending.RemoveAt(i);
            }
        }

        public void Destroy()
        {
            foreach (GameObject instance in active.Values) Object.Destroy(instance);
            foreach (Stack<GameObject> stack in pool.Values)
            {
                foreach (GameObject instance in stack) Object.Destroy(instance);
            }

            active.Clear();
            pool.Clear();
        }

        private Stack<GameObject> PoolOf(string id)
        {
            if (!pool.TryGetValue(id, out Stack<GameObject> stack))
            {
                stack = new Stack<GameObject>();
                pool.Add(id, stack);
            }

            return stack;
        }
    }
}
