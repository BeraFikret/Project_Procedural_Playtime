using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Pooling;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using Unity.Jobs;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Yapı hattının akışı: hedefin çevresindeki 3B chunk'ları kurar, uzaklaşanları havuza döndürür.
    /// Boş chunk yalnızca "yüklü" diye işaretlenir, sahnede hiçbir şeyi olmaz.
    /// <para>
    /// Dolu chunk'ın fazları: (1) yapı sorgusu + geometri, (2) mesh yükleme, (3) fizik hazırlığı (arka planda),
    /// (4) collider'ı açma. Ana iş parçacığındaki fazlar kare başına bütçeyle sınırlıdır.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ChunkStreamer3D : WorldStreamerBase
    {
        [SerializeField] private Transform target;
        [SerializeField] private int worldSeed = 12345;
        [Tooltip("Yatayda, her yönde yüklü tutulacak chunk sayısı (64 m).")]
        [SerializeField] private int loadRadius = 3;
        [Tooltip("Yukarıda ve aşağıda yüklü tutulacak chunk sayısı (32 m).")]
        [SerializeField] private int verticalRadius = 1;
        [Tooltip("Chunk, yükleme yarıçapından bu kadar daha uzaklaşınca boşaltılır.")]
        [SerializeField] private int unloadMargin = 1;
        [Tooltip("Kurma ve sökmeye kare başına ayrılan süre (milisaniye).")]
        [SerializeField] private float buildBudgetMs = 2f;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material ceilingMaterial;

        private readonly WorldSettings settings = WorldSettings.Default;

        // GEÇİCİ kaynak; M4b'de site sistemiyle değişecek.
        private readonly IStructureSource source = new PlaceholderStructureSource();

        private readonly HashSet<Chunk3Coord> loadedCoords = new HashSet<Chunk3Coord>();
        private readonly Dictionary<Chunk3Coord, ChunkView3D> views = new Dictionary<Chunk3Coord, ChunkView3D>();
        private readonly List<Chunk3Coord> loadQueue = new List<Chunk3Coord>();
        private readonly List<Chunk3Coord> unloadList = new List<Chunk3Coord>();
        private readonly List<ChunkView3D> baking = new List<ChunkView3D>();
        private readonly Queue<ChunkView3D> releaseQueue = new Queue<ChunkView3D>();

        // Yaşayan bütün görünümler; kapanışta mesh'leri yok etmek için.
        private readonly List<ChunkView3D> alive = new List<ChunkView3D>();

        private readonly List<PrismRoom> rooms = new List<PrismRoom>();
        private readonly StructureGeometryBuilder geometryBuilder = new StructureGeometryBuilder();
        private readonly StructureGeometry geometry = new StructureGeometry();
        private readonly RoomFootprint footprint = new RoomFootprint();

        private ChunkStreamingPlanner3D planner;
        private SimplePool<ChunkView3D> pool;
        private RoomTour tour;

        // Geometrisi hazır, mesh'i henüz yüklenmemiş görünüm.
        private ChunkView3D buildingView;
        private int nextLoadIndex;

        public override int LoadRadius => loadRadius;
        public override float ChunkWorldSize => (float)settings.ChunkWorldSizeMeters;
        public int VerticalRadius => verticalRadius;

        /// <summary>Hedefin bulunduğu chunk.</summary>
        public Chunk3Coord TargetChunk { get; private set; }

        /// <summary>Kurulumu biten chunk'lar (boşlar dahil).</summary>
        public int LoadedChunkCount => loadedCoords.Count - BuildingChunkCount;

        /// <summary>Kurulumu biten, içinde geometri olan chunk'lar.</summary>
        public int FilledChunkCount => views.Count - BuildingChunkCount;

        /// <summary>Mesh'i ya da fiziği hazırlanan chunk'lar.</summary>
        public int BuildingChunkCount => baking.Count + (buildingView != null ? 1 : 0);

        public int QueuedChunkCount => loadQueue.Count - nextLoadIndex;
        public int ReleasingChunkCount => releaseQueue.Count;

        /// <summary>Bekleyen hiçbir kurma ve sökme işi yok.</summary>
        public bool IsIdle => BuildingChunkCount == 0 && QueuedChunkCount == 0 && releaseQueue.Count == 0;

        public long ViewsCreated => pool != null ? pool.Created : 0;
        public long ViewsReused => pool != null ? pool.Reused : 0;

        /// <summary>Akışın yarattığı GameObject'ler (havuzda bekleyenler dahil).</summary>
        public int GameObjectCount => pool != null ? 1 + alive.Count * ChunkView3D.GameObjectsPerView : 0;

        /// <summary>Son karede ana iş parçacığında kurma ve sökmeye harcanan süre (milisaniye).</summary>
        public float LastBuildMs { get; private set; }

        /// <summary>Arka plandaki fizik hazırlığının toplam süresi ve chunk sayısı.</summary>
        public double TotalBakeMs { get; private set; }

        public int BakedChunkCount { get; private set; }

        /// <summary>Spawn odasının ortasında, ayakta duruş yüksekliği.</summary>
        public static Vector3 SpawnPosition => StandingPosition(PlaceholderStructureSource.SpawnRoom);

        /// <summary>
        /// Ayarları koddan verir (testler ve sahne kurulum script'i için). Awake'ten önce çağrılmalıdır.
        /// </summary>
        public void Configure(
            Transform target, int worldSeed, int loadRadius, int verticalRadius, int unloadMargin, float buildBudgetMs,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: Configure, Awake'ten önce çağrılmalı.", this);
                return;
            }

            this.target = target;
            this.worldSeed = worldSeed;
            this.loadRadius = loadRadius;
            this.verticalRadius = verticalRadius;
            this.unloadMargin = unloadMargin;
            this.buildBudgetMs = buildBudgetMs;
            this.wallMaterial = wallMaterial;
            this.floorMaterial = floorMaterial;
            this.ceilingMaterial = ceilingMaterial;
            ClampSettings();
        }

        /// <summary>Chunk yüklü mü (kurulmakta olan ve boş olanlar dahil)?</summary>
        public bool IsTracked(Chunk3Coord coord) => loadedCoords.Contains(coord);

        /// <summary>Kurulan ya da hazır, dolu chunk'ın görünümü. Boş chunk'ta false döner.</summary>
        public bool TryGetChunkView(Chunk3Coord coord, out ChunkView3D view) => views.TryGetValue(coord, out view);

        /// <summary>Açık collider sayısı (boş mesh'in collider'ı kapalıdır).</summary>
        public int CountActiveColliders()
        {
            int count = 0;
            foreach (ChunkView3D view in views.Values)
            {
                if (view.WallCollider.enabled) count++;
                if (view.PlateCollider.enabled) count++;
            }

            return count;
        }

        /// <summary>Sahnede çizilen (boş olmayan) mesh sayısı.</summary>
        public int CountActiveMeshes()
        {
            int count = 0;
            foreach (ChunkView3D view in views.Values)
            {
                if (view.HasWalls) count++;
                if (view.HasPlates) count++;
            }

            return count;
        }

        /// <summary>Hedefin içinde durduğu oda (varsa).</summary>
        public bool TryGetTargetRoom(out PrismRoom room)
        {
            room = default;
            if (target == null) return false;

            Vector3 position = target.position;
            var point = new Vec3(position.x, position.y, position.z);
            source.Query(worldSeed, new Aabb(point, point + new Vec3(0.01, 0.01, 0.01)), rooms);
            for (int i = 0; i < rooms.Count; i++)
            {
                double above = position.y - rooms[i].FloorYMeters;
                if (above < 0.0 || above > rooms[i].HeightMeters) continue;

                footprint.Compute(rooms[i]);
                if (!footprint.ContainsInner(position.x, position.z)) continue;
                room = rooms[i];
                return true;
            }

            return false;
        }

        /// <summary>
        /// Hata ayıklama: hedefi yakından uzağa sıradaki odaya ışınlar. Zemini olmayan borular atlanır.
        /// </summary>
        public bool TryTeleportToNextRoom(out PrismRoom room)
        {
            room = default;
            if (pool == null || target == null) return false;

            Vector3 position = target.position;
            if (!tour.TryGetNext(new Vec3(position.x, position.y, position.z), out room)) return false;
            TeleportTarget(StandingPosition(room));
            return true;
        }

        /// <summary>
        /// Hedefi taşır, hızını sıfırlar ve yakın çevresini tek seferde kurar; o karede kısa bir takılma olabilir.
        /// </summary>
        public void TeleportTarget(Vector3 position)
        {
            if (pool == null || target == null) return;

            Move(target, position);
            TargetChunk = ChunkAt(position);
            Replan();
            BuildNeighborhoodNow();
        }

        /// <summary>Odanın ortasında ayakta duruş noktası.</summary>
        public static Vector3 StandingPosition(PrismRoom room) => new Vector3(
            (float)StructureUnits.ToMeters(room.CenterX),
            (float)room.FloorYMeters + TargetHeightAboveFloor,
            (float)StructureUnits.ToMeters(room.CenterZ));

        private void OnValidate()
        {
            ClampSettings();
        }

        private void Awake()
        {
            if (target == null)
            {
                Debug.LogError("ChunkStreamer3D: Target atanmamış.", this);
                enabled = false;
                return;
            }

            ClampSettings();
            planner = new ChunkStreamingPlanner3D(loadRadius, verticalRadius, unloadMargin);
            tour = new RoomTour(source, worldSeed);
            CreatePool();

            TargetChunk = ChunkAt(target.position);
            Replan();
            BuildNeighborhoodNow();
        }

        private void OnDestroy()
        {
            foreach (ChunkView3D view in alive) view.Destroy();
            alive.Clear();
        }

        private void Update()
        {
            LastBuildMs = 0f;
            if (target == null) return;

            // GEÇİCİ düşme güvenliği: dünyanın altına düşen oyuncu başlangıca döner.
            if (target.position.y < settings.FallResetY)
            {
                TeleportTarget(SpawnPosition);
                return;
            }

            Chunk3Coord current = ChunkAt(target.position);
            if (current != TargetChunk)
            {
                TargetChunk = current;
                Replan();
            }

            if (!IsIdle) WorkWithinBudget();
        }

        private void CreatePool()
        {
            Transform chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(transform, false);

            float side = (float)settings.ChunkWorldSizeMeters;
            float height = (float)settings.ChunkHeightMeters;
            var bounds = new Bounds();
            bounds.SetMinMax(Vector3.zero, new Vector3(side, height, side));
            int groundLayer = FindGroundLayer();

            // Aynı anda yüklü kalabilecek en fazla chunk; pratikte çok daha azı doludur.
            int horizontal = 2 * (loadRadius + unloadMargin) + 1;
            int vertical = 2 * (verticalRadius + unloadMargin) + 1;
            pool = new SimplePool<ChunkView3D>(
                () =>
                {
                    var view = new ChunkView3D(
                        chunkRoot, wallMaterial, floorMaterial, ceilingMaterial, groundLayer, bounds);
                    alive.Add(view);
                    return view;
                },
                null, null,
                view =>
                {
                    alive.Remove(view);
                    view.Destroy();
                },
                horizontal * horizontal * vertical);
        }

        private Chunk3Coord ChunkAt(Vector3 position) => Chunk3Math.FromWorld(settings, position.x, position.y, position.z);

        // Yükleme kuyruğunu yeniler, uzakta kalanları bırakır. Yarım kalmış kurulumlar iptal edilir.
        private void Replan()
        {
            planner.Plan(TargetChunk, loadedCoords, loadQueue, unloadList);
            nextLoadIndex = 0;
            for (int i = 0; i < unloadList.Count; i++)
            {
                Chunk3Coord coord = unloadList[i];
                loadedCoords.Remove(coord);
                if (!views.TryGetValue(coord, out ChunkView3D view)) continue; // Boş chunk.

                views.Remove(coord);
                if (view == buildingView) buildingView = null;
                else if (view.State == ChunkViewState.Building) baking.Remove(view);

                view.BeginRelease();
                releaseQueue.Enqueue(view);
            }
        }

        // Hedefin chunk'ını ve çevresini bu karede bitirir; oyuncu ilk fizik adımında boşluğa düşmez.
        private void BuildNeighborhoodNow()
        {
            if (buildingView != null) UploadBuilding();

            // Kuyruk halka halka sıralıdır; yakın olanlar baştadır. Hepsinin fiziği paralel hazırlanır.
            while (nextLoadIndex < loadQueue.Count && IsNear(loadQueue[nextLoadIndex]))
            {
                BeginBuilding(loadQueue[nextLoadIndex++]);
                if (buildingView != null) UploadBuilding();
            }

            JobHandle.ScheduleBatchedJobs();
            for (int i = baking.Count - 1; i >= 0; i--)
            {
                if (IsNear(baking[i].Coord)) FinishBaking(i);
            }
        }

        private bool IsNear(Chunk3Coord coord) =>
            Mathf.Abs(coord.X - TargetChunk.X) <= 1 && Mathf.Abs(coord.Y - TargetChunk.Y) <= 1 &&
            Mathf.Abs(coord.Z - TargetChunk.Z) <= 1;

        private void WorkWithinBudget()
        {
            long start = Stopwatch.GetTimestamp();
            double elapsedMs;
            bool worked;

            // do-while: bütçe ne kadar küçük olursa olsun her karede en az bir adım denenir.
            do
            {
                worked = TryDoOneStep();
                elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }
            while (worked && elapsedMs < buildBudgetMs);

            JobHandle.ScheduleBatchedJobs();
            LastBuildMs = (float)elapsedMs;
        }

        // Öncelik: hazır collider'lar, yarım mesh, sıradaki chunk, sonra sökme. Yalnızca arka plan işi
        // bekleniyorsa false döner; ana iş parçacığı beklemez.
        private bool TryDoOneStep()
        {
            for (int i = 0; i < baking.Count; i++)
            {
                if (!baking[i].IsBakeCompleted) continue;
                FinishBaking(i);
                return true;
            }

            if (buildingView != null)
            {
                UploadBuilding();
                return true;
            }

            if (nextLoadIndex < loadQueue.Count)
            {
                BeginBuilding(loadQueue[nextLoadIndex++]);
                return true;
            }

            if (releaseQueue.Count == 0 || !releaseQueue.Peek().IsBakeCompleted) return false;
            ChunkView3D view = releaseQueue.Dequeue();
            view.Release();
            pool.Release(view);
            return true;
        }

        private void BeginBuilding(Chunk3Coord coord)
        {
            loadedCoords.Add(coord);
            Aabb bounds = Chunk3Math.BoundsOf(settings, coord);
            source.Query(worldSeed, bounds, rooms);
            if (rooms.Count == 0) return;

            geometryBuilder.Build(rooms, bounds, geometry);
            if (geometry.IsEmpty) return;

            // Core double kullanır; float'a dönüşüm yalnızca burada, sahneye koyarken yapılır.
            buildingView = pool.Get();
            buildingView.Begin(coord, new Vector3((float)bounds.Min.X, (float)bounds.Min.Y, (float)bounds.Min.Z));
            views.Add(coord, buildingView);
        }

        private void UploadBuilding()
        {
            buildingView.UploadAndStartBake(geometry);
            baking.Add(buildingView);
            buildingView = null;
        }

        private void FinishBaking(int index)
        {
            ChunkView3D view = baking[index];
            baking.RemoveAt(index);
            view.FinishBake();
            TotalBakeMs += view.BakeMs;
            BakedChunkCount++;
        }

        private void ClampSettings()
        {
            loadRadius = Mathf.Clamp(loadRadius, 1, 16);
            verticalRadius = Mathf.Clamp(verticalRadius, 0, 8);
            unloadMargin = Mathf.Clamp(unloadMargin, 0, 16);
            buildBudgetMs = Mathf.Max(0f, buildBudgetMs);
        }
    }
}
