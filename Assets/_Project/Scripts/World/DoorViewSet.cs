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
        private readonly CoverMeshCache meshes = new CoverMeshCache();
        private readonly List<DoorView> active = new List<DoorView>();
        private readonly List<DoorView> alive = new List<DoorView>();
        private readonly Dictionary<ulong, DoorView> byId = new Dictionary<ulong, DoorView>();
        private readonly Dictionary<Collider, DoorView> byCollider = new Dictionary<Collider, DoorView>();
        private int stamp;

        public int ActiveCount => active.Count;

        /// <summary>Havuzdakilerle birlikte, yaratılmış kapı sayısı.</summary>
        public int AliveCount => alive.Count;

        public long Created => pool.Created;

        /// <summary>Kapıların o anki kilidi (M8: büyüme kaydı); null ise yalnızca sabit kilit.</summary>
        public IDoorLocks Locks { get; set; }

        public DoorViewSet(
            Transform parent, Material material, IStructureSource source, int worldSeed, DoorStateStore store,
            DoorModelSet models = null)
        {
            this.source = source;
            this.worldSeed = worldSeed;
            this.store = store;
            pool = new SimplePool<DoorView>(
                () =>
                {
                    var view = new DoorView(parent, material, meshes, models);
                    alive.Add(view);
                    foreach (Collider collider in view.AllColliders()) byCollider.Add(collider, view);
                    return view;
                },
                null,
                view => view.Release(),
                view =>
                {
                    alive.Remove(view);
                    foreach (Collider collider in view.AllColliders()) byCollider.Remove(collider);
                    view.Destroy();
                },
                MaxPooled, retainsPeak: true); // Kapı yoğun bölgede (lab katları) havuz en çok kullanılana kadar tutar.
        }

        public bool TryGet(Collider collider, out DoorView view) => byCollider.TryGetValue(collider, out view);

        public bool TryGet(ulong doorId, out DoorView view) => byId.TryGetValue(doorId, out view);

        /// <summary>Kapıyı havuza döndürür; sonraki Sync yeniden yerleştirir (arkası büyüyünce öbür çerçeve gelsin).</summary>
        public void Forget(ulong doorId)
        {
            if (!byId.TryGetValue(doorId, out DoorView view)) return;

            byId.Remove(doorId);
            active.Remove(view);
            pool.Release(view);
        }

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
            for (int i = 0; i < active.Count; i++) count += active[i].ActiveColliderCount;
            return count;
        }

        public void Destroy()
        {
            foreach (DoorView view in alive) view.Destroy();
            alive.Clear();
            meshes.Destroy();
        }

        private static bool IsInRange(StructureCell cell, in CellPortal portal, Vec3 eye, double horizontal, double vertical)
        {
            DoorPlacement.Get(cell, portal, out Vec3 origin, out _, out _, out _, out _);
            if (Math.Abs(origin.Y - eye.Y) > vertical) return false;

            return Math.Abs(origin.X - eye.X) <= horizontal && Math.Abs(origin.Z - eye.Z) <= horizontal;
        }

        private void Touch(StructureCell cell, int portalIndex)
        {
            CellPortal portal = cell.Portals[portalIndex];
            if (byId.TryGetValue(portal.DoorId, out DoorView view))
            {
                view.Stamp = stamp;

                // Sahibin hücresi kayıtta yenilendiyse görünüm güncel nesneyi tutsun (yer ve ölçü aynıdır).
                StructureCell owner = source.Current(worldSeed, view.Owner);
                if (!ReferenceEquals(owner, view.Owner))
                {
                    int index = owner.IndexOfSlot(view.Portal.Slot);
                    if (index >= 0) view.Rebind(owner, owner.Portals[index]);
                }

                return;
            }

            if (!portal.OwnsDoor && !TryFindOwner(ref cell, ref portal, portalIndex)) return;

            view = pool.Get();
            view.Place(cell, portal, store, PartnerDepth(cell, portal), Locks);
            view.Stamp = stamp;
            active.Add(view);
            byId.Add(portal.DoorId, view);
        }

        // Öbür hücrenin duvar kalınlığı (çerçevesi için); öbür taraf yoksa 0 (çerçeve yok).
        private double PartnerDepth(StructureCell owner, in CellPortal portal)
        {
            // Bağlantı sabit ya da büyüme kaydında olabilir (M8): ikisi de TryGetLinkedCell'den.
            int index = owner.IndexOfSlot(portal.Slot);
            if (index < 0 || !source.TryGetLinkedCell(worldSeed, owner, index, out StructureCell partner)) return 0.0;

            for (int i = 0; i < partner.Portals.Count; i++)
            {
                if (partner.Portals[i].DoorId == portal.DoorId) return DoorPlacement.Depth(partner, partner.Portals[i]);
            }

            return 0.0;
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
