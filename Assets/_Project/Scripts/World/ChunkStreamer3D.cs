using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Pooling;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using Unity.Jobs;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Yapı hattının akışı. Birimi (chunk, hücre) parçasıdır: yalnızca hedefin içinde olduğu, portallardan
    /// görebildiği ya da kapalı kapının hemen arkasındaki hücreler kurulur. Görünmeyen hücrenin mesh'i
    /// ve collider'ı kapalıdır.
    /// <para>
    /// Dolu parçanın fazları: (1) geometri, (2) mesh yükleme, (3) fizik hazırlığı (arka planda),
    /// (4) collider'ı açma. Ana iş parçacığındaki fazlar kare başına bütçeyle sınırlıdır.
    /// </para>
    /// <para>
    /// Hedefin sitesi değişince çevredeki 5×5 site arka planda üretilir (sonuç aynıdır, yalnızca bekleme
    /// kalkar). Noclip açıkken düşme güvenliği ve hedefin hemen çevresinin aynı karede kurulması kapanır;
    /// ShowAllCells ise portal süzgecini atlar, yükleme kutusundaki bütün hücreler görünür.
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
        [SerializeField] private int verticalRadius = 5;
        [Tooltip("Chunk, yükleme yarıçapından bu kadar daha uzaklaşınca boşaltılır.")]
        [SerializeField] private int unloadMargin = 1;
        [Tooltip("Kurma ve sökmeye kare başına ayrılan süre (milisaniye).")]
        [SerializeField] private float buildBudgetMs = 2f;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material ceilingMaterial;
        [SerializeField] private Material doorMaterial;
        [Tooltip("En çok bu kadar portal ötedeki hücre görünür.")]
        [SerializeField] private int maxPortalHops = CellVisibility.DefaultMaxPortalHops;
        [Tooltip("Görünmez olan hücrenin geometrisi bu kadar saniye daha saklanır.")]
        [SerializeField] private float visibilityGraceSeconds = (float)CellStreamingPlanner.DefaultGraceSeconds;

        private readonly WorldSettings settings = WorldSettings.Default;
        private readonly SiteStructureSource source = new SiteStructureSource();

        private readonly DoorStateStore doorStates = new DoorStateStore();
        private readonly List<StructureCell> rendered = new List<StructureCell>();
        private readonly List<StructureCell> prepared = new List<StructureCell>();

        private readonly HashSet<CellPart> loadedParts = new HashSet<CellPart>();
        private readonly Dictionary<CellPart, ChunkView3D> views = new Dictionary<CellPart, ChunkView3D>();
        private readonly List<CellPart> loadQueue = new List<CellPart>();
        private readonly List<CellPart> unloadList = new List<CellPart>();
        private readonly List<ChunkView3D> baking = new List<ChunkView3D>();
        private readonly Queue<ChunkView3D> releaseQueue = new Queue<ChunkView3D>();

        // Yaşayan bütün görünümler; kapanışta mesh'leri yok etmek için.
        private readonly List<ChunkView3D> alive = new List<ChunkView3D>();

        private readonly StructureGeometryBuilder geometryBuilder = new StructureGeometryBuilder();
        private readonly StructureGeometry geometry = new StructureGeometry();

        private CellLocator locator;
        private CellVisibility visibility;
        private CellStreamingPlanner planner;
        private SimplePool<ChunkView3D> pool;
        private DoorViewSet doors;

        // Görünürlüğün en son hesaplandığı kapı durumu.
        private int seenDoorVersion;
        private bool hasTargetSite;
        private bool isNoclip;
        private bool showAllCells;

        // Geometrisi hazır, mesh'i henüz yüklenmemiş görünüm.
        private ChunkView3D buildingView;
        private int nextLoadIndex;

        public override int LoadRadius => loadRadius;
        public override float ChunkWorldSize => (float)settings.ChunkWorldSizeMeters;
        public int VerticalRadius => verticalRadius;

        /// <summary>Hedefin bulunduğu chunk.</summary>
        public Chunk3Coord TargetChunk { get; private set; }

        /// <summary>Hedefin bulunduğu hücre; boşluktaysa null.</summary>
        public StructureCell TargetCell { get; private set; }

        /// <summary>Hedefin üstünde bulunduğu site (HUD için); site karesi değişince yenilenir.</summary>
        public Site TargetSite { get; private set; }

        /// <summary>Yapıların kaynağı (testler ve HUD için).</summary>
        public SiteStructureSource Source => source;

        /// <summary>Komşu sitelerin arka planda üretildiği yarıçap (site).</summary>
        public const int PrefetchRadius = 2;

        /// <summary>
        /// Noclip (serbest uçuş): düşme güvenliği kapalı, hedefin çevresi aynı karede kurulmaz (çarpışma yok).
        /// Kapanınca ShowAllCells de kapanır.
        /// </summary>
        public bool IsNoclip
        {
            get => isNoclip;
            set
            {
                if (isNoclip == value) return;

                isNoclip = value;
                if (!value) showAllCells = false;
                if (pool != null) Refresh();
            }
        }

        /// <summary>
        /// Portal süzgecini atlar: yükleme kutusundaki bütün hücreler görünür. Yalnızca noclip açıkken
        /// açılabilir.
        /// </summary>
        public bool ShowAllCells
        {
            get => showAllCells;
            set
            {
                bool next = value && isNoclip;
                if (showAllCells == next) return;

                showAllCells = next;
                if (pool != null) Refresh();
            }
        }

        /// <summary>Son Refresh'in (görünürlük, plan, kapılar, yakın çevre) süresi (milisaniye).</summary>
        public float LastRefreshMs { get; private set; }

        /// <summary>Şimdiye kadarki en uzun Refresh (milisaniye).</summary>
        public float MaxRefreshMs { get; private set; }

        public int RenderedCellCount => rendered.Count;
        public int PreparedCellCount => prepared.Count;

        /// <summary>Kurulumu biten parçalar (boşlar dahil).</summary>
        public int LoadedPartCount => loadedParts.Count - BuildingPartCount;

        /// <summary>Kurulumu biten, içinde geometri olan parçalar.</summary>
        public int FilledPartCount => views.Count - BuildingPartCount;

        /// <summary>Mesh'i ya da fiziği hazırlanan parçalar.</summary>
        public int BuildingPartCount => baking.Count + (buildingView != null ? 1 : 0);

        public int QueuedPartCount => loadQueue.Count - nextLoadIndex;
        public int ReleasingPartCount => releaseQueue.Count;

        /// <summary>Bekleyen hiçbir kurma ve sökme işi yok (bekleme süresindeki hücreler sayılmaz).</summary>
        public bool IsIdle => BuildingPartCount == 0 && QueuedPartCount == 0 && releaseQueue.Count == 0;

        public long ViewsCreated => pool != null ? pool.Created : 0;
        public long ViewsReused => pool != null ? pool.Reused : 0;
        public long DoorsCreated => doors != null ? doors.Created : 0;
        public int DoorCount => doors != null ? doors.ActiveCount : 0;

        /// <summary>Akışın yarattığı GameObject'ler (havuzda bekleyenler dahil).</summary>
        public int GameObjectCount => pool != null
            ? 2 + alive.Count * ChunkView3D.GameObjectsPerView + doors.AliveCount * DoorView.GameObjectsPerView
            : 0;

        /// <summary>Son karede ana iş parçacığında kurma ve sökmeye harcanan süre (milisaniye).</summary>
        public float LastBuildMs { get; private set; }

        /// <summary>Arka plandaki fizik hazırlığının toplam süresi ve parça sayısı.</summary>
        public double TotalBakeMs { get; private set; }

        public int BakedPartCount { get; private set; }

        /// <summary>Spawn odasının ortasında, ayakta duruş yüksekliği.</summary>
        public static Vector3 SpawnPosition => StandingPosition(SiteStructureSource.SpawnRoom);

        /// <summary>
        /// Ayarları koddan verir (testler ve sahne kurulum script'i için). Awake'ten önce çağrılmalıdır.
        /// </summary>
        public void Configure(
            Transform target, int worldSeed, int loadRadius, int verticalRadius, int unloadMargin, float buildBudgetMs,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial, Material doorMaterial,
            float visibilityGraceSeconds = (float)CellStreamingPlanner.DefaultGraceSeconds)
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
            this.doorMaterial = doorMaterial;
            this.visibilityGraceSeconds = visibilityGraceSeconds;
            ClampSettings();
        }

        /// <summary>Kurulan ya da hazır, dolu parçanın görünümü. Boş parçada false döner.</summary>
        public bool TryGetPartView(CellPart part, out ChunkView3D view) => views.TryGetValue(part, out view);

        /// <summary>Son plana göre hücrenin kademesi.</summary>
        public CellTier GetTier(ulong cellId) => planner != null ? planner.GetTier(cellId) : CellTier.Hidden;

        /// <summary>Collider'ın ait olduğu kapı (kanat ya da trigger).</summary>
        public bool TryGetDoor(Collider collider, out DoorView door)
        {
            door = null;
            return doors != null && doors.TryGet(collider, out door);
        }

        /// <summary>Görünen bir kapıyı kimliğiyle bulur.</summary>
        public bool TryGetDoor(ulong doorId, out DoorView door)
        {
            door = null;
            return doors != null && doors.TryGet(doorId, out door);
        }

        /// <summary>
        /// Kapıyı açmaya ya da kapatmaya başlar; arkasındaki hücre aynı karede görünür olur. Kapının
        /// arasında biri varken kapatılamaz, false döner.
        /// </summary>
        public bool TryToggleDoor(DoorView door)
        {
            if (!door.TryToggle()) return false;
            if (seenDoorVersion != doorStates.Version) Refresh();
            return true;
        }

        /// <summary>Açık collider sayısı (kapılar ve trigger'ları dahil).</summary>
        public int CountActiveColliders()
        {
            int count = doors != null ? doors.CountColliders() : 0;
            foreach (ChunkView3D view in views.Values)
            {
                if (view.WallCollider.enabled) count++;
                if (view.PlateCollider.enabled) count++;
            }

            return count;
        }

        /// <summary>Boş olmayan parça mesh'leri (kapılar hariç).</summary>
        /// <param name="shownOnly">Yalnızca çizilenler; yoksa hazır bekleyenler de sayılır.</param>
        public int CountMeshes(bool shownOnly)
        {
            int count = 0;
            foreach (ChunkView3D view in views.Values)
            {
                if (shownOnly && !view.IsShown) continue;
                if (view.HasWalls) count++;
                if (view.HasPlates) count++;
            }

            return count;
        }

        /// <summary>
        /// Hedefi taşır, hızını sıfırlar ve yakın çevresini tek seferde kurar; o karede kısa bir takılma olabilir.
        /// </summary>
        public void TeleportTarget(Vector3 position)
        {
            if (pool == null || target == null) return;

            Move(target, position);
            Refresh();
        }

        /// <summary>Odanın ortasında ayakta duruş noktası.</summary>
        public static Vector3 StandingPosition(PrismRoom room) => new Vector3(
            (float)room.CenterXMeters,
            (float)room.FloorYMeters + TargetHeightAboveFloor,
            (float)room.CenterZMeters);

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
            locator = new CellLocator(source, worldSeed);
            visibility = new CellVisibility(source, worldSeed, loadRadius * settings.ChunkWorldSizeMeters, maxPortalHops);
            planner = new CellStreamingPlanner(
                settings, new ChunkStreamingPlanner3D(loadRadius, verticalRadius, unloadMargin), visibilityGraceSeconds);
            CreatePool();
            PrepareSitesAround(target.position);
            Refresh();
        }

        // Başlangıçta ilk sorgunun okuyacağı siteler (yükleme kutusu) paralel üretilir: sıralı üretimden kısa
        // sürer. Işınlanmada yapılmaz: normal görünürlüğün henüz istemediği siteleri de bekletirdi.
        private void PrepareSitesAround(Vector3 position)
        {
            source.PrepareNow(worldSeed, LoadBox(ChunkAt(position)));
        }

        private void OnDestroy()
        {
            foreach (ChunkView3D view in alive) view.Destroy();
            alive.Clear();
            doors?.Destroy();
        }

        private void Update()
        {
            LastBuildMs = 0f;
            if (target == null) return;

            // GEÇİCİ düşme güvenliği: dünyanın altına düşen oyuncu başlangıca döner (noclip'te kapalı).
            if (!isNoclip && target.position.y < settings.FallResetY)
            {
                TeleportTarget(SpawnPosition);
                return;
            }

            source.CompletePrefetches();
            UpdateTargetSite();
            doors.Tick(Time.deltaTime);
            if (NeedsRefresh()) Refresh();
            if (!IsIdle) WorkWithinBudget();
        }

        private void CreatePool()
        {
            Transform chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(transform, false);
            Transform doorRoot = new GameObject("Doors").transform;
            doorRoot.SetParent(transform, false);
            doors = new DoorViewSet(doorRoot, doorMaterial, source, worldSeed, doorStates);

            float side = (float)settings.ChunkWorldSizeMeters;
            float height = (float)settings.ChunkHeightMeters;
            var bounds = new Bounds();
            bounds.SetMinMax(Vector3.zero, new Vector3(side, height, side));
            int groundLayer = FindGroundLayer();

            // Havuzun üst sınırı; pratikte çok daha azı doludur.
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

        // Yalnızca site karesi değişince kaynağa sorar; önbellekte olan site bellek ayırmaz.
        private void UpdateTargetSite()
        {
            Vector3 position = target.position;
            SiteCoord coord = SiteMath.SiteOf(settings, position.x, position.z);
            if (hasTargetSite && TargetSite.Coord == coord) return;

            TargetSite = source.GetSite(worldSeed, coord);
            hasTargetSite = true;

            // Yakındaki siteler hazır olsun: sorgu onları istediğinde ana iş parçacığı beklemesin. Önce yakın
            // halka sıraya girer (iş havuzu onları önce bitirir).
            for (int ring = 1; ring <= PrefetchRadius; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;

                        source.Prefetch(worldSeed, new SiteCoord(coord.X + dx, coord.Z + dz));
                    }
                }
            }
        }

        private Chunk3Coord ChunkAt(Vector3 position) => Chunk3Math.FromWorld(settings, position.x, position.y, position.z);

        // Her karede çalışır: oyuncu hücresinin içindeyken yalnızca birkaç karşılaştırmadır.
        private bool NeedsRefresh()
        {
            Vector3 position = target.position;
            return locator.Find(ToVec3(position), TargetCell) != TargetCell || ChunkAt(position) != TargetChunk ||
                seenDoorVersion != doorStates.Version || Time.timeAsDouble >= planner.NextExpiry;
        }

        // Görünür kümeyi ve yükleme planını yeniler, kademesi değişen parçaları bu karede açıp kapatır.
        private void Refresh()
        {
            long start = Stopwatch.GetTimestamp();
            UpdateTargetSite();
            Vector3 position = target.position;
            Vec3 eye = ToVec3(position);
            TargetChunk = ChunkAt(position);
            TargetCell = locator.Find(eye, TargetCell);
            if (showAllCells)
            {
                // Portal süzgeci yok: yükleme kutusuna değen her hücre çizilir.
                source.Query(worldSeed, LoadBox(TargetChunk), rendered);
                prepared.Clear();
            }
            else
            {
                visibility.Compute(TargetCell, eye, doorStates, rendered, prepared);
            }

            // Sökülen kapı yarım kalan animasyonunu kaydedebilir; sürüm bu yüzden önce okunur.
            seenDoorVersion = doorStates.Version;
            double chunk = settings.ChunkWorldSizeMeters;
            doors.Sync(rendered, eye, (loadRadius + 1) * chunk, (verticalRadius + 1) * settings.ChunkHeightMeters);

            planner.Plan(TargetChunk, rendered, prepared, Time.timeAsDouble, loadedParts, loadQueue, unloadList);
            nextLoadIndex = 0;
            for (int i = 0; i < unloadList.Count; i++) Unload(unloadList[i]);
            foreach (ChunkView3D view in views.Values) view.SetShown(IsRendered(view.Part));

            // Uçarken basılacak zemin yok: yakın parçalar da bütçeyle kurulur.
            if (!isNoclip) BuildNeighborhoodNow();
            LastRefreshMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
            MaxRefreshMs = Mathf.Max(MaxRefreshMs, LastRefreshMs);
        }

        // Yükleme yarıçapındaki chunk'ların kutusu.
        private Aabb LoadBox(Chunk3Coord center)
        {
            Aabb low = Chunk3Math.BoundsOf(
                settings, new Chunk3Coord(center.X - loadRadius, center.Y - verticalRadius, center.Z - loadRadius));
            Aabb high = Chunk3Math.BoundsOf(
                settings, new Chunk3Coord(center.X + loadRadius, center.Y + verticalRadius, center.Z + loadRadius));
            return new Aabb(low.Min, high.Max);
        }

        // Yarım kalmış kurulum iptal edilir; arka plandaki iş bitince havuza döner.
        private void Unload(CellPart part)
        {
            loadedParts.Remove(part);
            if (!views.TryGetValue(part, out ChunkView3D view)) return; // Boş parça.

            views.Remove(part);
            if (view == buildingView) buildingView = null;
            else if (view.State == ChunkViewState.Building) baking.Remove(view);

            view.BeginRelease();
            releaseQueue.Enqueue(view);
        }

        // Görünen hücrelerin hedefe yakın parçalarını bu karede bitirir; oyuncu hiçbir zaman henüz
        // kurulmamış zemine basmaz. Kapının arkası önceden hazırlandığı için burada çoğu zaman iş kalmaz.
        private void BuildNeighborhoodNow()
        {
            if (buildingView != null) UploadBuilding();

            // Kuyrukta önce görünen hücreler gelir, yakın olanlar başta. Hepsinin fiziği paralel hazırlanır.
            while (nextLoadIndex < loadQueue.Count && IsNear(loadQueue[nextLoadIndex]) && IsRendered(loadQueue[nextLoadIndex]))
            {
                BeginBuilding(loadQueue[nextLoadIndex++]);
                if (buildingView != null) UploadBuilding();
            }

            JobHandle.ScheduleBatchedJobs();
            for (int i = baking.Count - 1; i >= 0; i--)
            {
                if (IsNear(baking[i].Part) && IsRendered(baking[i].Part)) FinishBaking(i);
            }
        }

        private bool IsRendered(CellPart part) => planner.GetTier(part.CellId) == CellTier.Rendered;

        private bool IsNear(CellPart part) =>
            Mathf.Abs(part.Chunk.X - TargetChunk.X) <= 1 && Mathf.Abs(part.Chunk.Y - TargetChunk.Y) <= 1 &&
            Mathf.Abs(part.Chunk.Z - TargetChunk.Z) <= 1;

        private static Vec3 ToVec3(Vector3 v) => new Vec3(v.x, v.y, v.z);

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

        // Öncelik: hazır collider'lar, yarım mesh, sıradaki parça, sonra sökme. Yalnızca arka plan işi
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

        private void BeginBuilding(CellPart part)
        {
            loadedParts.Add(part);
            Aabb bounds = Chunk3Math.BoundsOf(settings, part.Chunk);
            geometryBuilder.Build(FindCell(part.CellId), bounds, geometry);
            if (geometry.IsEmpty) return;

            // Core double kullanır; float'a dönüşüm yalnızca burada, sahneye koyarken yapılır.
            var position = new Vector3((float)bounds.Min.X, (float)bounds.Min.Y, (float)bounds.Min.Z);
            buildingView = pool.Get();
            buildingView.Begin(part, position, IsRendered(part));
            views.Add(part, buildingView);
        }

        // Kuyruktaki her parçanın hücresi bu iki listeden birindedir; listeler kısadır.
        private StructureCell FindCell(ulong cellId)
        {
            for (int i = 0; i < rendered.Count; i++) if (rendered[i].Id == cellId) return rendered[i];
            for (int i = 0; i < prepared.Count; i++) if (prepared[i].Id == cellId) return prepared[i];
            throw new KeyNotFoundException($"Planda olmayan hücre: {cellId:X}");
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
            BakedPartCount++;
        }

        private void ClampSettings()
        {
            loadRadius = Mathf.Clamp(loadRadius, 1, 16);
            verticalRadius = Mathf.Clamp(verticalRadius, 0, 8);
            unloadMargin = Mathf.Clamp(unloadMargin, 0, 16);
            buildBudgetMs = Mathf.Max(0f, buildBudgetMs);
            maxPortalHops = Mathf.Clamp(maxPortalHops, 0, 16);
            visibilityGraceSeconds = Mathf.Max(0f, visibilityGraceSeconds);
        }
    }
}
