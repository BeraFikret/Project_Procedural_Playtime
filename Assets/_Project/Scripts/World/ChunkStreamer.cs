using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Pooling;
using ProjectProceduralPlaytime.Core.Streaming;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hedefin (oyuncunun) çevresindeki chunk'ları kurar, uzaklaşanları havuza döndürür.
    /// İş küçük adımlara bölünür ve kare başına süre bütçesiyle sınırlanır.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ChunkStreamer : MonoBehaviour
    {
        private const string GroundLayerName = "Ground";

        // Oyuncunun chunk'ı + 8 komşusu. Uzaklığa göre sıralı planın ilk 9 elemanı tam olarak budur.
        private const int InitialChunkCount = 9;

        [SerializeField] private Transform target;
        [SerializeField] private int worldSeed = 12345;
        [Tooltip("Oyuncunun her yönünde yüklü tutulacak chunk sayısı.")]
        [SerializeField] private int loadRadius = 3;
        [Tooltip("Chunk, yükleme yarıçapından bu kadar daha uzaklaşınca boşaltılır.")]
        [SerializeField] private int unloadMargin = 1;
        [Tooltip("Kurma ve sökmeye kare başına ayrılan süre (milisaniye).")]
        [SerializeField] private float buildBudgetMs = 2f;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material ceilingMaterial;
        [Tooltip("Havuzda boşta tutulacak en fazla duvar; fazlası yok edilir.")]
        [SerializeField] private int wallPoolMaxRetained = 3000;
        [SerializeField] private int cacheCapacity = 128;

        private readonly WorldSettings settings = WorldSettings.Default;

        // Kurulan ve hazır chunk'lar. loadedCoords, planlayıcı için aynı anahtarları tutar.
        private readonly Dictionary<ChunkCoord, ChunkView> views = new Dictionary<ChunkCoord, ChunkView>();
        private readonly HashSet<ChunkCoord> loadedCoords = new HashSet<ChunkCoord>();

        private readonly List<ChunkCoord> loadQueue = new List<ChunkCoord>();
        private readonly List<ChunkCoord> unloadList = new List<ChunkCoord>();
        private readonly Queue<ChunkView> releaseQueue = new Queue<ChunkView>();

        private ChunkStreamingPlanner planner;
        private ChunkDataCache cache;
        private ChunkObjectPools pools;
        private SimplePool<ChunkView> viewPool;
        private ChunkView buildingView;
        private int nextLoadIndex;

        public int LoadRadius => loadRadius;
        public int UnloadMargin => unloadMargin;

        /// <summary>Chunk'ın bir kenarının uzunluğu (metre).</summary>
        public float ChunkWorldSize => (float)settings.ChunkWorldSizeMeters;

        /// <summary>Tamamen kurulmuş chunk sayısı.</summary>
        public int LoadedChunkCount { get; private set; }

        /// <summary>Şu an kurulmakta olan chunk sayısı (0 ya da 1).</summary>
        public int BuildingChunkCount => buildingView != null ? 1 : 0;

        /// <summary>Kurulmayı bekleyen chunk sayısı.</summary>
        public int QueuedChunkCount => loadQueue.Count - nextLoadIndex;

        /// <summary>Sökülmeyi bekleyen ya da sökülen chunk sayısı.</summary>
        public int ReleasingChunkCount => releaseQueue.Count;

        /// <summary>Bekleyen hiçbir kurma ve sökme işi yok.</summary>
        public bool IsIdle => buildingView == null && QueuedChunkCount == 0 && releaseQueue.Count == 0;

        public int ActiveWallCount => pools != null ? pools.Walls.ActiveCount : 0;
        public int InactiveWallCount => pools != null ? pools.Walls.InactiveCount : 0;
        public long WallsCreated => pools != null ? pools.Walls.Created : 0;
        public long WallsReused => pools != null ? pools.Walls.Reused : 0;
        public long WallsDestroyed => pools != null ? pools.Walls.Destroyed : 0;

        /// <summary>Son karede kurma ve sökmeye harcanan süre (milisaniye).</summary>
        public float LastBuildMs { get; private set; }

        public CellCoord TargetCell { get; private set; }
        public ChunkCoord TargetChunk { get; private set; }

        /// <summary>
        /// Ayarları koddan verir (testler ve sahne kurulum script'i için). Awake'ten önce çağrılmalıdır:
        /// çalışırken önce objeyi kapat, bileşeni ekle, Configure'u çağır, sonra objeyi aç.
        /// </summary>
        public void Configure(
            Transform target, int worldSeed, int loadRadius, int unloadMargin, float buildBudgetMs,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial,
            int wallPoolMaxRetained, int cacheCapacity)
        {
            if (pools != null)
            {
                Debug.LogError("ChunkStreamer: Configure, Awake'ten önce çağrılmalı.", this);
                return;
            }

            this.target = target;
            this.worldSeed = worldSeed;
            this.loadRadius = loadRadius;
            this.unloadMargin = unloadMargin;
            this.buildBudgetMs = buildBudgetMs;
            this.wallMaterial = wallMaterial;
            this.floorMaterial = floorMaterial;
            this.ceilingMaterial = ceilingMaterial;
            this.wallPoolMaxRetained = wallPoolMaxRetained;
            this.cacheCapacity = cacheCapacity;
            ClampSettings();
        }

        /// <summary>Kurulan ya da hazır chunk'ı verir; sökülen chunk'lar bulunmaz.</summary>
        public bool TryGetChunkView(ChunkCoord coord, out ChunkView view) => views.TryGetValue(coord, out view);

        private void OnValidate()
        {
            ClampSettings();
        }

        private void Awake()
        {
            if (target == null)
            {
                Debug.LogError("ChunkStreamer: Target atanmamış.", this);
                enabled = false;
                return;
            }

            ClampSettings();
            planner = new ChunkStreamingPlanner(loadRadius, unloadMargin);
            cache = new ChunkDataCache(cacheCapacity, settings, worldSeed);

            // Aynı anda yüklü kalabilecek en fazla chunk; chunk başına tek olan parçalar için yeterli sınır.
            int maxSide = 2 * (loadRadius + unloadMargin) + 1;
            int maxChunks = maxSide * maxSide;
            viewPool = new SimplePool<ChunkView>(() => new ChunkView(), null, null, null, maxChunks);
            pools = new ChunkObjectPools(
                CreateChildRoot("Chunks"), CreateChildRoot("Pool"),
                wallMaterial, floorMaterial, ceilingMaterial,
                FindGroundLayer(), wallPoolMaxRetained, maxChunks);

            UpdateTargetCoords();
            Replan();
            BuildInitialChunks();
        }

        private void Update()
        {
            LastBuildMs = 0f;
            if (target == null) return;

            ChunkCoord previousChunk = TargetChunk;
            UpdateTargetCoords();
            if (TargetChunk != previousChunk) Replan();

            if (!IsIdle) WorkWithinBudget();
        }

        private void UpdateTargetCoords()
        {
            Vector3 position = target.position;
            TargetCell = WorldMath.WorldToCell(position.x, position.z, settings.CellSizeMeters);
            TargetChunk = WorldMath.CellToChunk(TargetCell, settings.ChunkSizeInCells);
        }

        // Yükleme kuyruğunu yeniler, uzakta kalanları sökme kuyruğuna alır.
        private void Replan()
        {
            planner.Plan(TargetChunk, loadedCoords, loadQueue, unloadList);
            nextLoadIndex = 0;

            for (int i = 0; i < unloadList.Count; i++)
            {
                ChunkCoord coord = unloadList[i];
                ChunkView view = views[coord];
                views.Remove(coord);
                loadedCoords.Remove(coord);

                // Yarım kalmış kurulum iptal edilir; o ana kadarki objeleri de havuza döner.
                if (view == buildingView) buildingView = null;
                else LoadedChunkCount--;

                view.BeginRelease();
                releaseQueue.Enqueue(view);
            }
        }

        // Oyuncu ilk fizik adımında boşluğa düşmesin diye yakın çevre tek seferde kurulur.
        private void BuildInitialChunks()
        {
            while (LoadedChunkCount < InitialChunkCount)
            {
                DoOneStep();
            }
        }

        private void WorkWithinBudget()
        {
            long start = Stopwatch.GetTimestamp();
            double elapsedMs;

            // do-while: bütçe ne kadar küçük olursa olsun her karede en az bir adım atılır.
            do
            {
                DoOneStep();
                elapsedMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }
            while (!IsIdle && elapsedMs < buildBudgetMs);

            LastBuildMs = (float)elapsedMs;
        }

        // Öncelik: başlamış kurulum, sıradaki kurulum, sonra sökme. Görünecek olan önce gelir.
        private void DoOneStep()
        {
            if (buildingView != null)
            {
                buildingView.BuildNextRow(settings, pools);
                if (buildingView.State == ChunkViewState.Ready)
                {
                    buildingView = null;
                    LoadedChunkCount++;
                }
            }
            else if (nextLoadIndex < loadQueue.Count)
            {
                ChunkCoord coord = loadQueue[nextLoadIndex++];
                buildingView = viewPool.Get();
                buildingView.Begin(settings, cache.Get(coord), pools);
                views.Add(coord, buildingView);
                loadedCoords.Add(coord);
            }
            else if (releaseQueue.Count > 0 && releaseQueue.Peek().ReleaseStep(pools))
            {
                viewPool.Release(releaseQueue.Dequeue());
            }
        }

        private Transform CreateChildRoot(string rootName)
        {
            Transform root = new GameObject(rootName).transform;
            root.SetParent(transform, false);
            return root;
        }

        private int FindGroundLayer()
        {
            int layer = LayerMask.NameToLayer(GroundLayerName);
            if (layer >= 0) return layer;

            Debug.LogError($"ChunkStreamer: \"{GroundLayerName}\" layer'ı yok; zemin Default layer'a konacak.", this);
            return 0;
        }

        private void ClampSettings()
        {
            loadRadius = Mathf.Clamp(loadRadius, 1, 16);
            unloadMargin = Mathf.Clamp(unloadMargin, 0, 16);
            buildBudgetMs = Mathf.Max(0f, buildBudgetMs);
            wallPoolMaxRetained = Mathf.Max(0, wallPoolMaxRetained);
            cacheCapacity = Mathf.Max(1, cacheCapacity);
        }
    }
}
