using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Pooling;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünen hücrelerin kapıları. Kapı iki hücrenin ortak malıdır: en az biri görünüyorsa sahnededir,
    /// böylece sahibi olan hücre yalnızca "hazır" durumdayken de öbür taraftan görülür ve yolu keser.
    /// Yalnızca gözün yükleme kutusundaki kapılar kurulur: 3 km'lik şaftın uzaktaki kapıları sahneye girmez.
    /// </summary>
    internal sealed class DoorViewSet
    {
        private const int MaxPooled = 64;

        private readonly IStructureSource source;
        private readonly int worldSeed;
        private readonly DoorStateStore store;
        private readonly SimplePool<DoorView> pool;
        private readonly List<DoorView> active = new List<DoorView>();
        private readonly List<DoorView> alive = new List<DoorView>();
        private readonly Dictionary<ulong, DoorView> byId = new Dictionary<ulong, DoorView>();
        private readonly Dictionary<Collider, DoorView> byCollider = new Dictionary<Collider, DoorView>();
        private int stamp;

        public int ActiveCount => active.Count;

        /// <summary>Havuzdakilerle birlikte, yaratılmış kapı sayısı.</summary>
        public int AliveCount => alive.Count;

        public long Created => pool.Created;

        public DoorViewSet(
            Transform parent, Material material, IStructureSource source, int worldSeed, DoorStateStore store)
        {
            this.source = source;
            this.worldSeed = worldSeed;
            this.store = store;
            pool = new SimplePool<DoorView>(
                () =>
                {
                    var view = new DoorView(parent, material);
                    alive.Add(view);
                    byCollider.Add(view.Trigger, view);
                    byCollider.Add(view.LeafCollider, view);
                    return view;
                },
                null,
                view => view.Release(),
                view =>
                {
                    alive.Remove(view);
                    byCollider.Remove(view.Trigger);
                    byCollider.Remove(view.LeafCollider);
                    view.Destroy();
                },
                MaxPooled, retainsPeak: true); // Kapı yoğun bölgede (lab katları) havuz en çok kullanılana kadar tutar.
        }

        public bool TryGet(Collider collider, out DoorView view) => byCollider.TryGetValue(collider, out view);

        public bool TryGet(ulong doorId, out DoorView view) => byId.TryGetValue(doorId, out view);

        /// <summary>Görünen hücrelerin eksik kapılarını ekler, artık gerekmeyenleri havuza döndürür.</summary>
        /// <param name="eye">Gözün konumu.</param>
        /// <param name="horizontal">Kapının göze en çok yatay uzaklığı (her eksende, metre).</param>
        /// <param name="vertical">Kapının eşiğinin göze en çok dikey uzaklığı (metre).</param>
        public void Sync(List<StructureCell> rendered, Vec3 eye, double horizontal, double vertical)
        {
            stamp++;
            for (int i = 0; i < rendered.Count; i++)
            {
                StructureCell cell = rendered[i];
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (cell.Portals[p].Kind == EdgeState.Door && IsInRange(cell, cell.Portals[p], eye, horizontal, vertical))
                    {
                        Touch(cell, p);
                    }
                }
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                DoorView view = active[i];
                if (view.Stamp == stamp) continue;

                active.RemoveAt(i);
                byId.Remove(view.DoorId);
                pool.Release(view);
            }
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < active.Count; i++) active[i].Tick(deltaTime);
        }

        public int CountColliders()
        {
            int count = 0;
            for (int i = 0; i < active.Count; i++) count += active[i].LeafCollider.enabled ? 2 : 1;
            return count;
        }

        public void Destroy()
        {
            foreach (DoorView view in alive) view.Destroy();
            alive.Clear();
        }

        private static bool IsInRange(StructureCell cell, in CellPortal portal, Vec3 eye, double horizontal, double vertical)
        {
            cell.Rooms[portal.RoomIndex].GetOpeningHeights(portal.Edge, out double sill, out _);
            if (Math.Abs(sill - eye.Y) > vertical) return false;

            Vec3 middle = cell.GetFootprint(portal.RoomIndex).OuterMiddle(portal.Edge);
            return Math.Abs(middle.X - eye.X) <= horizontal && Math.Abs(middle.Z - eye.Z) <= horizontal;
        }

        private void Touch(StructureCell cell, int portalIndex)
        {
            CellPortal portal = cell.Portals[portalIndex];
            if (byId.TryGetValue(portal.DoorId, out DoorView view))
            {
                view.Stamp = stamp;
                return;
            }

            if (!portal.OwnsDoor && !TryFindOwner(ref cell, ref portal, portalIndex)) return;

            view = pool.Get();
            view.Place(cell, portal, store);
            view.Stamp = stamp;
            active.Add(view);
            byId.Add(portal.DoorId, view);
        }

        // Kapı karşı hücrenin duvarındaysa o hücreyi ve oradaki portalı bulur.
        private bool TryFindOwner(ref StructureCell cell, ref CellPortal portal, int portalIndex)
        {
            if (!source.TryGetLinkedCell(worldSeed, cell, portalIndex, out StructureCell owner)) return false;

            for (int i = 0; i < owner.Portals.Count; i++)
            {
                if (owner.Portals[i].DoorId != portal.DoorId) continue;

                cell = owner;
                portal = owner.Portals[i];
                return true;
            }

            return false;
        }
    }
}
