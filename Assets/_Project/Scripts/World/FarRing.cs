using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Pooling;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Uzak halka: yakın halkanın (tam detay + collider) ötesinde, sis bitene kadar görünen hücrelerin
    /// (chunk, hücre) parçaları LOD olarak, yalnızca çizilir. Korkuluk ve basamak gibi detaylar atlanır;
    /// merdiven düz rampa, zemin, kule ve duvarlar kalır. Portal görünürlüğüne uyar (yakın halkayla aynı liste).
    /// <para>
    /// Geçiş kuralı (delik ya da üst üste binme yok): yakın parça çizildiği anda aynı anahtarın uzak parçası
    /// kapanır; yakın halkadan çıkan parça, uzak karşılığı hazır olana kadar sökülmez (ChunkStreamer3D).
    /// </para>
    /// </summary>
    internal sealed class FarRing
    {
        private readonly WorldSettings settings;
        private readonly CellStreamingPlanner planner;
        private readonly Func<CellPart, bool> nearWillBuild;
        private readonly Func<CellPart, bool> isCoveredByNear;
        private readonly Func<ulong, StructureCell> findCell;
        private readonly Action<CellPart> onReady;
        private readonly Func<CellPart, bool> isInteriorReady;
        private readonly SimplePool<ChunkView3D> pool;
        private readonly List<ChunkView3D> alive = new List<ChunkView3D>();

        private readonly HashSet<CellPart> loaded = new HashSet<CellPart>();
        private readonly Dictionary<CellPart, ChunkView3D> views = new Dictionary<CellPart, ChunkView3D>();
        private readonly List<CellPart> queue = new List<CellPart>();
        private readonly List<CellPart> unloadList = new List<CellPart>();
        private readonly List<CellPart> covered = new List<CellPart>();
        private readonly List<StructureCell> noPrepared = new List<StructureCell>();
        private readonly Queue<ChunkView3D> releaseQueue = new Queue<ChunkView3D>();

        private readonly StructureGeometryBuilder geometryBuilder = new StructureGeometryBuilder();
        private readonly StructureGeometry geometry = new StructureGeometry();

        private ChunkView3D buildingView;
        private CellPart buildingPart;
        private bool hasBuildingPart;
        private int nextIndex;

        public ChunkStreamingPlanner3D Range => planner.Range;

        public int LoadedPartCount => loaded.Count - (hasBuildingPart ? 1 : 0);
        public int FilledPartCount => views.Count - (buildingView != null ? 1 : 0);
        public int QueuedPartCount => queue.Count - nextIndex;
        public bool IsIdle => QueuedPartCount == 0 && buildingView == null && releaseQueue.Count == 0;
        public double NextExpiry => planner.NextExpiry;
        public int ViewCount => alive.Count;
        public long ViewsCreated => pool.Created;

        /// <summary>Son TryDoOneStep'in yaptığı iş (ölçüm için).</summary>
        public string LastStepKind { get; private set; } = "";

        private readonly CellLayers layers;
        private readonly FloorPalette floors;

        public FarRing(
            WorldSettings settings, ChunkStreamingPlanner3D range, double graceSeconds,
            Func<CellPart, bool> nearWillBuild, Func<CellPart, bool> isCoveredByNear,
            Func<ulong, StructureCell> findCell, Action<CellPart> onReady, Func<CellPart, bool> isInteriorReady,
            Transform parent, Material wallMaterial, Material floorMaterial, Material ceilingMaterial, Bounds meshBounds, CellLayers layers, FloorPalette floors)
        {
            this.floors = floors;
            this.settings = settings;
            this.layers = layers;
            planner = new CellStreamingPlanner(settings, range, graceSeconds);
            this.nearWillBuild = nearWillBuild;
            this.isCoveredByNear = isCoveredByNear;
            this.findCell = findCell;
            this.onReady = onReady;
            this.isInteriorReady = isInteriorReady;
            pool = new SimplePool<ChunkView3D>(
                () =>
                {
                    var view = new ChunkView3D(
                        parent, wallMaterial, floorMaterial, ceilingMaterial, 0, meshBounds, false);
                    alive.Add(view);
                    return view;
                },
                null, null,
                view =>
                {
                    alive.Remove(view);
                    view.Destroy();
                },
                4096, retainsPeak: true); // Yakın havuz gibi: en çok kullanılana kadar tutar.
        }

        /// <summary>Son plana göre uzak halkanın bu hücreyi çizmek isteyip istemediği.</summary>
        public bool IsRendered(ulong cellId) => planner.GetTier(cellId) == CellTier.Rendered;

        /// <summary>Uzak parça kurulu ve çizilmeye hazır mı (boş parça da hazırdır)?</summary>
        public bool IsReady(CellPart part) => loaded.Contains(part) && !(hasBuildingPart && buildingPart.Equals(part));

        /// <summary>Bu parça uzak halkanın yükleme kutusunda ve hücresi görünüyor mu?</summary>
        public bool Wants(Chunk3Coord center, CellPart part) =>
            IsRendered(part.CellId) &&
            Math.Abs(part.Chunk.X - center.X) <= Range.LoadRadius &&
            Math.Abs(part.Chunk.Y - center.Y) <= Range.VerticalRadius &&
            Math.Abs(part.Chunk.Z - center.Z) <= Range.LoadRadius;

        public bool TryGetView(CellPart part, out ChunkView3D view) => views.TryGetValue(part, out view);

        public void GetViews(List<ChunkView3D> result) => result.AddRange(views.Values);

        /// <summary>
        /// Planı yeniler. Yakın halkanın kuracağı parça kuyruğa girmez; yakın halkanın kapladığı (çizdiği) kurulu
        /// parça, yakın yükleme kutusundaysa sökülür, değilse gizli bekler.
        /// </summary>
        public void Plan(Chunk3Coord center, List<StructureCell> rendered, double now)
        {
            planner.Plan(center, rendered, noPrepared, now, loaded, queue, unloadList);
            nextIndex = 0;
            // Sıra korunarak yerinde süzülür (RemoveAt uzun kuyrukta yavaştır).
            int kept = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                if (!nearWillBuild(queue[i])) queue[kept++] = queue[i];
            }

            queue.RemoveRange(kept, queue.Count - kept);

            for (int i = 0; i < unloadList.Count; i++) Unload(unloadList[i]);

            covered.Clear();
            foreach (CellPart part in loaded)
            {
                if (nearWillBuild(part) && isCoveredByNear(part)) covered.Add(part);
            }

            for (int i = 0; i < covered.Count; i++) Unload(covered[i]);
            UpdateShown();
        }

        /// <summary>Bütün parçaları bırakır; görünümler kare kare havuza döner.</summary>
        public void Clear()
        {
            queue.Clear();
            nextIndex = 0;
            covered.Clear();
            covered.AddRange(loaded);
            for (int i = 0; i < covered.Count; i++) Unload(covered[i]);
        }

        public void UpdateLayers()
        {
            foreach (ChunkView3D view in views.Values) view.SetLayer(layers.Of(view.Part.CellId));
        }

        /// <summary>Her görünümü kuralına göre açar ya da kapatır.</summary>
        public void UpdateShown()
        {
            foreach (ChunkView3D view in views.Values)
            {
                if (view != buildingView) view.SetShown(ShouldShow(view.Part));
            }
        }

        /// <summary>Yakın parça çizilmeye başladı: uzak karşılığı aynı karede kapanır (yakın kutudaysa sökülür).</summary>
        public void OnNearCovered(CellPart part)
        {
            if (!loaded.Contains(part)) return;

            if (nearWillBuild(part)) Unload(part);
            else if (views.TryGetValue(part, out ChunkView3D view) && view != buildingView) view.SetShown(false);
        }

        /// <summary>Yakın parça söküldü: uzak karşılığı hazırsa aynı karede açılır.</summary>
        public void OnNearReleased(CellPart part)
        {
            if (views.TryGetValue(part, out ChunkView3D view) && view != buildingView) view.SetShown(ShouldShow(part));
        }

        /// <summary>Bir iş adımı: yarım mesh'i yükler, sıradaki parçanın geometrisini kurar ya da bir görünümü geri verir.</summary>
        public bool TryDoOneStep()
        {
            if (buildingView != null)
            {
                Upload();
                LastStepKind = "uzak mesh";
                return true;
            }

            // İç dolgusu arka planda üretilen parça beklenir; sıradaki hazır olan kurulur.
            if (nextIndex < queue.Count && ChunkStreamer3D.MoveReadyToFront(queue, nextIndex, isInteriorReady))
            {
                BeginBuilding(queue[nextIndex++]);
                LastStepKind = "uzak geometri";
                return true;
            }

            if (releaseQueue.Count == 0) return false;
            LastStepKind = "uzak söküm";
            ChunkView3D released = releaseQueue.Dequeue();
            released.Release();
            pool.Release(released);
            return true;
        }

        public void Destroy()
        {
            foreach (ChunkView3D view in alive) view.Destroy();
            alive.Clear();
        }

        private bool ShouldShow(CellPart part) => IsRendered(part.CellId) && !isCoveredByNear(part);

        private void BeginBuilding(CellPart part)
        {
            loaded.Add(part);
            Aabb bounds = Chunk3Math.BoundsOf(settings, part.Chunk);
            geometryBuilder.Build(findCell(part.CellId), bounds, geometry, true);
            if (geometry.IsEmpty)
            {
                onReady(part);
                return;
            }

            var position = new Vector3((float)bounds.Min.X, (float)bounds.Min.Y, (float)bounds.Min.Z);
            buildingView = pool.Get();
            buildingView.Begin(part, position, false, layers.Of(part.CellId));
            if (floors != null) buildingView.SetFloor(floors.Of(part.CellId));
            views.Add(part, buildingView);
            buildingPart = part;
            hasBuildingPart = true;
        }

        private void Upload()
        {
            ChunkView3D view = buildingView;
            view.UploadRenderOnly(geometry);
            buildingView = null;
            hasBuildingPart = false;

            // Önce yakın halka bekleyen sökümünü yapar; sonra bu parça (artık kaplanmıyorsa) açılır.
            onReady(view.Part);
            view.SetShown(ShouldShow(view.Part));
        }

        private void Unload(CellPart part)
        {
            loaded.Remove(part);
            if (hasBuildingPart && buildingPart.Equals(part)) hasBuildingPart = false;
            if (!views.TryGetValue(part, out ChunkView3D view)) return;

            views.Remove(part);
            if (view == buildingView) buildingView = null;
            view.BeginRelease();
            releaseQueue.Enqueue(view);
        }
    }
}
