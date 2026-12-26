using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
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
    /// <para>
    /// Uzak halka (farRangeMeters > yakın yarıçap): yakın kutunun ötesinde, sisin bittiği yere kadar görünen
    /// hücreler LOD olarak, collider'sız çizilir (FarRing). Görünürlük ikisi için tek listedir. Yakın
    /// parça, uzak karşılığı hazır olmadan sökülmez; uzak parça, yakın karşılığı çizilince aynı karede kapanır.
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

        [Tooltip("Kapı ve vent modelleri (kapı model standardı). Boşsa gri kutular.")]
        [SerializeField] private DoorModelSet doorModels;

        [Tooltip("Hazır oda modülleri (prefab + Bake). Kapılar açıldıkça büyüme şablonu olarak da seçilir. Boşsa modül yok.")]
        [SerializeField] private ModuleLibrary moduleLibrary;
        [Tooltip("En çok bu kadar portal ötedeki hücre görünür.")]
        [SerializeField] private int maxPortalHops = CellVisibility.DefaultMaxPortalHops;
        [Tooltip("Görünmez olan hücrenin geometrisi bu kadar saniye daha saklanır.")]
        [SerializeField] private float visibilityGraceSeconds = (float)CellStreamingPlanner.DefaultGraceSeconds;
        [Tooltip("Uzak halkanın (LOD, collider'sız) uzandığı mesafe; sis bunun yarısında başlar, burada biter. " +
                 "Yakın yarıçaptan küçükse uzak halka kapalıdır (metre).")]
        [SerializeField] private float farRangeMeters = DefaultFarRangeMeters;

        private readonly WorldSettings settings = WorldSettings.Default;
        private SiteStructureSource source = new SiteStructureSource();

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
        private ModuleViewSet modules;

        // Görünürlüğün en son hesaplandığı kapı durumu.
        private int seenDoorVersion;

        // Kapı açılınca üretim (M8): karar verilmiş, arkası kurulunca açılacak kapı.
        private GrowthEngine growth;
        private int seenLedgerVersion;
        private bool hasPendingDoor;
        private ulong pendingDoor;
        private ulong pendingCell;
        private bool hasTargetSite;
        private bool isNoclip;
        private bool showAllCells;

        // Geometrisi hazır, mesh'i henüz yüklenmemiş görünüm.
        private ChunkView3D buildingView;
        private int nextLoadIndex;

        // Uzak halka ve uzak karşılığı hazır olunca sökülecek yakın parçalar.
        private FarRing far;
        private Func<CellPart, bool> isInteriorReady;
        private readonly HashSet<CellPart> deferredUnloads = new HashSet<CellPart>();

        /// <summary>Sahnedeki varsayılan uzak halka mesafesi (metre).</summary>
        public const float DefaultFarRangeMeters = 512f;

        public override int LoadRadius => loadRadius;
        public int WorldSeed => worldSeed;
        public override float ChunkWorldSize => (float)settings.ChunkWorldSizeMeters;
        public int VerticalRadius => verticalRadius;

        /// <summary>Uzak halka açık mı (yakın yarıçaptan uzun bir mesafe verilmiş mi)?</summary>
        public bool HasFarRing => farRangeMeters > loadRadius * settings.ChunkWorldSizeMeters;

        public float FarRangeMeters => farRangeMeters;

        public override float FogEndMeters => HasFarRing ? farRangeMeters : base.FogEndMeters;
        public override float FogStartMeters => HasFarRing ? farRangeMeters * 0.5f : base.FogStartMeters;

        /// <summary>Uzak halkada kurulu parçalar (boşlar dahil), dolu olanlar ve kuyrukta bekleyenler.</summary>
        public int FarLoadedPartCount => far != null ? far.LoadedPartCount : 0;
        public int FarFilledPartCount => far != null ? far.FilledPartCount : 0;
        public int FarQueuedPartCount => far != null ? far.QueuedPartCount : 0;

        /// <summary>Uzak karşılığı hazır olunca sökülecek yakın parçalar.</summary>
        public int DeferredUnloadCount => deferredUnloads.Count;

        /// <summary>Yakın halka bu parçayı çiziyor mu (mesh'i yüklü ya da parça boş)?</summary>
        public bool IsNearCovering(CellPart part) => IsCoveredByNear(part);

        /// <summary>Uzak halka bu parçayı çiziyor mu (görünümü açık ya da parça boş)?</summary>
        public bool IsFarShowing(CellPart part) =>
            far != null && far.IsReady(part) && far.IsRendered(part.CellId) &&
            (!far.TryGetView(part, out ChunkView3D view) || view.IsShown);

        /// <summary>Yakın ve uzak halkada şu an çizilen üçgenler (kapılar hariç).</summary>
        public long CountDrawnTriangles()
        {
            long count = 0;
            foreach (ChunkView3D view in views.Values) count += view.DrawnTriangleCount;
            if (far == null) return count;

            far.GetViews(scratchViews);
            for (int i = 0; i < scratchViews.Count; i++) count += scratchViews[i].DrawnTriangleCount;
            scratchViews.Clear();
            return count;
        }

        private readonly List<ChunkView3D> scratchViews = new List<ChunkView3D>();

        /// <summary>Uzak halkanın bütün görünümleri (testler için; liste temizlenip doldurulur).</summary>
        public void GetFarViews(List<ChunkView3D> result)
        {
            result.Clear();
            far?.GetViews(result);
        }

        /// <summary>Uzak halkanın parça görünümü (testler için).</summary>
        public bool TryGetFarView(CellPart part, out ChunkView3D view)
        {
            view = null;
            return far != null && far.TryGetView(part, out view);
        }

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

        /// <summary>Son Refresh'in parçaları (milisaniye): görünürlük, plan (yakın + uzak) ve yakın çevreyi kurma.</summary>
        public float LastVisibilityMs { get; private set; }
        public float LastPlanMs { get; private set; }
        public float LastNeighborhoodMs { get; private set; }

        /// <summary>Son Refresh'in yapıldığı kare (Time.frameCount).</summary>
        public int LastRefreshFrame { get; private set; } = -1;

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
        public bool IsIdle => BuildingPartCount == 0 && QueuedPartCount == 0 && releaseQueue.Count == 0 &&
                              (far == null || far.IsIdle);

        /// <summary>Yaratılan parça görünümleri (yakın ve uzak havuz).</summary>
        public long ViewsCreated => (pool != null ? pool.Created : 0) + (far != null ? far.ViewsCreated : 0);
        public long ViewsReused => pool != null ? pool.Reused : 0;
        public long DoorsCreated => doors != null ? doors.Created : 0;
        public int DoorCount => doors != null ? doors.ActiveCount : 0;

        /// <summary>Akışın yarattığı GameObject'ler (havuzda bekleyenler dahil).</summary>
        public int GameObjectCount => pool != null
            ? 2 + alive.Count * ChunkView3D.GameObjectsPerView + doors.AliveCount * DoorView.GameObjectsPerView +
              (far != null ? 1 + far.ViewCount * ChunkView3D.GameObjectsPerView : 0) +
              (modules != null ? 1 + modules.InstanceCount : 0)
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
            float visibilityGraceSeconds = (float)CellStreamingPlanner.DefaultGraceSeconds, float farRangeMeters = 0f)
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
            this.farRangeMeters = farRangeMeters;
            ClampSettings();
        }

        /// <summary>Kapı modellerini koddan verir (testler için). Awake'ten önce çağrılmalıdır.</summary>
        public void UseDoorModels(DoorModelSet models)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: UseDoorModels, Awake'ten önce çağrılmalı.", this);
                return;
            }

            doorModels = models;
        }

        /// <summary>Modül kütüphanesini koddan verir (testler için). Awake'ten önce çağrılmalıdır.</summary>
        public void UseModules(ModuleLibrary library)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: UseModules, Awake'ten önce çağrılmalı.", this);
                return;
            }

            moduleLibrary = library;
        }

        /// <summary>
        /// Dünya tanımını (katman listesi) değiştirir; testler ve deneme katmanları için. Awake'ten önce çağrılmalıdır.
        /// </summary>
        public void UseDefinition(WorldDefinition definition)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: UseDefinition, Awake'ten önce çağrılmalı.", this);
                return;
            }

            source = new SiteStructureSource(definition: definition);
        }

        /// <summary>Kapı açılınca üretim ve kaydı (Awake'ten sonra).</summary>
        public GrowthEngine Growth => growth;

        /// <summary>Arkası kurulmayı bekleyen, açılacak kapı mı?</summary>
        public bool IsOpeningDoor(DoorView door) => hasPendingDoor && door != null && door.DoorId == pendingDoor;

        /// <summary>Çözülmemiş ama henüz büyüyemeyen açıklık mı (vent, kapak: aşama 2)?</summary>
        public bool IsNotYetOpenable(DoorView door) =>
            door != null && growth.IsUnresolved(door.Portal) && !GrowthEngine.CanGrow(door.Portal);

        /// <summary>Son kapı açma denemesinin ana iş parçacığı süresi (karar + yenileme, ms).</summary>
        public float LastDoorAttemptMs { get; private set; }

        /// <summary>Görünen modüllerin prefab içerikleri (modül yoksa null).</summary>
        internal ModuleViewSet Modules => modules;

        /// <summary>Modülün sahnedeki örneği (görünürse).</summary>
        public bool TryGetModuleInstance(Core.Modules.ModulePlacement placement, out GameObject instance)
        {
            instance = null;
            return modules != null && modules.TryGetInstance(placement, out instance);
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
            if (hasPendingDoor) return door.DoorId == pendingDoor;
            if (door.State == DoorState.Closed && !door.IsMoving && growth.IsUnresolved(door.Portal))
            {
                // Vent ve kapak aşama 2'de büyür; o zamana kadar açılmaz, karar da verilmez.
                return GrowthEngine.CanGrow(door.Portal) && TryGrowBehind(door);
            }

            if (!door.TryToggle()) return false;
            if (seenDoorVersion != doorStates.Version) Refresh();
            return true;
        }

        // Çözülmemiş kapı: karar bu karede verilir; kapı, arkası çizilip collider'ı hazır olunca açılır (boşluk
        // görünmez). Kilitlenirse false (ipucu "Kilitli" olur).
        private bool TryGrowBehind(DoorView door)
        {
            long start = Stopwatch.GetTimestamp();
            StructureCell owner = door.Owner;
            LedgerEntry entry = growth.Open(owner, owner.IndexOfSlot(door.Portal.Slot));
            bool grew = entry != null && entry.Outcome != GrowthOutcome.Locked;
            if (grew)
            {
                hasPendingDoor = true;
                pendingDoor = WorldLedger.DoorOf(entry);
                pendingCell = growth.Ledger.CellBehind(entry, owner.Id);
            }

            // Kapı yeniden yerleşir: arkası büyüdüyse öbür tarafın çerçevesiyle.
            doors.Forget(door.DoorId);
            Refresh();
            LastDoorAttemptMs = Milliseconds(start, Stopwatch.GetTimestamp());
            return grew;
        }

        // Bekleyen kapının arkası kurulduysa kapıyı açar. Kapı sahneden çıktıysa (oyuncu uzaklaştı) vazgeçer.
        // Arkası çizilmeden ve collider'ı hazır olmadan kapı açılmaz.
        private void OpenPendingDoor()
        {
            if (!hasPendingDoor) return;

            if (!doors.TryGet(pendingDoor, out DoorView view))
            {
                hasPendingDoor = false;
                return;
            }

            if (!IsCellBuilt(pendingCell)) return;

            hasPendingDoor = false;
            if (view.State != DoorState.Closed) return;

            view.TryToggle();
            if (seenDoorVersion != doorStates.Version) Refresh();
        }

        // Hücrenin istenen bütün parçaları kuruldu ve collider'ları hazır mı?
        private bool IsCellBuilt(ulong cellId)
        {
            // Plan hücreyi henüz görmediyse beklenir (kapalı kapının arkası Prepared olur).
            if (planner.GetTier(cellId) == CellTier.Hidden) return false;

            for (int i = nextLoadIndex; i < loadQueue.Count; i++)
            {
                if (loadQueue[i].CellId == cellId) return false;
            }

            if (buildingView != null && buildingView.Part.CellId == cellId) return false;
            for (int i = 0; i < baking.Count; i++)
            {
                if (baking[i].Part.CellId == cellId) return false;
            }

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
            double nearRange = loadRadius * settings.ChunkWorldSizeMeters;
            visibility = new CellVisibility(
                source, worldSeed, HasFarRing ? farRangeMeters : nearRange, maxPortalHops);
            planner = new CellStreamingPlanner(
                settings, new ChunkStreamingPlanner3D(loadRadius, verticalRadius, unloadMargin), visibilityGraceSeconds);
            isInteriorReady = IsInteriorReady;
            UseLibraryForGrowth();
            growth = source.Growth(worldSeed);
            growth.ReportError = message => Debug.LogError(message, this);
            growth.WarmUp();
            CreatePool();
            doors.Locks = growth;
            PrepareSitesAround(target.position);
            Refresh();
        }

        // Kütüphanedeki hazır modüller büyüyebilen şablon olur (motor değişmeden).
        private void UseLibraryForGrowth()
        {
            if (moduleLibrary == null || source.TryGetGrowth(worldSeed, out _)) return;

            if (moduleLibrary.TryBuildCatalog(out Core.Modules.ModuleCatalog catalog, out List<string> errors))
            {
                source.UseGrowth(GrowthCatalog.CreateDefault(catalog));
                return;
            }

            Debug.LogError("ChunkStreamer3D: modül kütüphanesi geçersiz, yalnızca prosedürel parçalar büyür:\n" +
                           string.Join("\n", errors), this);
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
            far?.Destroy();
            modules?.Destroy();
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
            modules?.Tick();
            if (NeedsRefresh()) Refresh();
            if (!IsIdle) WorkWithinBudget();
            OpenPendingDoor();
        }

        private void CreatePool()
        {
            Transform chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(transform, false);
            Transform doorRoot = new GameObject("Doors").transform;
            doorRoot.SetParent(transform, false);
            doors = new DoorViewSet(doorRoot, doorMaterial, source, worldSeed, doorStates, doorModels);
            if (moduleLibrary != null)
            {
                Transform moduleRoot = new GameObject("Modules").transform;
                moduleRoot.SetParent(transform, false);
                modules = new ModuleViewSet(moduleRoot, source, worldSeed, moduleLibrary);
            }

            float side = (float)settings.ChunkWorldSizeMeters;
            float height = (float)settings.ChunkHeightMeters;
            var bounds = new Bounds();
            bounds.SetMinMax(Vector3.zero, new Vector3(side, height, side));
            int groundLayer = FindGroundLayer();

            // Havuzun taban sınırı (chunk başına bir parça). Hücre başına parça olduğu için yoğun bölgede (B modunda
            // büyümüş parçalar) aynı anda binlerce görünüm gerekebilir: havuz en çok kullanılana kadar tutar, ikinci
            // geçişte yeniden üretmez.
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
                horizontal * horizontal * vertical, retainsPeak: true);

            if (!HasFarRing) return;

            Transform farRoot = new GameObject("FarChunks").transform;
            farRoot.SetParent(transform, false);
            int farRadius = Mathf.CeilToInt((float)(farRangeMeters / settings.ChunkWorldSizeMeters));
            int farVertical = Mathf.CeilToInt((float)(farRangeMeters / settings.ChunkHeightMeters));
            far = new FarRing(
                settings, new ChunkStreamingPlanner3D(farRadius, farVertical, unloadMargin), visibilityGraceSeconds,
                NearWillBuild, IsCoveredByNear, FindCell, OnFarReady, isInteriorReady,
                farRoot, wallMaterial, floorMaterial, ceilingMaterial, bounds);
        }

        // Yakın halka bu parçayı kuracak mı: hücresi çiziliyor ve chunk'ı yakın yükleme kutusunda.
        private bool NearWillBuild(CellPart part) =>
            IsRendered(part) &&
            Mathf.Abs(part.Chunk.X - TargetChunk.X) <= loadRadius &&
            Mathf.Abs(part.Chunk.Y - TargetChunk.Y) <= verticalRadius &&
            Mathf.Abs(part.Chunk.Z - TargetChunk.Z) <= loadRadius;

        // Yakın parça bu anahtarı çiziyor mu (mesh'i yüklü ya da boş)? O sırada uzak karşılığı çizilmez.
        private bool IsCoveredByNear(CellPart part) =>
            loadedParts.Contains(part) && IsRendered(part) && !(buildingView != null && buildingView.Part.Equals(part));

        // Uzak parça hazır: bekleyen yakın sökümü şimdi yapılır (aynı karede uzak parça açılır).
        private void OnFarReady(CellPart part)
        {
            if (deferredUnloads.Remove(part)) Unload(part);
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
                seenDoorVersion != doorStates.Version || seenLedgerVersion != growth.Ledger.Version ||
                Time.timeAsDouble >= planner.NextExpiry ||
                (far != null && Time.timeAsDouble >= far.NextExpiry);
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

            long planStart = Stopwatch.GetTimestamp();
            LastVisibilityMs = Milliseconds(start, planStart);

            // Sökülen kapı yarım kalan animasyonunu kaydedebilir; sürüm bu yüzden önce okunur.
            seenDoorVersion = doorStates.Version;
            seenLedgerVersion = growth.Ledger.Version;
            double chunk = settings.ChunkWorldSizeMeters;
            doors.Sync(rendered, eye, (loadRadius + 1) * chunk, (verticalRadius + 1) * settings.ChunkHeightMeters);
            modules?.Sync(rendered);

            planner.Plan(TargetChunk, rendered, prepared, Time.timeAsDouble, loadedParts, loadQueue, unloadList);
            nextLoadIndex = 0;
            far?.Plan(TargetChunk, rendered, Time.timeAsDouble);

            // Uzak halkanın isteyip henüz kuramadığı parçanın yakın karşılığı, uzak parça hazır olana kadar durur.
            deferredUnloads.Clear();
            for (int i = 0; i < unloadList.Count; i++)
            {
                CellPart part = unloadList[i];
                if (far != null && far.Wants(TargetChunk, part) && !far.IsReady(part)) deferredUnloads.Add(part);
                else Unload(part);
            }

            foreach (ChunkView3D view in views.Values) view.SetShown(IsRendered(view.Part));
            far?.UpdateShown();
            PrefetchInteriors();

            // Uçarken basılacak zemin yok: yakın parçalar da bütçeyle kurulur.
            long neighborhoodStart = Stopwatch.GetTimestamp();
            LastPlanMs = Milliseconds(planStart, neighborhoodStart);
            if (!isNoclip) BuildNeighborhoodNow();
            LastNeighborhoodMs = Milliseconds(neighborhoodStart, Stopwatch.GetTimestamp());
            LastRefreshMs = Milliseconds(start, Stopwatch.GetTimestamp());
            LastRefreshFrame = Time.frameCount;
            MaxRefreshMs = Mathf.Max(MaxRefreshMs, LastRefreshMs);
        }

        // Görünen (ve kapı arkasındaki) hücrelerin, yükleme penceresindeki iç dolgusu arka planda üretilir;
        // kuyruktaki parça kurulana kadar çoğu zaman hazırdır.
        private void PrefetchInteriors()
        {
            Aabb window = far != null ? Box(TargetChunk, far.Range.LoadRadius, far.Range.VerticalRadius) : LoadBox(TargetChunk);
            for (int i = 0; i < rendered.Count; i++) rendered[i].Interior?.Prefetch(window);
            for (int i = 0; i < prepared.Count; i++) prepared[i].Interior?.Prefetch(window);
        }

        // Parçanın iç dolgusu hazır mı (kurulumu ana iş parçacığında üretim yaptırmaz mı)?
        private bool IsInteriorReady(CellPart part)
        {
            ICellInterior interior = FindCell(part.CellId).Interior;
            return interior == null || interior.IsReady(Chunk3Math.BoundsOf(settings, part.Chunk));
        }

        // Kuyruğun başından en çok ReadyLookahead parça içinde iç dolgusu hazır olanı başa alır; yoksa false.
        internal static bool MoveReadyToFront(List<CellPart> queue, int start, Func<CellPart, bool> isReady)
        {
            int end = Math.Min(queue.Count, start + ReadyLookahead);
            for (int i = start; i < end; i++)
            {
                if (!isReady(queue[i])) continue;

                CellPart ready = queue[i];
                for (int k = i; k > start; k--) queue[k] = queue[k - 1];
                queue[start] = ready;
                return true;
            }

            return false;
        }

        internal const int ReadyLookahead = 64;

        private static float Milliseconds(long from, long to) => (float)((to - from) * 1000.0 / Stopwatch.Frequency);

        // Yükleme yarıçapındaki chunk'ların kutusu.
        private Aabb LoadBox(Chunk3Coord center) => Box(center, loadRadius, verticalRadius);

        private Aabb Box(Chunk3Coord center, int radius, int vertical)
        {
            Aabb low = Chunk3Math.BoundsOf(
                settings, new Chunk3Coord(center.X - radius, center.Y - vertical, center.Z - radius));
            Aabb high = Chunk3Math.BoundsOf(
                settings, new Chunk3Coord(center.X + radius, center.Y + vertical, center.Z + radius));
            return new Aabb(low.Min, high.Max);
        }

        // Yarım kalmış kurulum iptal edilir; arka plandaki iş bitince havuza döner.
        private void Unload(CellPart part)
        {
            loadedParts.Remove(part);
            far?.OnNearReleased(part);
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

        private bool skippedLastFrame;

        private void WorkWithinBudget()
        {
            // Aynı karede Refresh olduysa onun süresi bütçeden düşülür; Refresh'siz karede en az bir adım atılır
            // (iş hiç durmaz). Bir adım daha, tahmini süresi bütçeyi aşacaksa başlatılmaz.
            // Art arda iki kare atlanmaz: Refresh her karede pahalıysa (hızlı uçuş) kurma yine ilerler.
            bool refreshed = LastRefreshFrame == Time.frameCount;
            double budget = buildBudgetMs - (refreshed ? LastRefreshMs : 0f);
            if (refreshed && budget <= 0.0 && !skippedLastFrame)
            {
                skippedLastFrame = true;
                LastBuildMs = 0f;
                return;
            }

            skippedLastFrame = false;

            long start = Stopwatch.GetTimestamp();
            double elapsedMs = 0.0;
            bool worked;
            do
            {
                long stepStart = Stopwatch.GetTimestamp();
                worked = TryDoOneStep();
                long stepEnd = Stopwatch.GetTimestamp();
                double stepMs = (stepEnd - stepStart) * 1000.0 / Stopwatch.Frequency;

                // Yavaş sönen en büyük adım süresi: kısa adımlar arasında gelen uzun adımı da tahmin eder.
                if (worked) stepEstimateMs = Math.Max(stepEstimateMs * StepEstimateDecay, stepMs);
                if (worked && stepMs > LongestStepMs)
                {
                    LongestStepMs = (float)stepMs;
                    LongestStepKind = stepKind;
                }

                elapsedMs = (stepEnd - start) * 1000.0 / Stopwatch.Frequency;
            }
            while (worked && elapsedMs + stepEstimateMs < budget);

            JobHandle.ScheduleBatchedJobs();
            LastBuildMs = (float)elapsedMs;
        }

        private const double StepEstimateDecay = 0.98;
        private double stepEstimateMs;
        private string stepKind = "";

        /// <summary>Şimdiye kadarki en uzun tek iş adımı (milisaniye) ve türü; bölünemeyen adım bütçeyi aşabilir.</summary>
        public float LongestStepMs { get; private set; }
        public string LongestStepKind { get; private set; } = "";

        // Öncelik: hazır collider'lar, yarım mesh, sıradaki parça, sonra sökme. Yalnızca arka plan işi
        // bekleniyorsa false döner; ana iş parçacığı beklemez.
        private bool TryDoOneStep()
        {
            for (int i = 0; i < baking.Count; i++)
            {
                if (!baking[i].IsBakeCompleted) continue;
                FinishBaking(i);
                stepKind = "yakın collider";
                return true;
            }

            if (buildingView != null)
            {
                UploadBuilding();
                stepKind = "yakın mesh";
                return true;
            }

            // İç dolgusu henüz arka planda üretilen parça beklenir, sıradaki hazır olan kurulur.
            if (nextLoadIndex < loadQueue.Count && MoveReadyToFront(loadQueue, nextLoadIndex, isInteriorReady))
            {
                BeginBuilding(loadQueue[nextLoadIndex++]);
                stepKind = "yakın geometri";
                return true;
            }

            if (releaseQueue.Count == 0 || !releaseQueue.Peek().IsBakeCompleted)
            {
                if (far == null || !far.TryDoOneStep()) return false;
                stepKind = far.LastStepKind;
                return true;
            }

            ChunkView3D view = releaseQueue.Dequeue();
            view.Release();
            pool.Release(view);
            stepKind = "yakın söküm";
            return true;
        }

        private void BeginBuilding(CellPart part)
        {
            loadedParts.Add(part);
            Aabb bounds = Chunk3Math.BoundsOf(settings, part.Chunk);
            geometryBuilder.Build(FindCell(part.CellId), bounds, geometry);
            if (geometry.IsEmpty)
            {
                far?.OnNearCovered(part);
                return;
            }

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
            ChunkView3D view = buildingView;
            view.UploadAndStartBake(geometry);
            baking.Add(view);
            buildingView = null;

            // Yakın parça bu karede çizilmeye başlar; uzak karşılığı aynı karede kapanır.
            far?.OnNearCovered(view.Part);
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
            farRangeMeters = Mathf.Clamp(farRangeMeters, 0f, 1024f);
        }
    }
}
