using System.Text;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Chunk akışının sayılarını sol üstte gösterir (F3). Noclip (V) açıksa temel hızı, hızı ve portal süzgecinin
    /// durumunu (B) da gösterir.
    /// </summary>
    public class StreamingDebugHud : MonoBehaviour
    {
        private const float TextUpdateInterval = 0.25f;
        private const float FpsSmoothing = 0.05f;

        // Kutu metne göre büyür: genişlik ekrana göre (en çok MaxPanelWidth), uzun satır alta kayar, yükseklik metinden.
        private const float PanelMargin = 10f;
        private const float MaxPanelWidth = 900f;

        [Tooltip("Eski hat (LegacyGrid). Yapı hattında boş bırakılır.")]
        [SerializeField] private ChunkStreamer streamer;
        [Tooltip("Yapı hattı (Structures). Eski hatta boş bırakılır.")]
        [SerializeField] private ChunkStreamer3D structureStreamer;
        [Tooltip("Bakılan kapının durumu için; boş bırakılabilir.")]
        [SerializeField] private DoorInteractor doorInteractor;
        [Tooltip("Noclip hızı için; boş bırakılabilir.")]
        [SerializeField] private NoclipController noclip;
        [SerializeField] private bool visible;

        private readonly StringBuilder builder = new StringBuilder(512);
        private readonly GUIContent content = new GUIContent();
        private GUIStyle style;
        private Rect panelRect;
        private bool layoutDirty = true;
        private float smoothedDeltaTime;
        private float nextTextTime;

        /// <summary>Referansı koddan verir (sahne kurulum script'i için).</summary>
        public void Configure(ChunkStreamer streamer)
        {
            this.streamer = streamer;
        }

        /// <summary>Referansı koddan verir (yapı hattı).</summary>
        public void Configure(ChunkStreamer3D structureStreamer, DoorInteractor doorInteractor)
        {
            this.structureStreamer = structureStreamer;
            this.doorInteractor = doorInteractor;
        }

        /// <summary>Noclip referansını koddan verir.</summary>
        public void Configure(NoclipController noclip)
        {
            this.noclip = noclip;
        }

        private bool HasStreamer => streamer != null || structureStreamer != null;

        private void Awake()
        {
            // GUILayout kullanılmıyor; kapatınca OnGUI'nin kare başına ek yükü azalır.
            useGUILayout = false;
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            smoothedDeltaTime = smoothedDeltaTime <= 0f
                ? deltaTime
                : Mathf.Lerp(smoothedDeltaTime, deltaTime, FpsSmoothing);

            if (Input.GetKeyDown(KeyCode.F3))
            {
                visible = !visible;
                nextTextTime = 0f;
            }

            // Metin her karede değil, saniyede ~4 kez yenilenir.
            if (visible && HasStreamer && Time.unscaledTime >= nextTextTime)
            {
                nextTextTime = Time.unscaledTime + TextUpdateInterval;
                RebuildText();
            }
        }

        private void OnGUI()
        {
            if (!visible || !HasStreamer) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = true };
                style.normal.textColor = Color.white;
            }

            // Boyut yalnızca metin ya da ekran değişince hesaplanır.
            float width = Mathf.Min(MaxPanelWidth, Screen.width - 2f * PanelMargin);
            if (layoutDirty || !Mathf.Approximately(panelRect.width, width))
            {
                panelRect = new Rect(PanelMargin, PanelMargin, width, style.CalcHeight(content, width));
                layoutDirty = false;
            }

            GUI.Box(panelRect, content, style);
        }

        private void RebuildText()
        {
            float fps = smoothedDeltaTime > 0f ? 1f / smoothedDeltaTime : 0f;

            builder.Clear();
            builder.Append("FPS: ").Append(Mathf.RoundToInt(fps));
            if (structureStreamer != null) AppendStructures();
            else if (!TryAppendLegacy()) return; // Streamer kurulamamış.

            AppendNoclip();
            content.text = builder.ToString();
            layoutDirty = true;
        }

        private void AppendStructures()
        {
            ChunkStreamer3D s = structureStreamer;
            Chunk3Coord center = s.TargetChunk;
            builder.Append("   Chunk: ").Append(center.X).Append(", ").Append(center.Y).Append(", ").Append(center.Z);
            AppendSite(s.TargetSite);
            builder.Append("\nHücre: ");
            AppendCell(s.TargetCell);
            builder.Append("\nRendered: ").Append(s.RenderedCellCount).Append(" hücre");
            builder.Append("   Prepared: ").Append(s.PreparedCellCount).Append(" hücre");
            builder.Append("\nYüklü parça: ").Append(s.FilledPartCount).Append(" dolu / ");
            builder.Append(s.LoadedPartCount).Append(" toplam");
            builder.Append("\nKurulan: ").Append(s.BuildingPartCount);
            builder.Append("   Kuyruk: ").Append(s.QueuedPartCount);
            builder.Append("   Sökülen: ").Append(s.ReleasingPartCount);
            builder.Append("\nGameObject: ").Append(s.GameObjectCount);
            builder.Append("   Mesh: ").Append(s.CountMeshes(true)).Append(" çizilen / ");
            builder.Append(s.CountMeshes(false)).Append(" kurulu");
            builder.Append("   Collider: ").Append(s.CountActiveColliders());
            if (s.HasFarRing)
            {
                builder.Append("\nUzak halka (LOD): ").Append(s.FarFilledPartCount).Append(" dolu / ");
                builder.Append(s.FarLoadedPartCount).Append(" toplam   Kuyruk: ").Append(s.FarQueuedPartCount);
                builder.Append("   Bekleyen söküm: ").Append(s.DeferredUnloadCount);
                // Uygulanan sis (taşıyıcı ayağın dibinde EndlessFall yaklaştırır).
                builder.Append("   Sis: ").Append(Mathf.RoundToInt(RenderSettings.fogStartDistance)).Append('-');
                builder.Append(Mathf.RoundToInt(RenderSettings.fogEndDistance)).Append(" m");
            }
            builder.Append("\nHavuz (parça)  Created: ").Append(s.ViewsCreated);
            builder.Append("   Reused: ").Append(s.ViewsReused);
            builder.Append("   Kapı: ").Append(s.DoorCount);
            builder.Append("\nKurulum: ").Append(s.LastBuildMs.ToString("F2")).Append(" ms");
            double bakeMs = s.BakedPartCount > 0 ? s.TotalBakeMs / s.BakedPartCount : 0.0;
            builder.Append("   Bake (arka plan): ").Append(bakeMs.ToString("F2")).Append(" ms/parça, ");
            builder.Append(s.BakedPartCount).Append(" parça");
            builder.Append("\nBakılan kapı: ").Append(DoorName(doorInteractor != null ? doorInteractor.LookedDoor : null));
            if (s.Growth == null) return;

            // M8: kapı açılınca üretim.
            builder.Append("\nBüyüme: son karar ").Append(s.Growth.LastDecision);
            builder.Append(" (").Append(s.Growth.LastDecisionMilliseconds.ToString("F2")).Append(" ms)");
            builder.Append("   Parça: ").Append(s.Growth.Ledger.Pieces.Count);
            builder.Append("   Kayıt: ").Append(s.Growth.Ledger.Count);
            builder.Append("\nKapı: E'den kıpırdamaya son ").Append(s.LastDoorOpenDelayMs.ToString("F0"));
            builder.Append(" ms, en uzun ").Append(s.LongestDoorOpenDelayMs.ToString("F0")).Append(" ms");
            builder.Append("   Bekleyen kapı: ").Append(s.PendingDoorCount);
            AppendLore(s);
            AppendKit(s);
            AppendFall();
            AppendPower();
        }

        // Elektrik olayı: durumu ve sonrakine kalan süre.
        private void AppendPower()
        {
            if (power == null && !structureStreamer.TryGetComponent(out power)) return;

            builder.Append("\nElektrik olayı: ");
            if (power.IsRunning) builder.Append("SÜRÜYOR");
            else if (power.SecondsToNext < 0f) builder.Append("bu alanda yok (sayaç durdu)");
            else builder.Append("sonrakine ").Append(Mathf.CeilToInt(power.SecondsToNext)).Append(" sn");
            if (power.ReduceFlicker) builder.Append("   (titreme azaltılmış)");
        }

        private PowerEvent power;

        // Ayakta düşüş (GEÇİCİ döngü; ileride ölüm). Derinlik en üst kapıdan sayılır.
        private void AppendFall()
        {
            if (fall == null && (doorInteractor == null || !doorInteractor.TryGetComponent(out fall)) || !fall.IsFalling) return;

            builder.Append("\nDüşüş: tur ").Append(fall.LoopsSinceSafe + 1).Append(", taşınma ").Append(fall.WrapsSinceSafe).Append('/').Append(fall.WrapRepeats);
            builder.Append(", derinlik ").Append(Mathf.RoundToInt(fall.DepthMeters)).Append(" m");
        }

        private EndlessFall fall;

        // Kit: çizilen örnekler, oyuncunun parçasının alanı ve yıpranması.
        private void AppendKit(ChunkStreamer3D s)
        {
            if (!s.HasKit) return;

            builder.Append("\nKit: ").Append(s.KitInstanceCount).Append(" örnek");
            if (!s.IsKitShown) builder.Append(" (kapalı)");
            builder.Append("   Işık: ");
            if (!s.IsLampLit) builder.Append("kapalı (düz gri)");
            else builder.Append(s.ShadowedLampCount).Append(" gölgeli, ").Append(s.UnshadowedLampCount).Append(" gölgesiz, toplam ").Append(s.LampLightCount).Append(" (").Append(s.LastLampMs.ToString("F2")).Append(" ms)");
            if (s.TryGetLighting(out Core.Kit.KitLighting l, out bool isSupport))
            {
                if (isSupport) builder.Append(", ayak: ").Append(s.SupportLightCount).Append(" ışık, ").Append(s.SupportShadowedCount).Append(" gölgeli");
                else builder.Append(", ").Append(l.Kelvin).Append(" K, şiddet ").Append(l.Intensity).Append(", ortam ").Append(l.Ambient);
            }

            if (!s.TryGetKitState(out string areaId, out int wear)) return;

            FacilityArea area = s.Growth.Ledger.Facility.Catalog.Area(areaId);
            builder.Append("   Parçanın alanı: ").Append(area != null ? area.Name : areaId).Append("   Yıpranma: ").Append(wear);
        }

        // Bağlam: oyuncunun alanı, sektörü ve katı; son kapının rolü, ne geldiği ve şartı tutan kurallar (neden geldi).
        private void AppendLore(ChunkStreamer3D s)
        {
            FacilityPlanner facility = s.Growth.Facility;
            if (facility != null)
            {
                Vector3 p = s.TargetPosition;
                FacilityState state = s.Growth.Ledger.Facility;
                int u = StructureUnits.PerMeter;
                FacilitySector here = state.SectorAt(Mathf.RoundToInt(p.x * u), Mathf.RoundToInt(p.y * u), Mathf.RoundToInt(p.z * u));
                builder.Append("\nAlan: ");
                if (here == null) builder.Append("sektör dışı (bağlantı)");
                else builder.Append(here.Area.Name).Append(" (erişim ").Append(here.Area.Access).Append(")   Sektör: ").Append(here.ToString());
                builder.Append("\nSon kapı: rol ").Append(RoleName(facility.LastRole));
                if (facility.LastSector != null) builder.Append(", ").Append(facility.LastSector.Area.Name);
                if (facility.LastNote.Length > 0) builder.Append(" → ").Append(facility.LastNote);
                if (facility.LastRole == DoorRole.SectorLink)
                {
                    // Bağlantı kapısında okunan çevre: alan başına oda, doluluk, açık bağlantı kapısı.
                    FacilityContext c = facility.LastContext;
                    builder.Append("\n  çevre: doluluk %").Append(c.DensityPerMille / 10).Append(", açık bağlantı ").Append(c.OpenLinks);
                    for (int i = 0; i < state.Catalog.Areas.Count; i++)
                    {
                        if (c.Rooms(i) > 0) builder.Append(", ").Append(state.Catalog.Areas[i].Name).Append(' ').Append(c.Rooms(i));
                    }
                }
            }
            else
            {
                builder.Append("\nSon kapı:");
            }

            builder.Append(" (").Append(s.Growth.LastStage).Append(')');
            var rules = s.Growth.LastAppliedRules;
            if (rules.Count == 0) builder.Append("\n  kural yok");
            for (int i = 0; i < rules.Count && i < 4; i++)
            {
                builder.Append("\n  ").Append(rules[i].Id).Append(": ").Append(rules[i].Reason);
                if (rules[i].Mark != null) builder.Append(" [").Append(rules[i].Mark).Append(']');
            }

            var relaxed = s.Growth.LastRelaxedRules;
            for (int i = 0; i < relaxed.Count; i++) builder.Append("\n  gevşetildi: ").Append(relaxed[i].Id);
        }

        private static string RoleName(DoorRole role)
        {
            switch (role)
            {
                case DoorRole.SectorEntrance: return "sektör girişi";
                case DoorRole.FloorStart: return "kat başı";
                case DoorRole.SideCorridor: return "yan koridor";
                case DoorRole.Room: return "oda";
                case DoorRole.RoomWithSupport: return "destekli oda";
                case DoorRole.Support: return "ikinci kapı";
                case DoorRole.CorridorEnd: return "koridor ucu";
                case DoorRole.Hub: return "merkez";
                case DoorRole.Landing: return "iniş";
                case DoorRole.Stair: return "merdiven";
                case DoorRole.LowerHall: return "alt kat holü";
                case DoorRole.FloorCorridor: return "kat koridoru";
                case DoorRole.Bypass: return "baypas";
                case DoorRole.SectorLink: return "sektör bağlantısı";
                case DoorRole.LinkStair: return "dikey bağlantı";
                case DoorRole.Passage: return "geçit";
                default: return "yok";
            }
        }

        private void AppendNoclip()
        {
            if (!Debug.isDebugBuild || noclip == null) return;

            // Tek satır tuş listesi (N ve Shift+N noclip kapalıyken de çalışır, noclip'i kendileri açar).
            builder.Append("\nTuşlar: V noclip | N en yakın ayak / sıradaki dolgu | Shift+N ayak kur ve ışınla | B portal süzgeci | K kit | L lamba ışığı | T takipçi | G iz dene");
            if (!noclip.IsActive) return;

            builder.Append("\nNoclip: temel hız ").Append(Mathf.RoundToInt(noclip.BaseSpeed)).Append(" m/sn (tekerlek)");
            builder.Append(", hız ").Append(Mathf.RoundToInt(noclip.CurrentSpeed)).Append(" m/sn");
            if (structureStreamer != null)
            {
                builder.Append("   B: ").Append(structureStreamer.ShowAllCells ? "tüm hücreler" : "portal süzgeci");
                builder.Append("   N: sıradaki dolgu tipi");
            }
        }

        private void AppendSite(Site site)
        {
            builder.Append("\nSite: ");
            if (site == null)
            {
                builder.Append("yok");
                return;
            }

            builder.Append(site.Coord.X).Append(", ").Append(site.Coord.Z);
            builder.Append("   Tier: ").Append(site.Tier);
            builder.Append("   Ebeveyn: ").Append(site.HasParent ? SiteDirectionName(site.ParentDirection) : "yok (kök)");
            if (!site.HasShaft) return;

            ShaftShape shape = site.Shape;
            builder.Append("\nŞaft: ").Append(shape.Size == ShaftSize.Giant ? "dev " : "orta ");
            if (shape.Form == ShaftForm.Polygon)
            {
                builder.Append("çokgen Ø").Append(shape.Radius * 2 / StructureUnits.PerMeter);
            }
            else
            {
                builder.Append("dikdörtgen ").Append(shape.HalfWidth * 2 / StructureUnits.PerMeter).Append('x')
                    .Append(shape.HalfDepth * 2 / StructureUnits.PerMeter);
            }

            builder.Append(", dolgu ").Append(LayoutName(site.Interior.Layout));
            builder.Append(", derinlik ").Append(Mathf.RoundToInt((float)shape.DepthMeters)).Append(" m");
            builder.Append(shape.HasCeiling ? ", kapaklı" : ", üstü açık");
            builder.Append("   Bağlantı: ").Append(site.Links.Count);
        }

        private static string LayoutName(InteriorLayout layout)
        {
            switch (layout)
            {
                case InteriorLayout.Catwalks: return "köprüler";
                case InteriorLayout.StairMaze: return "merdiven labirenti";
                case InteriorLayout.CentralCore: return "merkez kule";
                default: return "boş";
            }
        }

        private static string SiteDirectionName(SiteDirection direction)
        {
            switch (direction)
            {
                case SiteDirection.East: return "doğu (+x)";
                case SiteDirection.North: return "kuzey (+z)";
                case SiteDirection.West: return "batı (-x)";
                default: return "güney (-z)";
            }
        }

        private void AppendCell(StructureCell cell)
        {
            if (cell == null)
            {
                builder.Append("yok (boşluktasın)");
                return;
            }

            PrismRoom room = cell.Rooms[0];
            builder.Append(KindName(cell.Kind)).Append(" #").Append(cell.Id.ToString("X"));
            builder.Append(", ").Append(ShapeName(room)).Append(", zemin y ").Append(room.FloorYMeters.ToString("F2"));
            builder.Append(", yükseklik ").Append(room.HeightMeters.ToString("F2")).Append(" m");
        }

        private static string KindName(CellKind kind)
        {
            switch (kind)
            {
                case CellKind.Corridor: return "koridor";
                case CellKind.Shaft: return "şaft";
                case CellKind.Trunk: return "trunk";
                case CellKind.Junction: return "kavşak";
                case CellKind.Stairwell: return "merdiven boşluğu";
                default: return "oda";
            }
        }

        private static string DoorName(DoorView door)
        {
            if (door == null) return "yok";
            if (door.IsClosing) return "kapanıyor";
            switch (door.State)
            {
                case DoorState.Closed: return "kapalı";
                case DoorState.Opening: return "açılıyor";
                default: return "açık";
            }
        }

        private static string ShapeName(PrismRoom room)
        {
            switch (room.Shape)
            {
                case RoomShape.Rectangle: return "dikdörtgen";
                case RoomShape.Octagon: return "sekizgen";
                default: return room.SideCount + " kenarlı yuvarlak";
            }
        }

        private bool TryAppendLegacy()
        {
            LevelChunkCoord center = streamer.TargetChunk;
            ChunkViewPool pool = streamer.Pool;
            if (pool == null) return false;

            builder.Append("   Kat: ").Append(center.Level);
            builder.Append("\nHücre: ").Append(streamer.TargetCell.X).Append(", ").Append(streamer.TargetCell.Y);
            builder.Append("   Chunk: ").Append(center.Chunk.X).Append(", ").Append(center.Chunk.Y);

            builder.Append("\nYüklü chunk: ").Append(streamer.LoadedChunkCount).Append("  (");
            int firstLevel = Mathf.Max(0, center.Level - streamer.LevelReach);
            for (int level = firstLevel; level <= center.Level + streamer.LevelReach; level++)
            {
                if (level > firstLevel) builder.Append(", ");
                builder.Append("kat ").Append(level).Append(": ").Append(streamer.CountChunksOnLevel(level));
            }

            builder.Append(")\nKurulan: ").Append(streamer.BuildingChunkCount);
            builder.Append("   Kuyruk: ").Append(streamer.QueuedChunkCount);
            builder.Append("   Sökülen: ").Append(streamer.ReleasingChunkCount);
            builder.Append("\nGameObject: ").Append(streamer.GameObjectCount);
            builder.Append("   Mesh: ").Append(pool.ActiveMeshCount);
            builder.Append("   Collider: ").Append(pool.ActiveColliderCount);
            builder.Append("\nHavuz (chunk)  Created: ").Append(pool.ViewsCreated);
            builder.Append("   Reused: ").Append(pool.ViewsReused);
            builder.Append("   Boşta: ").Append(pool.InactiveViewCount);
            builder.Append("\nYaratılan  Mesh: ").Append(pool.MeshesCreated);
            builder.Append("   Collider: ").Append(pool.CollidersCreated);
            builder.Append("\nKurulum: ").Append(streamer.LastBuildMs.ToString("F2")).Append(" ms");

            AppendVolumes();
            if (streamer.RampsEnabled) AppendNearestRamp();
            return true;
        }

        private void AppendVolumes()
        {
            builder.Append("\nHacim: ");
            if (streamer.TryGetTargetVolume(out VolumeSpec current))
            {
                builder.Append(current.LevelSpan).Append(" kat, tavan ");
                builder.Append(current.ClearHeightMeters.ToString("F1")).Append(" m");
            }
            else
            {
                builder.Append("yok (normal oda)");
            }

            builder.Append("\nEn yakın yüksek hacim: ");
            if (streamer.TryFindNearestTallVolume(out VolumeSpec nearest, out Vector3 position))
            {
                builder.Append("x ").Append(Mathf.RoundToInt(position.x));
                builder.Append(", z ").Append(Mathf.RoundToInt(position.z));
                builder.Append("  (zemin kat ").Append(nearest.FloorLevel).Append(", ");
                builder.Append(nearest.LevelSpan).Append(" kat)");
            }
            else
            {
                builder.Append("yok");
            }
        }

        private void AppendNearestRamp()
        {
            builder.Append("\nEn yakın aşağı rampa: ");
            if (streamer.TryFindNearestDownRamp(out Ramp ramp, out Vector3 entry))
            {
                builder.Append("x ").Append(Mathf.RoundToInt(entry.x)).Append(", z ").Append(Mathf.RoundToInt(entry.z));
                builder.Append("  (").Append(DirectionName(ramp.Direction)).Append(" iner)");
            }
            else
            {
                builder.Append("yok");
            }
        }

        private static string DirectionName(RampDirection direction)
        {
            switch (direction)
            {
                case RampDirection.North: return "kuzeye (+z)";
                case RampDirection.East: return "doğuya (+x)";
                case RampDirection.South: return "güneye (-z)";
                default: return "batıya (-x)";
            }
        }
    }
}
