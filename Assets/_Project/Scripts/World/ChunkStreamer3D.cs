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
using UnityEngine.Scripting;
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
        [Tooltip("Koridor ve merdiven kiti (Tools > ProjectProceduralPlaytime > Kit Kur). Boşsa çıplak duvarlar. Yalnızca tesis yerleşiminde.")]
        [SerializeField] private KitSet kit;
        [Tooltip("Dünyanın yerleşimi: tesis (varsayılan) ya da eski şaft iskeleti.")]
        [SerializeField] private WorldLayout layout = WorldLayout.Facility;
        [Tooltip("Tesis verisi (alanlar, bağlantı türleri, iniş kuralları, kural satırları; docs/LORE.md). Boşsa başlangıç verisi.")]
        [SerializeField] private LoreAsset lore;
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

        // Görünürlük sınırındaki açıklıklar (arkası çizilmez): açıksa koyu panelle kapanır; kapıları beklemeden açılır.
        private readonly List<CappedPortal> capped = new List<CappedPortal>();
        private readonly HashSet<ulong> cappedDoors = new HashSet<ulong>();
        private CappedPanelSet panels;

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
        private KitViewSet kitViews;
        private KitPropSet props;
        private readonly CellLayers layers = new CellLayers();
        private LampLightSet lampLights;
        private AlarmLightSet alarmLights;
        private FloorPalette floors;
        private AreaStripes stripes;
        private SupportMouths mouths;
        private SupportLightSet supportLights;
        private Material litCeiling;
        private bool isLampLit = true;

        // Görünürlüğün en son hesaplandığı kapı durumu.
        private int seenDoorVersion;

        // Kapı açılınca üretim (M8): karar verilmiş, arkası kurulunca açılacak kapı.
        private GrowthEngine growth;
        private int seenLedgerVersion;
        private readonly List<DoorRequest> doorRequests = new List<DoorRequest>();
        private readonly Dictionary<ulong, PendingDoor> waitingDoors = new Dictionary<ulong, PendingDoor>();
        private readonly List<ulong> readyDoors = new List<ulong>();
        private bool hasTargetSite;
        private bool isNoclip;
        private bool showAllCells;

        // Geometrisi hazır, mesh'i henüz yüklenmemiş görünüm.
        private ChunkView3D buildingView;
        private int nextLoadIndex;

        // Uzak halka ve uzak karşılığı hazır olunca sökülecek yakın parçalar.
        private FarRing far;

        // Uzun sıçramanın (sonsuz düşüşte tepeye) varış yeri: önceden kurulur, sıçrama karesinde far ile yer değiştirir.
        private FarRing ahead;
        private bool isJumpPrepared;
        private Chunk3Coord jumpChunk;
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

        /// <summary>
        /// Şu an çizilen bütün parça görünümleri, yakın ve uzak halka (testler için; liste temizlenip doldurulur). Sonsuz
        /// düşüş testi taşınma karesinde görünen parça kümesini bununla karşılaştırır.
        /// </summary>
        public void GetShownViews(List<ChunkView3D> result)
        {
            result.Clear();
            foreach (ChunkView3D view in views.Values)
            {
                if (view.IsShown) result.Add(view);
            }

            if (far == null) return;

            far.GetViews(scratchViews);
            for (int i = 0; i < scratchViews.Count; i++)
            {
                if (scratchViews[i].IsShown) result.Add(scratchViews[i]);
            }

            scratchViews.Clear();
        }

        /// <summary>Uzak halkanın parça görünümü (testler için).</summary>
        public bool TryGetFarView(CellPart part, out ChunkView3D view)
        {
            view = null;
            return far != null && far.TryGetView(part, out view);
        }

        /// <summary>Hedefin bulunduğu chunk.</summary>
        public Chunk3Coord TargetChunk { get; private set; }

        /// <summary>Oyuncunun (hedefin) konumu; hedef yoksa sıfır.</summary>
        public Vector3 TargetPosition => target != null ? target.position : Vector3.zero;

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
                              (far == null || (far.IsIdle && ahead.IsIdle));

        /// <summary>Yaratılan parça görünümleri (yakın ve uzak havuz).</summary>
        public long ViewsCreated => (pool != null ? pool.Created : 0) + (far != null ? far.ViewsCreated + ahead.ViewsCreated : 0);
        public long ViewsReused => pool != null ? pool.Reused : 0;
        public long DoorsCreated => doors != null ? doors.Created : 0;
        public int DoorCount => doors != null ? doors.ActiveCount : 0;

        /// <summary>Akışın yarattığı GameObject'ler (havuzda bekleyenler dahil).</summary>
        public int GameObjectCount => pool != null
            ? 2 + alive.Count * ChunkView3D.GameObjectsPerView + doors.AliveCount * DoorView.GameObjectsPerView +
              (far != null ? 1 + (far.ViewCount + ahead.ViewCount) * ChunkView3D.GameObjectsPerView : 0) +
              (modules != null ? 1 + modules.InstanceCount : 0) + (kitViews != null ? 1 : 0) + 1 + panels.AliveCount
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
            float visibilityGraceSeconds = (float)CellStreamingPlanner.DefaultGraceSeconds, float farRangeMeters = 0f,
            int maxPortalHops = -1)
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
            if (maxPortalHops >= 0) this.maxPortalHops = maxPortalHops;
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

        /// <summary>Kiti koddan verir (testler için). Awake'ten önce çağrılmalıdır.</summary>
        public void UseKit(KitSet set)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: UseKit, Awake'ten önce çağrılmalı.", this);
                return;
            }

            kit = set;
        }

        /// <summary>Kit var mı ve son karede kaç örneği çizildi (HUD için)?</summary>
        public bool HasKit => kitViews != null;
        public int KitInstanceCount => kitViews != null ? kitViews.InstanceCount : 0;
        public int KitDrawCallCount => kitViews != null ? kitViews.DrawCallCount : 0;
        public int KitColliderCount => kitViews != null ? kitViews.ColliderCount : 0;

        /// <summary>Oyuncunun zemini yansıtacak kadar parlak mı ya da görünen su var mı (ekran uzayı yansıması ancak o zaman hesaplanır)?</summary>
        public bool HasReflection => VisibleWaterCount > 0 || floors != null && TargetCell != null && floors.IsReflecting(TargetCell.Id);

        /// <summary>Son karede suyu çizilen hücre sayısı.</summary>
        public int VisibleWaterCount => kitViews != null ? kitViews.VisibleWater : 0;

        /// <summary>Kitin ana iş parçacığındaki son karesi ve plan bekleyen işi (ölçüm için).</summary>
        public float LastKitMs => kitViews != null ? kitViews.LastTickMs : 0f;
        public bool IsKitIdle => kitViews == null || kitViews.IsIdle;

        /// <summary>Hücrenin kit planı (yapıldıysa): parçalar, çarpışma kutuları ve ışık adımı için lambalar.</summary>
        public bool TryGetKitPlan(ulong cellId, out Core.Kit.KitPlan plan)
        {
            plan = null;
            return kitViews != null && kitViews.TryGetPlan(cellId, out plan);
        }

        /// <summary>Lambalar gerçek ışık mı verir (kit varsa ve açıksa)? Kapalıyken eski düz gri görünüm.</summary>
        public bool IsLampLit
        {
            get => isLampLit && kitViews != null && kitViews.IsEnabled && Facility != null;
            set
            {
                isLampLit = value;
                ApplyLampLit();
            }
        }

        private void ApplyLampLit()
        {
            if (kitViews == null) return;

            kitViews.IsLampLit = IsLampLit;
            floors.IsLit = IsLampLit;
            // Nötr görünümde tavan hafifçe ışır; lambalar yanarken ışımaz.
            if (litCeiling != null) litCeiling.SetColor("_EmissionColor", IsLampLit ? Color.black : ceilingMaterial.GetColor("_EmissionColor"));
        }

        /// <summary>Işık yöneticisinin sayıları (HUD ve testler için).</summary>
        public int ShadowedLampCount => lampLights != null ? lampLights.ShadowedCount : 0;
        public int UnshadowedLampCount => lampLights != null ? lampLights.UnshadowedCount : 0;

        /// <summary>Koridor ve oda lambalarının bütün ışıkları (parlama ve uzak dilimler dahil).</summary>
        public int LampLightCount => lampLights != null ? lampLights.LightCount : 0;

        /// <summary>Kitin dışındaki gölgeli ışığın (el feneri) atlasta ayırdığı birim.</summary>
        public int ReservedShadowUnits { get; set; }

        /// <summary>Gölge atlasının kullanılan birimi (512'lik kare), ayak ve fener dahil; sığan en çok LampLightSet.AtlasUnits (testler).</summary>
        public int ShadowAtlasUnits => lampLights != null ? ReservedShadowUnits + lampLights.UsedUnits + alarmLights.UsedUnits + LampLightSet.SharpUnits * supportLights.ShadowedCount : 0;

        /// <summary>Elektrik olayının lambalara etkisi (PowerEvent yönetir; kitsizken null).</summary>
        internal LampOutage Outage => kitViews?.Outage;

        /// <summary>Oyuncunun bulunduğu yerin alanı; taşıyıcı ayakta LampOutage.SupportArea. Kitsiz yerde false.</summary>
        internal bool TryGetLampArea(out string area)
        {
            area = null;
            if (kitViews == null || TargetCell == null) return false;
            if (IsSupport(TargetCell)) area = LampOutage.SupportArea;
            else TryGetKitState(out area, out _);
            return area != null;
        }

        /// <summary>İleride yanan tek bir lamba (küçük olay).</summary>
        internal bool TryFindLamp(Vector3 from, Vector3 forward, float near, float far, out float phase)
        {
            phase = 0f;
            return kitViews != null && kitViews.TryFindLamp(from, forward, near, far, out phase);
        }

        /// <summary>Lambalar titrer mi (testler: parlaklık ölçerken kapatılır)?</summary>
        public bool IsFlickerOn
        {
            get => LampFlicker.IsOn;
            set => LampFlicker.IsOn = value;
        }

        /// <summary>Hücrenin ışık katmanı (testler).</summary>
        public uint LightLayerOf(ulong cellId) => layers.Of(cellId);

        /// <summary>Görünen hücreler (testler; liste temizlenip doldurulur).</summary>
        public void GetRenderedCells(List<StructureCell> output)
        {
            output.Clear();
            output.AddRange(rendered);
        }

        /// <summary>Işığı yanan döner alarmlar (testler).</summary>
        public int ActiveAlarmCount => alarmLights != null ? alarmLights.ActiveCount : 0;

        /// <summary>Son karede gölge, koridorun gölgesizi, ötekilerin gölgesizi ve koridorun parlaması nerede bitti (testler).</summary>
        internal Vector4 LampEnds => lampLights.Ends;
        internal KitViewSet KitViews => kitViews;
        internal KitPropSet Props => props;

        /// <summary>Fiziği uyanık eşya sayısı ve eşya işinin son karedeki süresi.</summary>
        public int AwakePropCount => props != null ? props.AwakeCount : 0;
        public float LastPropMs => props != null ? props.LastTickMs : 0f;

        public float LastLampMs => lampLights != null ? lampLights.LastTickMs : 0f;

        /// <summary>Şu an ışık veren lambaların hücreleri (testler için).</summary>
        public void CollectLitLampCells(List<ulong> output) => lampLights?.CollectLitCells(output);

        /// <summary>Lambaların kare işi; Update çağırır (testler bellek ayırmadığını bununla ölçer).</summary>
        public void TickLamps(float deltaTime)
        {
            if (lampLights == null) return;

            lampLights.UnitLimit = LampLightSet.AtlasUnits - supportLights.ReservedUnits - ReservedShadowUnits - alarmLights.UsedUnits;
            alarmLights.Tick(target.position, IsLampLit, Time.time);
            lampLights.Tick(target.position, IsLampLit, deltaTime, Time.time);
            supportLights.Tick(target.position, IsLampLit, TargetCell != null && IsSupport(TargetCell), lampLights.UsedUnits + alarmLights.UsedUnits + ReservedShadowUnits, deltaTime, Time.time);
        }

        /// <summary>Ayağın gerçek ışıkları ve bunlardan gölgeli olanlar (HUD, testler).</summary>
        public int SupportLightCount => supportLights != null ? supportLights.LightCount : 0;
        public float LastSupportLightMs => supportLights != null ? supportLights.LastTickMs : 0f;
        public int SupportShadowedCount => supportLights != null ? supportLights.ShadowedCount : 0;

        /// <summary>Ayakta şu an ışık veren her şey: haleler (erim 0) ve gerçek ışıklar (erim = menzil); testler için.</summary>
        public void CollectSupportGlow(List<(Vector3 Position, float Reach)> output) => supportLights?.CollectGlow(output);

        /// <summary>
        /// Oyuncunun bulunduğu alanın ışığı. isSupport: taşıyıcı ayakta (alanı yok, kendi satırı var). Kitsiz yerde
        /// (hücre dışı) false.
        /// </summary>
        public bool TryGetLighting(out Core.Kit.KitLighting lighting, out bool isSupport)
        {
            lighting = default;
            isSupport = false;
            if (kitViews == null || TargetCell == null) return false;

            isSupport = IsSupport(TargetCell);
            if (isSupport) return true;

            string area = TryGetKitState(out string id, out _) ? id : null;
            if (area == null && TargetCell.Id != Core.Sites.Layers.FacilityEntranceLayer.HallId) return false;

            lighting = kitViews.History.RuleOf(area ?? growth.Ledger.Facility.Catalog.StartAreaId).Lighting;
            return true;
        }

        /// <summary>Taşıyıcı ayağın ışık satırı (kitsizken null).</summary>
        public SupportLightData SupportLight => kitViews != null ? kit.Support : null;

        /// <summary>
        /// Taşıyıcı ayağın karanlığı (0-1), yalnızca konumdan: ayakta 1; ayağa giden galeride büyük kapıya FadeMeters kala
        /// 0'dan başlar, eşikte 1'dir; başka yerde 0.
        /// </summary>
        public float SupportDarkness
        {
            get
            {
                if (kitViews == null || TargetCell == null) return 0f;
                if (IsSupport(TargetCell)) return 1f;

                float range = kit.Support.FadeMeters;
                return IsGallery(TargetCell) && mouths.TryGetDistance(target.position, range, out float distance)
                    ? Mathf.SmoothStep(1f, 0f, distance / range)
                    : 0f;
            }
        }

        private bool IsGallery(StructureCell cell) =>
            growth.Ledger.TryGetPiece(cell.Id, out GrowthPiece piece) &&
            growth.Ledger.Facility.TryGetPiece(piece.Index, out Core.Facility.FacilityPieceInfo info) && info.Kind == Core.Facility.FacilityPieceKind.Gallery;

        private bool IsSupport(StructureCell cell) =>
            cell.Kind == CellKind.Shaft && growth.Ledger.TryGetPiece(cell.Id, out GrowthPiece piece) && piece.Shape is Core.Facility.FacilitySupportShape;

        /// <summary>Kit çizilsin (ve çarpışsın) mı? Kapalıyken eski görünüm: korkuluk katıları çizilir.</summary>
        public bool IsKitShown
        {
            get => kitViews != null && kitViews.IsEnabled;
            set
            {
                if (kitViews == null || kitViews.IsEnabled == value) return;

                kitViews.IsEnabled = value;
                ApplyLampLit();
                foreach (ChunkView3D view in views.Values) view.SetRailsShown(!value);
            }
        }

        /// <summary>Hedefin bulunduğu parçanın alanı ve yıpranması (kitsiz ya da iskelette false).</summary>
        public bool TryGetKitState(out string areaId, out int wear)
        {
            areaId = null;
            wear = 0;
            if (kitViews == null || TargetCell == null || !growth.Ledger.TryGetPiece(TargetCell.Id, out GrowthPiece piece)) return false;
            if (piece.Index >= kitViews.History.Count) return false;

            Core.Kit.KitPieceState state = kitViews.History.Get(piece.Index);
            areaId = state.AreaId;
            wear = state.Wear;
            return true;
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
            definitionSet = true;
        }

        private bool definitionSet;

        /// <summary>Tesis yerleşiminin planlayıcısı (eski dünyada null; Awake'ten sonra).</summary>
        public Core.Facility.FacilityPlanner Facility => growth?.Facility;

        /// <summary>Kapı açılınca üretim ve kaydı (Awake'ten sonra).</summary>
        public GrowthEngine Growth => growth;

        /// <summary>Arkası kurulmayı bekleyen, açılacak kapı mı?</summary>
        public bool IsOpeningDoor(DoorView door) => door != null && IsWaitingToOpen(door.DoorId);

        /// <summary>Oyuncunun istek kimliği (RequestOpen'daki isteyen).</summary>
        public const int PlayerRequester = 0;

        /// <summary>Takipçinin istek kimliği: yalnızca açık kapıyı kapatır, hiç açmaz.</summary>
        public const int StalkerRequester = 1;

        /// <summary>Çözülmemiş ama henüz büyüyemeyen açıklık mı (vent, kapak: aşama 2)?</summary>
        public bool IsNotYetOpenable(DoorView door) =>
            door != null && growth.IsUnresolved(door.Portal) && !GrowthEngine.CanGrow(door.Portal);

        /// <summary>Son kapı açma denemesinin ana iş parçacığı süresi (karar + yenileme, ms).</summary>
        public float LastDoorAttemptMs { get; private set; }

        /// <summary>En uzun kapı kararı karesi (ms).</summary>
        public float LongestDoorAttemptMs { get; private set; }

        /// <summary>E'den (istekten) kapının kıpırdamasına kadar geçen süre: son ve en uzun (ms).</summary>
        public float LastDoorOpenDelayMs { get; private set; }
        public float LongestDoorOpenDelayMs { get; private set; }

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
        /// Kapıyı açmaya ya da kapatmaya başlar (testler ve eski çağrılar için). Çözülmemiş kapının kararı
        /// beklemeden, bu çağrıda verilir. Kapının arasında biri varken kapatılamaz, false döner.
        /// </summary>
        public bool TryToggleDoor(DoorView door)
        {
            if (door == null) return false;

            bool isOpen = door.State != DoorState.Closed && !door.IsClosing;
            DoorRequestResult result = isOpen
                ? RequestClose(DoorAddress.Of(door), PlayerRequester)
                : RequestOpen(DoorAddress.Of(door), PlayerRequester, false);
            if (result == DoorRequestResult.Pending) ProcessDoorRequests(true);
            return result == DoorRequestResult.Started ||
                   (result == DoorRequestResult.Pending && IsWaitingToOpen(door.DoorId));
        }

        /// <summary>
        /// Kapıyı açma isteği: oyuncudan, ekrandan ve kapının görünümünden bağımsız tek giriş noktası (ileride
        /// canavarlar ve öbür oyuncular da). Kararı verilmiş kapı hemen açılmaya başlar; çözülmemiş kapı sıraya
        /// girer, kararı bu karenin sonunda (bütçe içinde) verilir ve arkası kurulunca açılır. Görünmeyen ya da
        /// uzaktaki kapının kararı da hemen verilir, görünümü oyuncu yaklaşınca açık gelir. force şimdilik normal
        /// açma gibidir.
        /// </summary>
        public DoorRequestResult RequestOpen(in DoorAddress address, int requester, bool force)
        {
            if (!address.IsValid || growth == null) return DoorRequestResult.Invalid;

            ulong id = address.DoorId;
            if (IsRequested(id) || waitingDoors.ContainsKey(id)) return DoorRequestResult.Pending;
            if (!TryResolve(address, out StructureCell cell, out int index)) return DoorRequestResult.Invalid;

            CellPortal portal = cell.Portals[index];
            if (portal.Kind != EdgeState.Door) return DoorRequestResult.Invalid;
            if (growth.IsUnresolved(portal))
            {
                // Vent ve kapak aşama 2'de büyür; o zamana kadar açılmaz, karar da verilmez.
                if (!GrowthEngine.CanGrow(portal)) return DoorRequestResult.NotYetOpenable;

                doorRequests.Add(new DoorRequest(address, Time.frameCount, Stopwatch.GetTimestamp(), requester, force));
                return DoorRequestResult.Pending;
            }

            if (growth.IsLocked(portal, out _)) return DoorRequestResult.Locked;
            return OpenDecided(cell.Id, portal, Stopwatch.GetTimestamp());
        }

        /// <summary>Kapıyı kapatma isteği. Kanatların arasında bir gövde varsa Blocked.</summary>
        public DoorRequestResult RequestClose(in DoorAddress address, int requester)
        {
            if (!address.IsValid || growth == null) return DoorRequestResult.Invalid;
            if (!TryResolve(address, out StructureCell cell, out int index)) return DoorRequestResult.Invalid;

            CellPortal portal = cell.Portals[index];
            if (portal.Kind != EdgeState.Door) return DoorRequestResult.Invalid;

            // Açılmayı bekleyen kapı kapatılırsa bekleme biter; karar kalır.
            waitingDoors.Remove(portal.DoorId);
            if (doors.TryGet(portal.DoorId, out DoorView view))
            {
                if (view.State == DoorState.Closed || view.IsClosing) return DoorRequestResult.AlreadyDone;
                if (!view.TryToggle()) return DoorRequestResult.Blocked;

                if (seenDoorVersion != doorStates.Version) Refresh();
                return DoorRequestResult.Started;
            }

            if (doorStates.Get(portal) == DoorState.Closed) return DoorRequestResult.AlreadyDone;
            doorStates.Set(portal, DoorState.Closed);
            return DoorRequestResult.Started;
        }

        /// <summary>Kapının durumu (görünümü sahnede olmasa da).</summary>
        public DoorState GetDoorState(in DoorAddress address) =>
            TryResolve(address, out StructureCell cell, out int index) ? doorStates.Get(cell.Portals[index]) : DoorState.Closed;

        /// <summary>Bekleyen kapıların durumu (tanı için; çağrıldığında metin üretir).</summary>
        public string DescribePendingDoors()
        {
            var text = new System.Text.StringBuilder();
            text.Append("sırada ").Append(doorRequests.Count).Append(", bekleyen ").Append(waitingDoors.Count);
            foreach (KeyValuePair<ulong, PendingDoor> pair in waitingDoors)
            {
                bool inScene = doors.TryGet(pair.Key, out DoorView view);
                text.Append("\n  ").Append(pair.Key.ToString("X")).Append(": görünüm ").Append(inScene)
                    .Append(inScene ? ", durum " + view.State : "").Append(", arkası ").Append(pair.Value.CellBehind.ToString("X"))
                    .Append(" kademe ").Append(planner.GetTier(pair.Value.CellBehind)).Append(", kurulu ").Append(IsCellBuilt(pair.Value.CellBehind));
            }

            return text.ToString();
        }

        /// <summary>Sırada (kararı verilmemiş) ya da arkası kurulmayı bekleyen kapı sayısı.</summary>
        public int PendingDoorCount => doorRequests.Count + waitingDoors.Count;

        // Kararı verilmiş, açılabilir kapı: görünümü varsa arkası kurulunca (ya da hemen) kıpırdar; yoksa durumu
        // doğrudan açık olur.
        private DoorRequestResult OpenDecided(ulong ownerId, in CellPortal portal, long timestamp)
        {
            if (doors.TryGet(portal.DoorId, out DoorView view))
            {
                if (view.State != DoorState.Closed && !view.IsClosing) return DoorRequestResult.AlreadyDone;

                if (view.State == DoorState.Closed && growth.Ledger.TryGetEntry(portal.DoorId, out LedgerEntry entry) &&
                    entry.Outcome != GrowthOutcome.Locked && !IsCellBuilt(growth.Ledger.CellBehind(entry, ownerId)))
                {
                    waitingDoors[portal.DoorId] = new PendingDoor(portal, growth.Ledger.CellBehind(entry, ownerId), timestamp);
                    return DoorRequestResult.Pending;
                }

                if (!view.TryToggle()) return DoorRequestResult.Locked;

                NoteDoorMoved(timestamp);
                if (seenDoorVersion != doorStates.Version) Refresh();
                return DoorRequestResult.Started;
            }

            if (doorStates.Get(portal) != DoorState.Closed) return DoorRequestResult.AlreadyDone;
            doorStates.Set(portal, DoorState.Open);
            return DoorRequestResult.Started;
        }

        // Sıradaki istekler (kare, kapı kimliği) sırasıyla karara bağlanır; kare bütçesi dolunca kalanlar sonraki
        // kareye kalır (en az bir karar her kare). now: bütçe beklemeden hepsi (TryToggleDoor).
        private void ProcessDoorRequests(bool now)
        {
            if (doorRequests.Count == 0) return;

            long start = Stopwatch.GetTimestamp();
            doorRequests.Sort(DoorRequest.ByOrder);
            int done = 0;
            while (done < doorRequests.Count)
            {
                if (!now && done > 0 && Milliseconds(start, Stopwatch.GetTimestamp()) >= buildBudgetMs) break;

                Decide(doorRequests[done]);
                done++;
            }

            doorRequests.RemoveRange(0, done);

            // Kapılar yeniden yerleşir: arkası büyüdüyse öbür tarafın çerçevesiyle.
            Refresh();
            LastDoorAttemptMs = Milliseconds(start, Stopwatch.GetTimestamp());
            LongestDoorAttemptMs = Mathf.Max(LongestDoorAttemptMs, LastDoorAttemptMs);
        }

        // Çözülmemiş kapının kararı (kurallar a-d) bu karede verilir, kayda yazılır.
        private void Decide(in DoorRequest request)
        {
            if (!TryResolve(request.Address, out StructureCell owner, out int index)) return;

            CellPortal portal = owner.Portals[index];
            if (growth.IsUnresolved(portal))
            {
                LedgerEntry entry = growth.Open(owner, index);
                doors.Forget(portal.DoorId);
                if (entry == null || entry.Outcome == GrowthOutcome.Locked) return;

                // Kayıttan sonra hücre (parçaysa) yenilenmiş olabilir: portal güncel halinden okunur.
                if (TryResolve(request.Address, out owner, out index)) portal = owner.Portals[index];
                // Kural (a)'da kapı öbür tarafın portalı olabilir: bekleyen kapının kimliği kararın kapısıdır.
                waitingDoors[WorldLedger.DoorOf(entry)] = new PendingDoor(portal, growth.Ledger.CellBehind(entry, owner.Id), request.Timestamp);
                return;
            }

            // Bu arada öbür taraftan karar verildi (kural a): normal açma.
            if (!growth.IsLocked(portal, out _)) OpenDecided(owner.Id, portal, request.Timestamp);
        }

        // Bekleyen kapılar birbirinden bağımsız ilerler: görünümü varsa (oyuncu görebilir) arkası çizilip collider'ı
        // hazır olunca açılır; görünümü yoksa (uzakta) durumu doğrudan açık olur, oyuncu gelince açık görünür. İstek
        // iptal olmaz.
        private void OpenWaitingDoors()
        {
            if (waitingDoors.Count == 0) return;

            readyDoors.Clear();
            foreach (KeyValuePair<ulong, PendingDoor> pair in waitingDoors)
            {
                bool inScene = doors.TryGet(pair.Key, out _);

                // Görünümü yoksa durum doğrudan yazılır; yalnızca kapı bu portalın kendisiyse (kural a'da öbür
                // tarafın kapısı görünümü gelince açılır). Görünümü varsa kapı görünen bir hücrededir: arkası
                // kurulunca açılır. Tek istisna görünürlük sınırı: arkası portal sınırı ya da mesafe yüzünden hiç
                // çizilmeyecekse beklemeden açılır, açıklığı koyu panel kapatır (boşluk görünmez).
                bool ready = !inScene ? pair.Value.Portal.DoorId == pair.Key
                    : seenLedgerVersion == growth.Ledger.Version &&
                      (IsCellBuilt(pair.Value.CellBehind) || cappedDoors.Contains(pair.Key));
                if (ready) readyDoors.Add(pair.Key);
            }

            for (int i = 0; i < readyDoors.Count; i++)
            {
                ulong id = readyDoors[i];
                PendingDoor pending = waitingDoors[id];
                waitingDoors.Remove(id);
                if (doors.TryGet(id, out DoorView view))
                {
                    if (view.State != DoorState.Closed || !view.TryToggle()) continue;

                    NoteDoorMoved(pending.Timestamp);
                }
                else
                {
                    doorStates.Set(pending.Portal, DoorState.Open);
                }
            }

            if (seenDoorVersion != doorStates.Version) Refresh();
        }

        // E'den kapının kıpırdamasına kadar geçen süre (HUD).
        private void NoteDoorMoved(long requested)
        {
            LastDoorOpenDelayMs = Milliseconds(requested, Stopwatch.GetTimestamp());
            LongestDoorOpenDelayMs = Mathf.Max(LongestDoorOpenDelayMs, LastDoorOpenDelayMs);
        }

        private bool IsRequested(ulong doorId)
        {
            for (int i = 0; i < doorRequests.Count; i++)
            {
                if (doorRequests[i].Address.DoorId == doorId) return true;
            }

            return false;
        }

        private bool IsWaitingToOpen(ulong doorId) => IsRequested(doorId) || waitingDoors.ContainsKey(doorId);

        // Adresin güncel hücresi: büyümüş parçanın hücresi kayıttan (bağlantı eklenince yenilenir).
        private bool TryResolve(in DoorAddress address, out StructureCell cell, out int index)
        {
            cell = CurrentCell(address.Owner);
            index = cell != null ? cell.IndexOfSlot(address.Slot) : -1;
            return index >= 0;
        }

        /// <summary>
        /// Hücrenin güncel nesnesi (tek yol): büyümüş parçanın hücreleri bir kapısı bağlanınca yeniden kurulur (aynı
        /// kimlik, yeni nesne). Eski nesneyi saklayan yer (hedef hücre, kapı görünümü, adres) yeni bağlantıyı
        /// göremez; arkası çizilmez.
        /// </summary>
        public StructureCell CurrentCell(StructureCell cell) => source.Current(worldSeed, cell);

        /// <summary>Görünürlük sınırında kalan (arkası çizilmeyen) açıklık sayısı ve gösterilen koyu panel sayısı.</summary>
        public int CappedPortalCount => capped.Count;
        public int CappedPanelCount => panels != null ? panels.ActiveCount : 0;

        /// <summary>Hücrenin istenen bütün parçaları kuruldu ve collider'ları hazır mı (planda yoksa false)?</summary>
        public bool IsCellBuilt(ulong cellId)
        {
            // Plan hücreyi henüz görmediyse beklenir (kapalı kapının arkası Prepared olur).
            if (planner.GetTier(cellId) == CellTier.Hidden) return false;

            // Kitin planı ve kolonlarının collider'ları da hazır olmalı (kapı açılınca parça belirmesin).
            if (kitViews != null && !kitViews.IsReady(cellId)) return false;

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

        /// <summary>
        /// Hedefin bulunduğu hücrenin içinde, uzaktaki varış yerinin duvarlarını önceden kurar (yalnızca çizim). Her kare
        /// çağrılabilir; iş bütçeyle yayılır.
        /// </summary>
        public void PrepareJump(Vector3 destination)
        {
            if (ahead == null || TargetCell == null) return;

            Chunk3Coord chunk = ChunkAt(destination);
            if (isJumpPrepared && chunk == jumpChunk) return;

            isJumpPrepared = true;
            jumpChunk = chunk;
            TargetCell.Interior?.Prefetch(Box(chunk, ahead.Range.LoadRadius, ahead.Range.VerticalRadius));
            jumpCells.Clear();
            jumpCells.Add(TargetCell);
            ahead.Plan(chunk, jumpCells, Time.timeAsDouble);
        }

        private readonly List<StructureCell> jumpCells = new List<StructureCell>();

        /// <summary>Varış yeri kuruldu mu (testler)?</summary>
        public bool IsJumpReady => isJumpPrepared && ahead.QueuedPartCount == 0;

        /// <summary>Hedef varış yerine taşındı: hazır duvarlar uzak halka olur, eskisi bırakılır. Hız ve dönüşe dokunmaz.</summary>
        public void CommitJump()
        {
            if (!isJumpPrepared) return;

            (far, ahead) = (ahead, far);
            CancelJump();
            Refresh();
        }

        /// <summary>Hazırlık gereksiz kaldı (oyuncu bir yere bastı).</summary>
        public void CancelJump()
        {
            if (!isJumpPrepared) return;

            isJumpPrepared = false;
            ahead.Clear();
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
            GarbageCollector.incrementalTimeSliceNanoseconds = GcSliceNanoseconds;
            if (!definitionSet)
            {
                source = new SiteStructureSource(definition: layout == WorldLayout.Facility ? WorldDefinition.Facility : WorldDefinition.ShaftSites);
            }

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

            // Taşıyıcı ayak gibi ağır parçalar arka planda kurulur; hazır olana kadar akış onları görmez (kapı bekler).
            growth.Ledger.DeferUnreadyCells = true;
            growth.WarmUp();
            CreatePool();
            doors.Locks = growth;
            PrepareSitesAround(target.position);
            Refresh();
        }

        // Kütüphanedeki hazır modüller büyüyebilen şablon olur (motor değişmeden); lore verisi kuralları verir.
        private void UseLibraryForGrowth()
        {
            if (source.TryGetGrowth(worldSeed, out _)) return;

            Core.Facility.FacilityCatalog facility = null;
            if (lore != null && !lore.TryBuildFacility(out facility, out List<string> facilityErrors))
            {
                Debug.LogError("ChunkStreamer3D: tesis verisi geçersiz, başlangıç alanları kullanılıyor:\n" + string.Join("\n", facilityErrors), this);
                facility = null;
            }

            Core.Lore.LoreCatalog loreCatalog = null;
            if (lore != null && !lore.TryBuildCatalog(out loreCatalog, out List<string> loreErrors, facility))
            {
                Debug.LogError("ChunkStreamer3D: lore verisi geçersiz, başlangıç verisi kullanılıyor:\n" + string.Join("\n", loreErrors), this);
                loreCatalog = null;
            }

            GrowthCatalog growthCatalog = null;
            if (moduleLibrary != null)
            {
                if (moduleLibrary.TryBuildCatalog(out Core.Modules.ModuleCatalog catalog, out List<string> errors))
                {
                    growthCatalog = GrowthCatalog.CreateFor(source.Definition, catalog);
                }
                else
                {
                    Debug.LogError("ChunkStreamer3D: modül kütüphanesi geçersiz, yalnızca prosedürel parçalar büyür:\n" +
                                   string.Join("\n", errors), this);
                }
            }

            if (growthCatalog != null || loreCatalog != null || facility != null) source.UseGrowth(growthCatalog, null, loreCatalog, facility);
        }

        /// <summary>Lore verisini koddan verir (testler için). Awake'ten önce çağrılmalıdır.</summary>
        public void UseLore(LoreAsset asset)
        {
            if (pool != null)
            {
                Debug.LogError("ChunkStreamer3D: UseLore, Awake'ten önce çağrılmalı.", this);
                return;
            }

            lore = asset;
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
            panels?.Destroy();
            far?.Destroy();
            ahead?.Destroy();
            modules?.Destroy();
            props?.Destroy();
            kitViews?.Destroy();
            lampLights?.Destroy();
            alarmLights?.Destroy();
            stripes?.Destroy();
            floors?.Destroy();
            supportLights?.Destroy();
            if (litCeiling != null) Destroy(litCeiling);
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
            TickKit();
            TickLamps(Time.deltaTime);
            OpenWaitingDoors();
        }

        /// <summary>Kitin kare işi; Update çağırır (testler bellek ayırmadığını bununla ölçer).</summary>
        public void TickKit()
        {
            if (kitViews == null) return;

            props.Tick(target.position, target.forward, TargetCell, Time.deltaTime);
            kitViews.Tick(target.position);
            if (IsLampLit) stripes.Draw(target.position);
        }

        // Kapı istekleri karenin sonunda: bu karede gelen bütün istekler (hangi script önce çalışırsa çalışsın)
        // aynı sırayla (kare, kapı kimliği) karara bağlanır.
        private void LateUpdate()
        {
            if (target == null || growth == null) return;

            ProcessDoorRequests(false);
        }

        private void CreatePool()
        {
            Transform chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(transform, false);
            Transform doorRoot = new GameObject("Doors").transform;
            doorRoot.SetParent(transform, false);
            doors = new DoorViewSet(doorRoot, doorMaterial, source, worldSeed, doorStates, doorModels);
            Transform panelRoot = new GameObject("CappedPanels").transform;
            panelRoot.SetParent(transform, false);
            panels = new CappedPanelSet(panelRoot, doorMaterial);
            if (moduleLibrary != null)
            {
                Transform moduleRoot = new GameObject("Modules").transform;
                moduleRoot.SetParent(transform, false);
                modules = new ModuleViewSet(moduleRoot, source, worldSeed, moduleLibrary);
            }

            // Kit alanlara bağlıdır: yalnızca tesis yerleşiminde.
            if (kit != null && growth.Facility != null)
            {
                kitViews = new KitViewSet(transform, new Core.Kit.KitPlanner(new Core.Kit.KitHistory(worldSeed, growth.Ledger, kit.BuildTable())), kit);
                geometryBuilder.SeparateRails = true;
                props = new KitPropSet(transform, kitViews, kit, IsCellBuilt, worldSeed, target.GetComponentsInChildren<Collider>(true));
                lampLights = new LampLightSet(transform, kitViews, layers);
                alarmLights = new AlarmLightSet(transform, kitViews, layers);
                floors = new FloorPalette(growth.Ledger, kitViews.History, floorMaterial);
                stripes = new AreaStripes(floors, floorMaterial);
                mouths = new SupportMouths(growth.Ledger);
                supportLights = new SupportLightSet(transform, kit, growth.Ledger, layers, kitViews.Outage);
                if (ceilingMaterial != null) litCeiling = new Material(ceilingMaterial) { hideFlags = HideFlags.DontSave };
                ApplyLampLit();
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
                        chunkRoot, wallMaterial, floorMaterial, litCeiling != null ? litCeiling : ceilingMaterial, groundLayer, bounds);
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
            FarRing CreateRing() => new FarRing(
                settings, new ChunkStreamingPlanner3D(farRadius, farVertical, unloadMargin), visibilityGraceSeconds,
                NearWillBuild, IsCoveredByNear, FindCell, OnFarReady, isInteriorReady,
                farRoot, wallMaterial, floorMaterial, litCeiling != null ? litCeiling : ceilingMaterial, bounds, layers, floors);
            far = CreateRing();
            ahead = CreateRing();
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
                growth.Ledger.DeferredBecameReady() ||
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
            // Kayıt değiştiyse hedef hücrenin nesnesi yenilenmiş olabilir: aramaya güncel nesneyle başlanır.
            TargetCell = locator.Find(eye, CurrentCell(TargetCell));
            if (showAllCells)
            {
                // Portal süzgeci yok: yükleme kutusuna değen her hücre çizilir.
                source.Query(worldSeed, LoadBox(TargetChunk), rendered);
                prepared.Clear();
                capped.Clear();
            }
            else
            {
                visibility.Compute(TargetCell, eye, doorStates, rendered, prepared, capped);
            }

            cappedDoors.Clear();
            for (int i = 0; i < capped.Count; i++) cappedDoors.Add(capped[i].Portal.DoorId);
            panels.Sync(capped, doorStates);

            long planStart = Stopwatch.GetTimestamp();
            LastVisibilityMs = Milliseconds(start, planStart);

            // Sökülen kapı yarım kalan animasyonunu kaydedebilir; sürüm bu yüzden önce okunur.
            seenDoorVersion = doorStates.Version;
            seenLedgerVersion = growth.Ledger.Version;
            double chunk = settings.ChunkWorldSizeMeters;
            doors.Sync(rendered, eye, (loadRadius + 1) * chunk, (verticalRadius + 1) * settings.ChunkHeightMeters);
            modules?.Sync(rendered);
            if (kitViews != null)
            {
                layers.Sync(rendered, prepared);
                foreach (ChunkView3D view in views.Values) view.SetLayer(layers.Of(view.Part.CellId));
                far?.UpdateLayers();
                ahead?.UpdateLayers();
                kitViews.Sync(rendered, prepared);
                stripes.Sync(rendered);
            }

            supportLights?.Sync(rendered, prepared);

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

        // Artımlı çöp toplamanın tek dilimi (varsayılan 3 ms). Dilim kurma bütçesinin üstüne biner; kısa dilim aynı işi
        // daha çok kareye yayar.
        private const ulong GcSliceNanoseconds = 1000000;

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
                if (far == null) return false;
                if (far.TryDoOneStep()) stepKind = far.LastStepKind;
                else if (ahead.TryDoOneStep()) stepKind = ahead.LastStepKind;
                else return false;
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
            StructureCell cell = FindCell(part.CellId);
            geometryBuilder.Build(cell, bounds, geometry);
            if (kitViews != null) geometry.CutHoles(kitViews.HolesOf(cell), bounds);
            if (geometry.IsEmpty)
            {
                far?.OnNearCovered(part);
                return;
            }

            // Core double kullanır; float'a dönüşüm yalnızca burada, sahneye koyarken yapılır.
            var position = new Vector3((float)bounds.Min.X, (float)bounds.Min.Y, (float)bounds.Min.Z);
            buildingView = pool.Get();
            buildingView.Begin(part, position, IsRendered(part), layers.Of(part.CellId));
            if (floors != null) buildingView.SetFloor(floors.Of(part.CellId));
            buildingView.SetRailsShown(!IsKitShown);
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
