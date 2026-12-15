using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Streaming;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hedefin (oyuncunun) çevresindeki kat-chunk'ları kurar, uzaklaşanları havuza döndürür.
    /// Oyuncunun katında geniş, komşu katlarda dar bir alan yüklü tutulur.
    /// İş küçük adımlara bölünür ve kare başına süre bütçesiyle sınırlanır.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ChunkStreamer : MonoBehaviour
    {
        private const string GroundLayerName = "Ground";

        // Oyuncunun chunk'ı + 8 komşusu. Planlayıcı bunları her zaman kuyruğun başına koyar.
        private const int InitialChunkCount = 9;

        // Rampa aranacak en uzak chunk halkası; 0.5 olasılıkta ilk 1-2 halkada bulunur.
        private const int RampSearchRadius = 8;

        // Yüksek hacim aranacak en uzak chunk halkası.
        private const int VolumeSearchRadius = 8;

        // Oyuncu kapsülünün merkezi, durduğu zeminden bu kadar yukarıdadır (bkz. DESIGN.md, spawn).
        private const float TargetHeightAboveFloor = 1.1f;

        [SerializeField] private Transform target;
        [SerializeField] private int worldSeed = 12345;
        [Tooltip("Oyuncunun katında, her yönde yüklü tutulacak chunk sayısı.")]
        [SerializeField] private int loadRadius = 3;
        [Tooltip("Komşu katlarda, her yönde yüklü tutulacak chunk sayısı.")]
        [SerializeField] private int adjacentLevelRadius = 1;
        [Tooltip("Chunk, yükleme yarıçapından bu kadar daha uzaklaşınca boşaltılır.")]
        [SerializeField] private int unloadMargin = 1;
        [Tooltip("Kurma ve sökmeye kare başına ayrılan süre (milisaniye).")]
        [SerializeField] private float buildBudgetMs = 2f;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material ceilingMaterial;
        [Tooltip("En üst katın (kat 0) tavanı. Boşsa Ceiling Material kullanılır.")]
        [SerializeField] private Material topCeilingMaterial;
        [SerializeField] private int cacheCapacity = 128;

        private WorldSettings settings = WorldSettings.Default;

        // Kurulan ve hazır chunk'lar. loadedCoords, planlayıcı için aynı anahtarları tutar.
        private readonly Dictionary<LevelChunkCoord, ChunkView> views = new Dictionary<LevelChunkCoord, ChunkView>();
        private readonly HashSet<LevelChunkCoord> loadedCoords = new HashSet<LevelChunkCoord>();

        private readonly List<LevelChunkCoord> loadQueue = new List<LevelChunkCoord>();
        private readonly List<LevelChunkCoord> unloadList = new List<LevelChunkCoord>();
        private readonly Queue<ChunkView> releaseQueue = new Queue<ChunkView>();

        // Aynı anda tek chunk kurulduğu için tek geometri tamponu yeterlidir.
        private readonly ChunkGeometry geometry = new ChunkGeometry();

        private ChunkStreamingPlanner planner;
        private LruCache<LevelChunkCoord, ChunkData> cache;
        private ChunkGeometryBuilder geometryBuilder;
        private ChunkViewPool pool;
        private ChunkView buildingView;
        private int nextLoadIndex;

        public int LoadRadius => loadRadius;
        public int UnloadMargin => unloadMargin;
        public int AdjacentLevelRadius => adjacentLevelRadius;

        /// <summary>
        /// Yüklenen komşu kat sayısı. Yüksek bir hacmin hem dibinden hem tepesinden bütün katları görünmelidir.
        /// </summary>
        public int LevelReach => settings.EnableVolumes ? Mathf.Max(1, settings.MaxVolumeLevelSpan - 1) : 1;

        public bool RampsEnabled => settings.EnableRamps;

        /// <summary>Chunk'ın bir kenarının uzunluğu (metre).</summary>
        public float ChunkWorldSize => (float)settings.ChunkWorldSizeMeters;

        /// <summary>Tamamen kurulmuş chunk sayısı (bütün katlar).</summary>
        public int LoadedChunkCount { get; private set; }

        /// <summary>Şu an kurulmakta olan chunk sayısı (0 ya da 1).</summary>
        public int BuildingChunkCount => buildingView != null ? 1 : 0;

        /// <summary>Kurulmayı bekleyen chunk sayısı.</summary>
        public int QueuedChunkCount => loadQueue.Count - nextLoadIndex;

        /// <summary>Sökülmeyi bekleyen ya da sökülen chunk sayısı.</summary>
        public int ReleasingChunkCount => releaseQueue.Count;

        /// <summary>Bekleyen hiçbir kurma ve sökme işi yok.</summary>
        public bool IsIdle => buildingView == null && QueuedChunkCount == 0 && releaseQueue.Count == 0;

        /// <summary>Sayaçlar için; Awake'ten önce null'dır.</summary>
        public ChunkViewPool Pool => pool;

        /// <summary>Akışın yarattığı GameObject'ler (havuzda bekleyenler dahil).</summary>
        public int GameObjectCount => pool != null ? 1 + pool.AliveViewCount * ChunkView.GameObjectsPerView : 0;

        /// <summary>Son karede kurma ve sökmeye harcanan süre (milisaniye).</summary>
        public float LastBuildMs { get; private set; }

        public CellCoord TargetCell { get; private set; }

        /// <summary>Oyuncunun katı ve chunk'ı.</summary>
        public LevelChunkCoord TargetChunk { get; private set; }

        /// <summary>
        /// Ayarları koddan verir (testler ve sahne kurulum script'i için). Awake'ten önce çağrılmalıdır:
        /// çalışırken önce objeyi kapat, bileşeni ekle, Configure'u çağır, sonra objeyi aç.
        /// </summary>
        public void Configure(
            Transform target, int worldSeed, int loadRadius, int adjacentLevelRadius, int unloadMargin,
            float buildBudgetMs, Material wallMaterial, Material floorMaterial, Material ceilingMaterial,
            Material topCeilingMaterial, int cacheCapacity, WorldSettings settings = null)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer: Configure, Awake'ten önce çağrılmalı.", this);
                return;
            }

            this.target = target;
            this.worldSeed = worldSeed;
            this.loadRadius = loadRadius;
            this.adjacentLevelRadius = adjacentLevelRadius;
            this.unloadMargin = unloadMargin;
            this.buildBudgetMs = buildBudgetMs;
            this.wallMaterial = wallMaterial;
            this.floorMaterial = floorMaterial;
            this.ceilingMaterial = ceilingMaterial;
            this.topCeilingMaterial = topCeilingMaterial;
            this.cacheCapacity = cacheCapacity;
            if (settings != null) this.settings = settings;
            ClampSettings();
        }

        /// <summary>Kurulan ya da hazır chunk'ı verir; sökülen chunk'lar bulunmaz.</summary>
        public bool TryGetChunkView(LevelChunkCoord coord, out ChunkView view) => views.TryGetValue(coord, out view);

        /// <summary>Verilen katta kurulan ve hazır chunk sayısı.</summary>
        public int CountChunksOnLevel(int level)
        {
            int count = 0;
            foreach (LevelChunkCoord coord in loadedCoords)
            {
                if (coord.Level == level) count++;
            }

            return count;
        }

        /// <summary>Hedefe en yakın aşağı rampa ve giriş hücresinin ortasında, zeminin üstünde bir nokta.</summary>
        public bool TryFindNearestDownRamp(out Ramp ramp, out Vector3 entryPosition)
        {
            entryPosition = default;
            int level = TargetChunk.Level;
            if (!ConnectorRules.TryFindNearestDownRamp(settings, worldSeed, level, TargetCell, RampSearchRadius, out ramp))
            {
                return false;
            }

            double cellSize = settings.CellSizeMeters;
            CellCoord entry = ramp.EntryCell;
            entryPosition = new Vector3(
                (float)((entry.X + 0.5) * cellSize),
                (float)LevelMath.FloorYOfLevel(settings, level) + TargetHeightAboveFloor,
                (float)((entry.Y + 0.5) * cellSize));
            return true;
        }

        /// <summary>Hedefin içinde bulunduğu hacim (varsa).</summary>
        public bool TryGetTargetVolume(out VolumeSpec volume) =>
            VolumeRules.TryGetVolumeAt(settings, worldSeed, TargetChunk.Level, TargetCell, out volume);

        /// <summary>
        /// Hedefin katından geçen, en az 2 katlı, en yakın hacim ve zemininin ortasında bir nokta.
        /// İçinde bulunulan hacim sayılmaz.
        /// </summary>
        public bool TryFindNearestTallVolume(out VolumeSpec volume, out Vector3 floorPosition)
        {
            floorPosition = default;
            if (!VolumeRules.TryFindNearest(
                settings, worldSeed, TargetChunk.Level, TargetCell, 2, VolumeSearchRadius, out volume))
            {
                return false;
            }

            double cellSize = settings.CellSizeMeters;
            floorPosition = new Vector3(
                (float)((volume.MinCell.X + volume.SizeX * 0.5) * cellSize),
                (float)LevelMath.FloorYOfLevel(settings, volume.FloorLevel) + TargetHeightAboveFloor,
                (float)((volume.MinCell.Y + volume.SizeY * 0.5) * cellSize));
            return true;
        }

        /// <summary>
        /// Hedefi taşır, hızını sıfırlar ve yakın çevresini (komşu katlar dahil) tek seferde kurar.
        /// Hata ayıklama içindir; o karede kısa bir takılma olabilir.
        /// </summary>
        public void TeleportTarget(Vector3 position)
        {
            if (pool == null || target == null) return;

            target.position = position;
            if (target.TryGetComponent(out Rigidbody body))
            {
                body.position = position;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            UpdateTargetCoords();
            Replan();
            while (!IsIdle && !IsNeighborhoodReady()) DoOneStep();
        }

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
            planner = new ChunkStreamingPlanner(loadRadius, unloadMargin, adjacentLevelRadius, LevelReach);
            cache = new LruCache<LevelChunkCoord, ChunkData>(
                cacheCapacity, coord => LevelChunkGenerator.Generate(settings, worldSeed, coord));
            geometryBuilder = new ChunkGeometryBuilder(settings, worldSeed);

            Transform chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(transform, false);
            pool = new ChunkViewPool(
                settings, chunkRoot, wallMaterial, floorMaterial, ceilingMaterial,
                topCeilingMaterial != null ? topCeilingMaterial : ceilingMaterial,
                FindGroundLayer(), MaxLoadedChunkCount());

            UpdateTargetCoords();
            Replan();
            BuildInitialChunks();
        }

        private void OnDestroy()
        {
            pool?.DestroyAll();
        }

        private void Update()
        {
            LastBuildMs = 0f;
            if (target == null) return;

            LevelChunkCoord previousChunk = TargetChunk;
            UpdateTargetCoords();
            if (TargetChunk != previousChunk) Replan();

            if (!IsIdle) WorkWithinBudget();
        }

        private void UpdateTargetCoords()
        {
            Vector3 position = target.position;
            TargetCell = WorldMath.WorldToCell(position.x, position.z, settings.CellSizeMeters);
            TargetChunk = new LevelChunkCoord(
                LevelMath.LevelFromY(settings, position.y),
                WorldMath.CellToChunk(TargetCell, settings.ChunkSizeInCells));
        }

        // Yükleme kuyruğunu yeniler, uzakta kalanları sökme kuyruğuna alır.
        private void Replan()
        {
            planner.Plan(TargetChunk, loadedCoords, loadQueue, unloadList);
            nextLoadIndex = 0;

            for (int i = 0; i < unloadList.Count; i++)
            {
                LevelChunkCoord coord = unloadList[i];
                ChunkView view = views[coord];
                views.Remove(coord);
                loadedCoords.Remove(coord);

                // Yarım kalmış kurulum iptal edilir; açtığı collider'lar da kapatılır.
                if (view == buildingView) buildingView = null;
                else LoadedChunkCount--;

                view.BeginRelease();
                releaseQueue.Enqueue(view);
            }
        }

        // Oyuncu ilk fizik adımında boşluğa düşmesin diye kendi katındaki yakın çevre tek seferde kurulur.
        private void BuildInitialChunks()
        {
            while (LoadedChunkCount < InitialChunkCount)
            {
                DoOneStep();
            }
        }

        // Oyuncunun katında ve yüklenen komşu katlarda, 1 chunk çevresi hazır mı?
        private bool IsNeighborhoodReady()
        {
            for (int levelOffset = -LevelReach; levelOffset <= LevelReach; levelOffset++)
            {
                int level = TargetChunk.Level + levelOffset;
                if (level < 0) continue;

                int radius = levelOffset == 0 ? 1 : Mathf.Min(1, adjacentLevelRadius);
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        var coord = new LevelChunkCoord(level, TargetChunk.Chunk.X + dx, TargetChunk.Chunk.Y + dy);
                        if (!views.TryGetValue(coord, out ChunkView view) || view.State != ChunkViewState.Ready) return false;
                    }
                }
            }

            return true;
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
                buildingView.BuildStep();
                if (buildingView.State == ChunkViewState.Ready)
                {
                    buildingView = null;
                    LoadedChunkCount++;
                }
            }
            else if (nextLoadIndex < loadQueue.Count)
            {
                BeginBuilding(loadQueue[nextLoadIndex++]);
            }
            else if (releaseQueue.Count > 0)
            {
                ChunkView view = releaseQueue.Dequeue();
                view.Release();
                pool.Release(view);
            }
        }

        // Kurulumun ilk adımı: veriyi ve geometriyi üretir. Mesh ve collider'lar sonraki adımlarda gelir.
        private void BeginBuilding(LevelChunkCoord coord)
        {
            ChunkConnectors connectors = ConnectorRules.GetConnectors(settings, worldSeed, coord);
            geometryBuilder.Build(cache.Get(coord), coord.Level, connectors, geometry);

            double side = settings.ChunkWorldSizeMeters;
            var position = new Vector3(
                (float)(coord.Chunk.X * side),
                (float)LevelMath.FloorYOfLevel(settings, coord.Level),
                (float)(coord.Chunk.Y * side));

            buildingView = pool.Get();
            buildingView.Begin(coord, position, geometry);
            views.Add(coord, buildingView);
            loadedCoords.Add(coord);
        }

        // Aynı anda yüklü kalabilecek en fazla chunk; havuz bundan fazlasını saklamaz.
        private int MaxLoadedChunkCount()
        {
            int ownSide = 2 * (loadRadius + unloadMargin) + 1;
            int adjacentSide = 2 * (adjacentLevelRadius + unloadMargin) + 1;
            return ownSide * ownSide + 2 * LevelReach * adjacentSide * adjacentSide;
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
            adjacentLevelRadius = Mathf.Clamp(adjacentLevelRadius, 0, 16);
            unloadMargin = Mathf.Clamp(unloadMargin, 0, 16);
            buildBudgetMs = Mathf.Max(0f, buildBudgetMs);
            cacheCapacity = Mathf.Max(1, cacheCapacity);
        }
    }
}
