using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kitin çizimi ve çarpışması. Parça başına obje yoktur: aynı mesh + malzemenin bütün örnekleri tek
    /// Graphics.RenderMeshInstanced çağrısıdır. Planlar hücre başına önbellekte; kapalı kapının arkası da önceden
    /// planlanır. İş karelere bütçeyle yayılır, dururken bellek ayrılmaz.
    /// </summary>
    internal sealed class KitViewSet
    {
        /// <summary>Aynalar (Korkuluk_Uc, Tutamak_Uc): parça türlerinden sonra.</summary>
        private const int MirrorKey = (int)KitPart.Zincir_Kanca + 1;
        private const int HandrailMirrorKey = MirrorKey + 1;
        private const int KeyCount = HandrailMirrorKey + 1;

        private const int MaxInstancesPerCall = 1000;
        private const double PlanBudgetMs = 0.2;
        private const int StartBuffer = 256; // Yürürken dizi büyütme (bellek ayırma) karesi olmasın.
        private const int MaxCachedCells = 2048;
        private const float SmallRange = 40f, NormalRange = 90f, LampRange = LampLightSet.FarRange;

        // Uzağa kadar çizilmeyen parça menzilinin son 5 metresinde küçülerek kaybolur.
        private const float ShrinkMeters = 5f;

        // Uzaktaki tüp bir pikselden ince kalıp titreşmesin: 40 m'den sonra zayıf bir hale belirir.
        private const float HaloFrom = 40f, HaloFull = 50f, HaloRadius = 0.3f, HaloStrength = 0.35f, HaloMinPixels = 1.5f;

        // Örnek listesi hedef bu kadar yer değiştirince yenilenir; menzile o pay eklenir.
        private const float RebuildStep = 2f;

        // Yalnızca bu kadar yakındaki örnekler gölge düşürür (gölgeli ışıkların menzili; bölüm 21).
        private const float ShadowRange = 45f + RebuildStep;
        private const int LampKey = (int)KitPart.Lamba_Floresan;
        internal const string TubeMaterial = "Lamba_Tup", BulbMaterial = "Ampul", AlarmMaterial = "Acil";

        // Her kare hesaplanan türler (KitMover) ve parlaklığa göre kovaları.
        private static readonly KitPart[] MoverParts = { KitPart.Ampul_Ciplak, KitPart.Projektor, KitPart.Fan_Pervane, KitPart.Alarm_Kafa, KitPart.Ameliyat_Lambasi };
        private const int Levels = 4;
        private readonly Matrix4x4[][] moverBuffers = new Matrix4x4[5 * Levels][];
        private readonly int[] moverCounts = new int[5 * Levels];
        private readonly List<KitMover> movers = new List<KitMover>();

        // Collider'lar hedefe bundan yakın hücrelerde; bırakma mesafesi daha uzun (sınırda gidip gelmesin).
        private const float ColliderRange = 48f, ColliderRelease = 60f;

        private readonly KitPlanner planner;
        private readonly Matrix4x4 modelTurn;
        private readonly GameObject colliderRoot;
        private readonly Stack<BoxCollider> freeColliders = new Stack<BoxCollider>();

        private readonly Mesh[] meshes = new Mesh[KeyCount];
        private readonly RenderParams[][] materials = new RenderParams[KeyCount][];
        private readonly bool[][] isTube = new bool[KeyCount][];
        private readonly bool[][] isBulb = new bool[KeyCount][];
        private readonly bool[] casts = new bool[KeyCount];
        private readonly float[] ranges = new float[KeyCount];
        private readonly Matrix4x4[][] buffers = new Matrix4x4[KeyCount][];
        private readonly int[] counts = new int[KeyCount];

        // Gölge düşüren yakın örnekler ayrı çağrıdır; tüpler parlaklık ve renge göre kovalanır, titreyenler her kare.
        private readonly Matrix4x4[][] casters = new Matrix4x4[KeyCount][];
        private readonly int[] casterCounts = new int[KeyCount];
        private readonly Matrix4x4[][] tubes = new Matrix4x4[LampPalette.BucketCount][];
        private readonly int[] tubeCounts = new int[LampPalette.BucketCount];
        private readonly List<(Matrix4x4 Matrix, int Tint, float Phase, bool Steady, LampSensor Sensor)> flickering = new List<(Matrix4x4, int, float, bool, LampSensor)>();
        private readonly List<(Vector3 Position, int Tint, float Phase, bool Steady, LampSensor Sensor)> farTubes = new List<(Vector3, int, float, bool, LampSensor)>();
        private readonly HaloBatch halos;
        private readonly float tubeOut;
        // Menzilinin sonundaki örnekler: her kare uzaklığa göre ölçeklenip buffers'ın sonuna yazılır.
        private readonly Matrix4x4[][] shrinking = new Matrix4x4[KeyCount][];
        private readonly int[] shrinkingCounts = new int[KeyCount], shrunkCounts = new int[KeyCount];
        private Vector3 shrunkAt;
        private bool isLampLit;

        private readonly Dictionary<ulong, KitCellView> cache = new Dictionary<ulong, KitCellView>();
        private readonly List<StructureCell> unplanned = new List<StructureCell>();
        private readonly List<ulong> shown = new List<ulong>();
        private readonly HashSet<ulong> wanted = new HashSet<ulong>();
        private readonly List<ulong> scratch = new List<ulong>();
        private readonly List<KitCellView> solid = new List<KitCellView>();
        private readonly int[] order = new int[KeyCount + 1];

        private int nextUnplanned;

        // Planı yapılmış, görünümü henüz kurulmamış hücreler.
        private readonly Dictionary<ulong, KitPlan> planned = new Dictionary<ulong, KitPlan>();
        private bool isDirty;
        private bool isEnabled = true;
        private Vector3 builtAt;
        private Vector3 target;
        private Bounds drawBounds;

        public KitViewSet(Transform parent, KitPlanner planner, KitSet set)
        {
            this.planner = planner;
            modelTurn = set.Turn180 ? Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) : Matrix4x4.identity;
            tubeOut = set.Turn180 ? 0.1f : -0.1f; // Modelin -Z'si odaya bakar.
            halos = new HaloBatch(set.HaloShader);
            colliderRoot = new GameObject("KitColliders");
            colliderRoot.transform.SetParent(parent, false);
            for (int key = 0; key < KeyCount; key++)
            {
                KitPart part = key == MirrorKey ? KitPart.Korkuluk_Uc : key == HandrailMirrorKey ? KitPart.Tutamak_Uc : (KitPart)key;
                ranges[key] = RangeOf(part);
                buffers[key] = new Matrix4x4[StartBuffer];
                casters[key] = new Matrix4x4[StartBuffer];
                shrinking[key] = new Matrix4x4[16];
                casts[key] = CastsShadow(part);
                if (!set.TryGet(part, out KitPartData data)) continue;

                meshes[key] = key == MirrorKey ? set.MirroredRailEnd : key == HandrailMirrorKey ? set.MirroredHandrailEnd : data.Mesh;
                isTube[key] = Array.ConvertAll(data.Materials, m => m != null && m.name == TubeMaterial);
                isBulb[key] = Array.ConvertAll(data.Materials, m => m != null && m.name == BulbMaterial);
                materials[key] = Array.ConvertAll(data.Materials, m => new RenderParams(Instanced(m))
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    renderingLayerMask = uint.MaxValue,
                });
            }

            water = set.Water;
            Material tube = set.TryGet(KitPart.Lamba_Floresan, out KitPartData lamp) ? Array.Find(lamp.Materials, m => m != null && m.name == TubeMaterial) : null;
            Material bulb = set.TryGet(KitPart.Ampul_Ciplak, out KitPartData hanging) ? Array.Find(hanging.Materials, m => m != null && m.name == BulbMaterial) : null;
            Material alarm = set.TryGet(KitPart.Alarm_Govde, out KitPartData siren) ? Array.Find(siren.Materials, m => m != null && m.name == AlarmMaterial) : null;
            Palette = new LampPalette(planner.History, tube, bulb, alarm);
            UseAlarmMaterial(KitPart.Alarm_Govde, AlarmMaterial);
            UseAlarmMaterial(KitPart.Alarm_Kafa, BulbMaterial);
            for (int i = 0; i < moverBuffers.Length; i++) moverBuffers[i] = new Matrix4x4[16];
            for (int i = 0; i < tubes.Length; i++) tubes[i] = new Matrix4x4[16];
        }

        // Alarmın camı ve kafası kendi malzemesiyle çizilir: yalnızca olayda ışır.
        private void UseAlarmMaterial(KitPart part, string name)
        {
            RenderParams[] list = materials[(int)part];
            for (int i = 0; list != null && Palette.Alarm != null && i < list.Length; i++)
            {
                if (list[i].material == null || list[i].material.name != name) continue;
                list[i].material = Palette.Alarm;
                isBulb[(int)part][i] = false;
            }
        }

        /// <summary>Kapalıyken çizilmez ve çarpışmaz; planlar durur.</summary>
        public bool IsEnabled
        {
            get => isEnabled;
            set
            {
                if (isEnabled == value) return;

                isEnabled = value;
                isDirty = true;
                if (!value) ReleaseAllColliders();
            }
        }

        /// <summary>Lambalar durumlarına göre mi parlar? Kapalıyken eski görünüm: hepsi parlar, kit gölge düşürmez.</summary>
        public bool IsLampLit
        {
            get => isLampLit;
            set
            {
                if (isLampLit == value) return;

                isLampLit = value;
                isDirty = true;
                ShowCopies();
            }
        }

        public LampPalette Palette { get; }

        /// <summary>Elektrik olayı: lambaların parlaklığı buradan sorulur.</summary>
        public LampOutage Outage { get; } = new LampOutage();
        private bool wasLive;

        /// <summary>Örnek listesi (ve görünen lambalar) her yenilendiğinde artar.</summary>
        public int LampVersion { get; private set; }

        /// <summary>Görünen hücrelerin menzildeki, ışık alacak lamba dilimleri (liste yenilenene kadarki yürüyüş payıyla).</summary>
        public void CollectSlices(List<LampSlice> output, Vector3 from, float range)
        {
            if (!isEnabled) return;

            range += RebuildStep + LampLightSet.SliceMeters;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Bounds.SqrDistance(from) > range * range) continue;

                foreach (LampSlice slice in view.Slices)
                {
                    if ((slice.Merged.Position - from).sqrMagnitude <= range * range) output.Add(slice);
                }
            }
        }

        /// <summary>Görünen hücrelerin menzildeki alarmları.</summary>
        public void CollectAlarms(List<KitAlarm> output, Vector3 from, float range)
        {
            if (!isEnabled) return;

            range += RebuildStep;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || !Outage.Affects(Palette.Areas[view.Tint])) continue;
                foreach (KitAlarm alarm in view.Alarms) if ((alarm.Position - from).sqrMagnitude <= range * range) output.Add(alarm);
            }
        }

        /// <summary>İleride (en yakın), aynı katta, yanan tek bir lamba; küçük olay için.</summary>
        public bool TryFindLamp(Vector3 from, Vector3 forward, float near, float far, out float phase)
        {
            phase = 0f;
            float best = far;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Bounds.SqrDistance(from) > far * far) continue;

                foreach (LampSlice slice in view.Slices)
                {
                    foreach (LampSource lamp in slice.Members)
                    {
                        Vector3 way = lamp.Position - from;
                        if (Mathf.Abs(way.y) > 6f || !Outage.Affects(Palette.Areas[lamp.Tint]) || lamp.Steady - lamp.SteadyB <= 0f) continue;
                        way.y = 0f;
                        float distance = way.magnitude;
                        if (distance < near || distance >= best || Vector3.Dot(way, forward) < 0.9f * distance) continue;
                        best = distance;
                        phase = lamp.Phase;
                    }
                }
            }

            return best < far;
        }

        /// <summary>Son karede çizilen örnek sayısı.</summary>
        public int InstanceCount { get; private set; }

        /// <summary>Son karenin çizim çağrısı sayısı.</summary>
        public int DrawCallCount { get; private set; }

        /// <summary>Son Tick'in ana iş parçacığı süresi (ms).</summary>
        public float LastTickMs { get; private set; }

        /// <summary>Plan bekleyen iş kalmadı mı?</summary>
        public bool IsIdle => nextUnplanned >= unplanned.Count && !isDirty && !(isEnabled && needsColliderSet);

        public int ColliderCount { get; private set; }

        public KitHistory History => planner.History;

        public bool TryGetPlan(ulong cellId, out KitPlan plan)
        {
            bool found = cache.TryGetValue(cellId, out KitCellView view);
            plan = found ? view.Plan : null;
            return found;
        }

        /// <summary>Hücrenin planı yapıldı ve (yakınsa) collider'ları kondu mu? Kapı bunu bekler.</summary>
        public bool IsReady(ulong cellId) =>
            cache.TryGetValue(cellId, out KitCellView view) &&
            (!isEnabled || view.HasColliders || view.Bounds.SqrDistance(target) > ColliderRange * ColliderRange);

        /// <summary>Görünen ve kapı arkasında hazır bekleyen hücreler değişti.</summary>
        public void Sync(List<StructureCell> rendered, List<StructureCell> prepared)
        {
            wanted.Clear();
            shown.Clear();
            unplanned.Clear();
            nextUnplanned = 0;
            for (int i = 0; i < rendered.Count; i++) shown.Add(rendered[i].Id);
            Want(rendered);
            Want(prepared);
            isDirty = true;
            if (cache.Count > MaxCachedCells) Trim();
        }

        private void Want(List<StructureCell> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (wanted.Add(cells[i].Id) && !cache.ContainsKey(cells[i].Id)) unplanned.Add(cells[i]);
            }
        }

        private void Trim()
        {
            scratch.Clear();
            foreach (KeyValuePair<ulong, KitCellView> pair in cache)
            {
                if (!wanted.Contains(pair.Key) && pair.Value.Colliders.Count == 0) scratch.Add(pair.Key);
            }

            foreach (ulong id in scratch)
            {
                foreach (WaterView w in cache[id].Waters) Object.Destroy(w.Mesh);
                cache.Remove(id);
            }
        }

        /// <summary>Kare başına iş: bütçeyle plan, gerekiyorsa liste, collider'lar ve çizim.</summary>
        public void Tick(Vector3 targetPosition)
        {
            long start = Stopwatch.GetTimestamp();
            target = targetPosition;
            bool worked = PlanWithinBudget(start);
            TickSensors();
            if (wasLive != Outage.IsLive) isDirty = true; // Yanan tüpler olay boyunca her kare kovalanır.
            if ((targetPosition - builtAt).sqrMagnitude > RebuildStep * RebuildStep) isDirty = true;

            // Plan yapılan karede liste yenilenmez (iki iş aynı kareye binmesin); plan bitince ya da yerinden oynayınca.
            if (isDirty && !worked) Rebuild();
            else if (isEnabled && !worked) UpdateColliders();
            if (isEnabled)
            {
                if (target != shrunkAt) Shrink();
                Draw();
            }
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        // Oyuncunun içinde olduğu sensörlü koridorun dilimleri.
        private void TickSensors()
        {
            for (int i = 0; i < shown.Count; i++) if (cache.TryGetValue(shown[i], out KitCellView view) && view.Sensor != null) view.Sensor.Tick(target, Time.time);
        }

        private bool PlanWithinBudget(long start)
        {
            bool worked = false;
            while (nextUnplanned < unplanned.Count)
            {
                worked = true;
                if (planner.History.CatchUp(1))
                {
                    // İki adım: önce plan, sonra görünüm (uzun hücrede ikisi bir kareye sığmaz).
                    StructureCell cell = unplanned[nextUnplanned];
                    bool isDone = cache.ContainsKey(cell.Id);
                    if (!isDone && planned.ContainsKey(cell.Id))
                    {
                        cache.Add(cell.Id, CreateView(cell));
                        isDone = true;
                    }

                    if (isDone) nextUnplanned++;
                    else planned.Add(cell.Id, planner.Plan(cell));
                }

                if ((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency >= PlanBudgetMs) break;
            }

            if (worked) isDirty = true;
            return worked;
        }

        private KitCellView CreateView(StructureCell cell)
        {
            KitPlan plan = planned[cell.Id];
            planned.Remove(cell.Id);
            Vector3 min = KitCellView.ToVector(cell.Bounds.Min), max = KitCellView.ToVector(cell.Bounds.Max);
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);

            // Türe göre sayarak sırala.
            var starts = new int[KeyCount + 1];
            IReadOnlyList<KitPlacement> placements = plan.Placements;
            for (int i = 0; i < placements.Count; i++) starts[KeyOf(placements[i]) + 1]++;
            for (int k = 0; k < KeyCount; k++) starts[k + 1] += starts[k];
            Array.Copy(starts, order, order.Length);
            var matrices = new Matrix4x4[placements.Count];
            var props = new List<KitProp>();
            for (int i = 0; i < placements.Count; i++) 
            {
                int index = order[KeyOf(placements[i])]++;
                matrices[index] = MatrixOf(placements[i]) * modelTurn;
                if (!KitPlan.IsMovable(placements[i].Part)) continue;

                // Oynamış eşya oturum boyunca son duruşundadır.
                ulong id = Core.Hashing.WorldHash.Mix64(cell.Id + 7919UL * (ulong)(i + 1));
                if (!touched.TryGetValue(id, out KitProp prop)) prop = new KitProp(id, placements[i].Part, cell.Id, MatrixOf(placements[i]));
                else matrices[index] = prop.IsGone || prop.IsLive ? Matrix4x4.zero : prop.Pose * modelTurn;
                prop.Bind(i, matrices, index);
                props.Add(prop);
            }

            string area = planner.History.ContextOf(cell).Piece.AreaId;
            int tint = Palette.TintOf(area);
            var tubeStates = new int[starts[LampKey + 1] - starts[LampKey]];
            var phases = new float[tubeStates.Length];
            int lamp = 0, tube = 0, special = 0;
            var moving = new List<KitMover>();
            var alarms = new List<KitAlarm>();
            LampSensor sensor = plan.HasSensor ? new LampSensor(bounds) : null;
            IReadOnlyList<KitLamp> lamps = plan.Lamps;
            for (int i = 0; i < placements.Count; i++)
            {
                KitPart part = placements[i].Part;

                // Kendi ışığı olan parçalar (alarm, projektör, fan) tavan lambalarından sonra, aynı sıradadır.
                if (part == KitPart.Alarm_Kafa || part == KitPart.Projektor || part == KitPart.Fan_Pervane || part == KitPart.Ameliyat_Lambasi || part == KitPart.Rontgen_Panosu)
                {
                    while (lamps[special].Kind <= KitLampKind.Bulb) special++;
                    KitLamp own = lamps[special++];
                    bool isAlarm = part == KitPart.Alarm_Kafa;
                    KitProp prop = PropAt(props, i);
                    prop?.SetLamp(own, MatrixOf(placements[i]));
                    if (part != KitPart.Rontgen_Panosu) moving.Add(new KitMover(part, MatrixOf(placements[i]) * modelTurn, isAlarm ? tint : Palette.TintOf(area, own.Kind), own.State, PhaseOf(own), null, prop));
                    if (isAlarm)
                    {
                        placements[i].GetBasis(out Vec3 start, out Vec3 axis, out _);
                        alarms.Add(new KitAlarm(cell.Id, KitCellView.ToVector(own.Position), KitCellView.ToVector(axis), KitCellView.ToVector(start), PhaseOf(own) * 360f));
                    }
                }

                if (part == KitPart.Ampul_Ciplak)
                {
                    moving.Add(new KitMover(part, MatrixOf(placements[i]) * modelTurn, Palette.TintOf(area, KitLampKind.Bulb), lamps[lamp].State, PhaseOf(lamps[lamp]), sensor));
                    lamp++;
                }

                if (part == KitPart.Lamba_Floresan)
                {
                    tubeStates[tube] = (int)plan.Lamps[lamp].State;
                    phases[tube++] = PhaseOf(plan.Lamps[lamp]);
                }

                if (part == KitPart.Lamba_Floresan || part == KitPart.Lamba_Floresan_Bozuk || part == KitPart.Lamba_Tavan_Bozuk) lamp++;
            }

            float height = cell.Kind == CellKind.Stairwell ? StairLampHeight : (float)cell.Rooms[0].HeightMeters;
            return new KitCellView(cell.Id, plan, bounds, matrices, starts, tint, tubeStates, phases,
                LampSlice.Split(SourcesOf(cell.Id, plan, height, area, sensor, props), bounds, LampLightSet.SliceMeters), BuildWaters(cell.Id, plan), moving.ToArray(), alarms.ToArray(), sensor, props.ToArray());
        }

        private WaterView[] BuildWaters(ulong cellId, KitPlan plan)
        {
            if (water == null || plan.Waters.Count == 0) return Array.Empty<WaterView>();

            var result = new WaterView[plan.Waters.Count];
            for (int i = 0; i < result.Length; i++)
            {
                KitWater source = plan.Waters[i];
                ulong key = Core.Hashing.WorldHash.Mix64(cellId + 977UL * (ulong)(i + 1));
                Vector4 drip = Vector4.zero;
                if (source.Drip.HasValue)
                {
                    drip = KitCellView.ToVector(source.Drip.Value);
                    drip.w = Mathf.Lerp(2f, 5f, ((key >> 16) & 0xFFFF) / 65535f);
                }

                result[i] = new WaterView(key, WaterMesh.Build(source), drip);
            }

            return result;
        }

        // Merdivende lambanın altındaki yürüme yüzeyi en çok bir kat aşağıdadır.
        private const float StairLampHeight = 3.7f;
        private const float BelowTube = 0.1f;

        // Duvar lambası duvardan biraz uzakta durur ve dışarı daha çok bakar; yoksa hemen altında parlak leke olur.
        private const float OffWall = 0.25f, WallDown = 0.6f;

        // Çiftteki her lambanın payı: iki sıralı koridor geniştir, çift tek lambadan güçlüdür.
        private const float PairShare = 0.75f;

        private static float PhaseOf(in KitLamp lamp)
        {
            double h = lamp.Position.X * 12.9898 + lamp.Position.Y * 37.719 + lamp.Position.Z * 78.233;
            return (float)(h - Math.Floor(h));
        }

        private LampSource[] SourcesOf(ulong cellId, KitPlan plan, float height, string area, LampSensor sensor, List<KitProp> props)
        {
            var result = new List<LampSource>();
            IReadOnlyList<KitLamp> lamps = plan.Lamps;
            for (int i = 0; i < lamps.Count; i++)
            {
                KitLamp a = lamps[i];
                bool isPair = a.Pair >= 0 && i + 1 < lamps.Count && lamps[i + 1].Pair == a.Pair;
                KitLamp b = isPair ? lamps[++i] : a;
                if (a.Kind == KitLampKind.Alarm || !a.IsGlowing && !b.IsGlowing) continue; // Alarmın ışığı AlarmLightSet'tedir.

                float share = isPair ? PairShare : 1f, steady = 0f, flicker = 0f;
                Add(a);
                float steadyA = steady, flickerA = flicker;
                if (isPair) Add(b);

                KitLampKind kind = a.IsGlowing ? a.Kind : b.Kind;
                int tint = Palette.TintOf(area, kind);
                Vector3 facing = KitCellView.ToVector(a.Facing);
                if (kind != KitLampKind.Tube && !isPair || kind == KitLampKind.Bulb)
                {
                    KitProp prop = null;
                    if (kind == KitLampKind.Projector) foreach (KitProp p in props) if (p.IsLampOf(a)) prop = p;
                    result.Add(SpecialSource(Core.Hashing.WorldHash.Mix64(cellId + (ulong)i), cellId, a, b, kind, facing, height, steady, flicker, tint, isPair, steady - steadyA, flicker - flickerA, sensor, prop));
                    continue;
                }

                bool onWall = Mathf.Abs(facing.y) < 0.5f;
                Vector3 position = KitCellView.ToVector((a.Position + b.Position) * 0.5) + facing * (onWall ? OffWall : BelowTube);
                ulong id = Core.Hashing.WorldHash.Mix64(cellId + (ulong)i);
                result.Add(new LampSource(id, cellId, position, onWall ? (facing + Vector3.down * WallDown).normalized : Vector3.down, height, steady, flicker,
                    PhaseOf(a), tint, isPair, PhaseOf(b), steady - steadyA, flicker - flickerA, kind, sensor));

                void Add(in KitLamp lamp)
                {
                    if (lamp.State == KitLampState.Lit) steady += share;
                    else if (lamp.State == KitLampState.Flickering) flicker += share;
                }
            }

            return result.ToArray();
        }

        // Ampulün ışığı camının içinde, fanınki duvarın arkasında; projektör hafif yukarı bakar.
        private const float FanBehind = 0.25f, ProjectorUp = 0.1f, FanDown = 0.2f;

        private static LampSource SpecialSource(ulong id, ulong cellId, in KitLamp a, in KitLamp b, KitLampKind kind, Vector3 facing, float height, float steady, float flicker, int tint,
            bool isPair, float steadyB, float flickerB, LampSensor sensor, KitProp prop)
        {
            Vector3 position = KitCellView.ToVector((a.Position + b.Position) * 0.5), direction = facing;
            if (kind == KitLampKind.Projector) direction = (facing + Vector3.up * ProjectorUp).normalized;
            else if (kind == KitLampKind.Fan)
            {
                position -= facing * FanBehind;
                direction = (facing + Vector3.down * FanDown).normalized;
            }

            return new LampSource(id, cellId, position, direction, kind == KitLampKind.Bulb ? height : 3f, steady, flicker, PhaseOf(a), tint, isPair, PhaseOf(b), steadyB, flickerB, kind, kind == KitLampKind.Bulb ? sensor : null, prop);
        }

        private readonly Dictionary<ulong, KitProp> touched = new Dictionary<ulong, KitProp>();

        private static KitProp PropAt(List<KitProp> props, int placement)
        {
            for (int i = 0; i < props.Count; i++) if (props[i].Placement == placement) return props[i];
            return null;
        }

        /// <summary>Görünen hücrelerin from'a yakın, henüz fizikte olmayan oynar eşyası.</summary>
        public void CollectProps(List<KitProp> output, Vector3 from, float range)
        {
            if (!isEnabled) return;

            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Props.Length == 0 || view.Bounds.SqrDistance(from) > range * range) continue;
                foreach (KitProp prop in view.Props) if (!prop.IsLive && !prop.IsGone && (prop.Position - from).sqrMagnitude <= range * range) output.Add(prop);
            }
        }

        public bool IsShown(ulong cellId) => shown.Contains(cellId);

        /// <summary>Hücrenin planı ve oynar eşyası (görünmese de bellekteyse).</summary>
        public bool TryGetProps(ulong cellId, out KitPlan plan, out KitProp[] props)
        {
            bool found = cache.TryGetValue(cellId, out KitCellView view);
            plan = found ? view.Plan : null;
            props = found ? view.Props : null;
            return found;
        }

        /// <summary>Takipçi görünen sensörlü koridordan geçiyor: bulunduğu dilim yanar. Sensör yoksa false.</summary>
        public bool TryTouchSensor(ulong cellId, Vector3 at, bool onlyDark) =>
            isEnabled && IsShown(cellId) && cache.TryGetValue(cellId, out KitCellView view) && view.Sensor != null && view.Sensor.Touch(at, Time.time, onlyDark);

        // Yüksek koridorun tavanı da sayılır; üst kat sayılmaz.
        private const float LampsAbove = 9f;

        /// <summary>at'in (yatayda) range yakınındaki, oyuncuya uzak, görünen ve ışık veren lambaların fazları; sayısını döner.</summary>
        public int CollectLamps(Vector3 at, float range, Vector3 player, float fromPlayer, float[] phases)
        {
            int count = 0;
            if (!isEnabled) return 0;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Bounds.SqrDistance(at) > range * range || !view.Bounds.Contains(at + Vector3.up)) continue;
                foreach (LampSlice slice in view.Slices)
                {
                    foreach (LampSource lamp in slice.Members)
                    {
                        if (count == phases.Length) return count;
                        Vector3 way = lamp.Position - at;
                        if (lamp.Prop != null || way.x * way.x + way.z * way.z > range * range || way.y < 0f || way.y > LampsAbove || (lamp.Position - player).sqrMagnitude < fromPlayer * fromPlayer) continue;
                        phases[count++] = lamp.Phase;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// at'in (yatayda) range yakınındaki, görünen, sağlam ve şu an yanan lambaların fazları, yakından uzağa; sayısını döner.
        /// </summary>
        public int CollectNearLamps(Vector3 at, float range, float[] phases, float[] squares)
        {
            int count = 0;
            if (!isEnabled) return 0;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || !view.Bounds.Contains(at + Vector3.up)) continue;
                foreach (LampSlice slice in view.Slices)
                {
                    foreach (LampSource lamp in slice.Members)
                    {
                        if (lamp.Prop != null || lamp.Steady - lamp.SteadyB <= 0f) continue;
                        Vector3 way = lamp.Position - at;
                        float square = way.x * way.x + way.z * way.z;
                        if (square > range * range || way.y < 0f || way.y > LampsAbove || count == phases.Length && square >= squares[count - 1]) continue;
                        if (lamp.PowerAt(Outage, Palette.Areas[lamp.Tint], Time.time) <= 0f) continue;

                        int slot = count < phases.Length ? count++ : count - 1;
                        for (; slot > 0 && squares[slot - 1] > square; slot--)
                        {
                            squares[slot] = squares[slot - 1];
                            phases[slot] = phases[slot - 1];
                        }

                        squares[slot] = square;
                        phases[slot] = lamp.Phase;
                    }
                }
            }

            return count;
        }

        /// <summary>Eşya fiziğe geçti (toplu çizimden çıkar) ya da yerleşti; son duruşu oturum boyunca hatırlanır.</summary>
        public void OnPropChanged(KitProp prop)
        {
            touched[prop.Id] = prop;
            prop.WriteMatrix(modelTurn);
            isDirty = true;
        }

        /// <summary>Fizikteki eşya türünün çizimi (her kare).</summary>
        public void DrawLive(KitPart part, Matrix4x4[] matrices, int count, Bounds bounds)
        {
            int key = (int)part;
            if (count == 0 || meshes[key] == null) return;

            for (int sub = 0; sub < materials[key].Length; sub++)
            {
                RenderParams p = materials[key][sub];
                p.worldBounds = bounds;
                if (isLampLit && casts[key]) p.shadowCastingMode = ShadowCastingMode.On;
                Draw(p, meshes[key], sub, matrices, count);
            }
        }

        public Matrix4x4 ModelTurn => modelTurn;

        /// <summary>
        /// Hücrenin tavan ve duvar delikleri. Hücrenin mesh'i kitten önce kurulabilir: plan yoksa burada yapılır (hücre
        /// başına bir kez; yoksa kopuk önce kapalı görünürdü).
        /// </summary>
        public IReadOnlyList<KitHole> HolesOf(StructureCell cell)
        {
            if (cache.TryGetValue(cell.Id, out KitCellView view)) return view.Plan.Holes;
            if (!planned.TryGetValue(cell.Id, out KitPlan plan))
            {
                while (!planner.History.CatchUp(64)) { }
                planned.Add(cell.Id, plan = planner.Plan(cell));
            }

            return plan.Holes;
        }

        // Motorun duvarları gibi iri parçalar gölge düşürür; lamba gövdesi, kelepçe, ayak, vana, ızgara düşürmez.
        private static bool CastsShadow(KitPart part)
        {
            switch (part)
            {
                case KitPart.Lamba_Floresan:
                case KitPart.Lamba_Floresan_Bozuk:
                case KitPart.Lamba_Tavan_Bozuk:
                case KitPart.Kablo_Tava_Ayak:
                case KitPart.Boru_Kelepce:
                case KitPart.Boru_Vana:
                case KitPart.Izgara:
                case KitPart.Tutamak_Ayak:
                case KitPart.Moloz_Serpinti:
                case KitPart.Ampul_Ciplak:
                case KitPart.Alarm_Govde:
                case KitPart.Alarm_Kafa:
                    return false;
                default:
                    return true;
            }
        }

        private static int KeyOf(in KitPlacement p) => p.ScaleX < 0f ? (p.Part == KitPart.Tutamak_Uc ? HandrailMirrorKey : MirrorKey) : (int)p.Part;

        /// <summary>Yerleşimin matrisi (KitPlacement.ToWorld ile aynı). Aynalı parçanın mesh'i zaten aynadır.</summary>
        internal static Matrix4x4 MatrixOf(in KitPlacement p)
        {
            // Aynalı parçada x' = -x mesh'in içindedir; ölçek ve eğim aynen uygulanır.
            p.GetBasis(out Vec3 ax, out Vec3 ay, out Vec3 az);
            float scale = Mathf.Abs(p.ScaleX);
            var x = new Vector4((float)ax.X * scale, (float)ax.Y * scale + (p.Mount == KitMount.Upright ? p.Slope * scale : 0f), (float)ax.Z * scale, 0f);
            Vector3 at = KitCellView.ToVector(p.Position);
            return new Matrix4x4(x, KitCellView.ToVector(ay), KitCellView.ToVector(az), new Vector4(at.x, at.y, at.z, 1f));
        }

        private static float RangeOf(KitPart part)
        {
            switch (part)
            {
                case KitPart.Lamba_Floresan:
                case KitPart.Lamba_Floresan_Bozuk:
                case KitPart.Lamba_Tavan_Bozuk:
                case KitPart.Kolon_Kaide:
                case KitPart.Kolon_Govde:
                case KitPart.Kolon_Govde_Kirik:
                case KitPart.Kolon_Baslik:
                case KitPart.Kiris_Uc:
                case KitPart.Kiris_Orta:
                case KitPart.Kiris_Orta_Kirik:
                case KitPart.Kablo_Tava:
                case KitPart.Boru_Duz:
                case KitPart.Boru_Dirsek:
                case KitPart.Kanal_Duz:
                case KitPart.Ray_Duz:
                case KitPart.Ampul_Ciplak:
                    return LampRange;
                case KitPart.Kablo_Demet:
                case KitPart.Korkuluk_Dikme:
                case KitPart.Korkuluk_Dikme_Merdiven:
                case KitPart.Boru_Kelepce:
                case KitPart.Kablo_Tava_Ayak:
                case KitPart.Boru_Vana:
                case KitPart.Tutamak_Ayak:
                case KitPart.Moloz_Serpinti:
                    return SmallRange;
                default:
                    return NormalRange;
            }
        }

        // Menzildeki örnekler türe göre tek dizide toplanır; hedef 2 m oynayana ya da hücreler değişene kadar durur.
        private void Rebuild()
        {
            isDirty = false;
            builtAt = target;
            wasLive = Outage.IsLive;
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(casterCounts, 0, casterCounts.Length);
            Array.Clear(shrinkingCounts, 0, shrinkingCounts.Length);
            Array.Clear(shrunkCounts, 0, shrunkCounts.Length);
            Array.Clear(tubeCounts, 0, tubeCounts.Length);
            flickering.Clear();
            farTubes.Clear();
            movers.Clear();
            InstanceCount = 0;
            LampVersion++;
            if (!isEnabled) return;

            bool any = false;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Matrices.Length == 0) continue;

                float near = view.Bounds.SqrDistance(target);
                if (near > LampRange * LampRange) continue;

                if (!any) drawBounds = view.Bounds;
                else drawBounds.Encapsulate(view.Bounds);
                any = true;
                for (int key = 0; key < KeyCount; key++)
                {
                    if (IsMover(key)) continue;

                    int from = view.Starts[key], to = view.Starts[key + 1];
                    if (from < to && near <= (ranges[key] + RebuildStep) * (ranges[key] + RebuildStep)) Collect(key, view.Matrices, from, to);
                }

                if (isLampLit) CollectTubes(view);
                CollectMovers(view);
            }

            InstanceCount += movers.Count;

            for (int key = 0; key < KeyCount; key++) InstanceCount += counts[key] + casterCounts[key];
            Shrink();
            needsColliderSet = true;
        }

        private void Collect(int key, Matrix4x4[] source, int from, int to)
        {
            int count = counts[key];
            Matrix4x4[] buffer = buffers[key];
            if (buffer.Length < count + to - from)
            {
                Array.Resize(ref buffer, Math.Max(buffer.Length * 2, count + to - from));
                buffers[key] = buffer;
            }

            bool split = isLampLit && casts[key];
            int casterCount = casterCounts[key];
            Matrix4x4[] near = casters[key];
            if (split && near.Length < casterCount + to - from)
            {
                Array.Resize(ref near, Math.Max(near.Length * 2, casterCount + to - from));
                casters[key] = near;
            }

            float end = ranges[key] + RebuildStep, full = ranges[key] - ShrinkMeters - RebuildStep;
            for (int i = from; i < to; i++)
            {
                float dx = source[i].m03 - target.x, dy = source[i].m13 - target.y, dz = source[i].m23 - target.z;
                float distance = dx * dx + dy * dy + dz * dz;
                if (distance > end * end) continue;
                if (distance > full * full) AddShrinking(key, source[i]);
                else if (split && distance <= ShadowRange * ShadowRange) near[casterCount++] = source[i];
                else buffer[count++] = source[i];
            }

            counts[key] = count;
            casterCounts[key] = casterCount;
        }

        private void AddShrinking(int key, in Matrix4x4 matrix)
        {
            if (shrinking[key].Length == shrinkingCounts[key]) Array.Resize(ref shrinking[key], shrinking[key].Length * 2);
            shrinking[key][shrinkingCounts[key]++] = matrix;
        }

        // Menzilin sonundakileri oyuncunun şimdiki yerine göre küçültür; yerinden oynamadıysa iş yoktur.
        private void Shrink()
        {
            shrunkAt = target;
            for (int key = 0; key < KeyCount; key++)
            {
                shrunkCounts[key] = 0;
                if (shrinkingCounts[key] == 0) continue;

                int count = counts[key];
                if (buffers[key].Length < count + shrinkingCounts[key]) Array.Resize(ref buffers[key], Math.Max(buffers[key].Length * 2, count + shrinkingCounts[key]));
                for (int i = 0; i < shrinkingCounts[key]; i++)
                {
                    Matrix4x4 m = shrinking[key][i];
                    float dx = m.m03 - target.x, dy = m.m13 - target.y, dz = m.m23 - target.z;
                    float scale = Mathf.Min(1f, (ranges[key] - Mathf.Sqrt(dx * dx + dy * dy + dz * dz)) / ShrinkMeters);
                    if (scale <= 0.01f) continue;

                    m.SetColumn(0, m.GetColumn(0) * scale);
                    m.SetColumn(1, m.GetColumn(1) * scale);
                    m.SetColumn(2, m.GetColumn(2) * scale);
                    buffers[key][count + shrunkCounts[key]++] = m;
                }
            }
        }

        private static bool IsMover(int key) => key == (int)KitPart.Ampul_Ciplak || key == (int)KitPart.Projektor || key == (int)KitPart.Fan_Pervane || key == (int)KitPart.Alarm_Kafa || key == (int)KitPart.Ameliyat_Lambasi;

        private void CollectMovers(KitCellView view)
        {
            foreach (KitMover mover in view.Movers)
            {
                if (mover.Prop != null && mover.Prop.IsGone) continue;
                var at = (Vector3)mover.Matrix.GetColumn(3);
                float squared = (at - target).sqrMagnitude, range = LampRange + RebuildStep;
                if (squared > range * range) continue;

                if (isLampLit && mover.Part != KitPart.Fan_Pervane && mover.Part != KitPart.Alarm_Kafa && mover.Part != KitPart.Ameliyat_Lambasi && mover.State <= KitLampState.Flickering && squared > (HaloFrom - RebuildStep) * (HaloFrom - RebuildStep))
                {
                    Vector3 light = mover.Part == KitPart.Ampul_Ciplak ? Vector3.down * (float)KitPlanner.BulbDrop : (Vector3)mover.Matrix.GetColumn(2) * tubeOut;
                    farTubes.Add((at + light, mover.Tint, mover.Phase, mover.State == KitLampState.Lit, mover.Sensor));
                }

                float drawn = ranges[(int)mover.Part] + RebuildStep;
                if (squared <= drawn * drawn) movers.Add(mover);
            }
        }

        // Ampul, projektör, pervane: bu karenin duruşu ve parlaklığıyla.
        private int DrawMovers()
        {
            if (movers.Count == 0) return 0;

            Array.Clear(moverCounts, 0, moverCounts.Length);
            float time = Time.time, alarmDegrees = Outage.AlarmDegrees(time);
            for (int i = 0; i < movers.Count; i++)
            {
                KitMover mover = movers[i];
                float scale = Mathf.Min(1f, (ranges[(int)mover.Part] - Vector3.Distance(mover.Matrix.GetColumn(3), target)) / ShrinkMeters);
                if (scale <= 0.01f) continue;

                int level = !isLampLit ? 2 : mover.State > KitLampState.Flickering ? 0 : Outage.Index(Palette.Areas[mover.Tint], mover.State == KitLampState.Lit, mover.Phase, time);
                if (isLampLit && mover.Sensor != null) level = mover.Sensor.Limit(level, mover.Sensor.SliceOf(mover.Matrix.GetColumn(3)), mover.Phase, time);
                int bucket = Array.IndexOf(MoverParts, mover.Part) * Levels + level;
                Matrix4x4 m = mover.At(time, alarmDegrees);
                if (scale < 1f) m *= Matrix4x4.Scale(Vector3.one * scale);
                if (moverBuffers[bucket].Length == moverCounts[bucket]) Array.Resize(ref moverBuffers[bucket], moverBuffers[bucket].Length * 2);
                moverBuffers[bucket][moverCounts[bucket]++] = m;
            }

            int calls = 0;
            for (int bucket = 0; bucket < moverCounts.Length; bucket++)
            {
                int key = (int)MoverParts[bucket / Levels];
                if (moverCounts[bucket] == 0 || meshes[key] == null) continue;

                for (int sub = 0; sub < materials[key].Length; sub++)
                {
                    RenderParams p = materials[key][sub];
                    p.worldBounds = drawBounds;
                    if (isBulb[key][sub]) p.material = Palette.Bulbs[bucket % Levels];
                    if (isLampLit && casts[key]) p.shadowCastingMode = ShadowCastingMode.On;
                    calls += Draw(p, meshes[key], sub, moverBuffers[bucket], moverCounts[bucket]);
                }
            }

            return calls;
        }

        private void CollectTubes(KitCellView view)
        {
            int from = view.Starts[LampKey];
            for (int i = 0; i < view.Tubes.Length; i++)
            {
                Matrix4x4 m = view.Matrices[from + i];
                float dx = m.m03 - target.x, dy = m.m13 - target.y, dz = m.m23 - target.z, squared = dx * dx + dy * dy + dz * dz;
                if (squared > LampRange * LampRange) continue;

                var state = (KitLampState)view.Tubes[i];
                if (state <= KitLampState.Flickering && squared > (HaloFrom - RebuildStep) * (HaloFrom - RebuildStep))
                {
                    farTubes.Add(((Vector3)m.GetColumn(3) + (Vector3)m.GetColumn(2) * tubeOut, view.Tint, view.Phases[i], state == KitLampState.Lit, view.Sensor));
                }

                bool isLive = wasLive || view.Sensor != null;
                if (state == KitLampState.Flickering || (isLive && state == KitLampState.Lit)) flickering.Add((m, view.Tint, view.Phases[i], state == KitLampState.Lit, view.Sensor));
                else AddTube(LampPalette.BucketOf(view.Tint, state == KitLampState.Lit ? 2 : 0), tubeCounts, m);
            }
        }

        private void AddTube(int bucket, int[] into, in Matrix4x4 matrix)
        {
            if (tubes[bucket].Length <= into[bucket]) Array.Resize(ref tubes[bucket], tubes[bucket].Length * 2);
            tubes[bucket][into[bucket]++] = matrix;
        }

        // Yanan ve sönük tüpler sabittir; titreyenler bu karenin parlaklığındaki kovanın sonuna eklenir.
        private int DrawTubes(int sub)
        {
            Array.Copy(tubeCounts, frameTubes, tubeCounts.Length);
            for (int i = 0; i < flickering.Count; i++)
            {
                (Matrix4x4 matrix, int tint, float phase, bool steady, LampSensor sensor) = flickering[i];
                AddTube(LampPalette.BucketOf(tint, LevelOf(tint, steady, phase, sensor, matrix.GetColumn(3))), frameTubes, matrix);
            }

            int calls = 0;
            for (int bucket = 0; bucket < frameTubes.Length; bucket++)
            {
                if (frameTubes[bucket] == 0) continue;

                RenderParams p = materials[LampKey][sub];
                p.material = Palette.Tubes[bucket];
                p.worldBounds = drawBounds;
                for (int from = 0; from < frameTubes[bucket]; from += MaxInstancesPerCall)
                {
                    Graphics.RenderMeshInstanced(p, meshes[LampKey], sub, tubes[bucket], Math.Min(MaxInstancesPerCall, frameTubes[bucket] - from), from);
                    calls++;
                }
            }

            return calls;
        }

        private int LevelOf(int tint, bool steady, float phase, LampSensor sensor, Vector3 at)
        {
            int level = Outage.Index(Palette.Areas[tint], steady, phase, Time.time);
            return sensor != null ? sensor.Limit(level, sensor.SliceOf(at), phase, Time.time) : level;
        }

        private void DrawHalos()
        {
            halos.Clear();
            for (int i = 0; i < farTubes.Count; i++)
            {
                (Vector3 position, int tint, float phase, bool steady, LampSensor sensor) = farTubes[i];
                float share = Mathf.InverseLerp(HaloFrom, HaloFull, Vector3.Distance(position, target));
                share *= LampFlicker.Level(LevelOf(tint, steady, phase, sensor, position));
                if (share <= 0f) continue;

                Color c = Palette.Linear[tint];
                halos.Add(position, HaloRadius, new Vector3(c.r, c.g, c.b) * (share * HaloStrength), HaloMinPixels);
            }

            halos.Draw(drawBounds);
        }

        private readonly int[] frameTubes = new int[LampPalette.BucketCount];

        private void Draw()
        {
            if (wasLive || Outage.IsLive) Palette.ShowAlarm(Outage.AlarmLevel(Time.time));
            int calls = 0;
            for (int key = 0; key < KeyCount; key++)
            {
                Mesh mesh = meshes[key];
                int plain = counts[key] + shrunkCounts[key];
                if (plain + casterCounts[key] == 0 || mesh == null) continue;

                RenderParams[] list = materials[key];
                for (int sub = 0; sub < list.Length; sub++)
                {
                    if (isLampLit && isTube[key][sub])
                    {
                        if (key == LampKey)
                        {
                            calls += DrawTubes(sub);
                            continue;
                        }

                        // Kırık lambanın tüpü parlamaz.
                        RenderParams dark = list[sub];
                        dark.material = Palette.Tubes[0];
                        dark.worldBounds = drawBounds;
                        calls += Draw(dark, mesh, sub, buffers[key], plain);
                        continue;
                    }

                    RenderParams p = list[sub];
                    p.worldBounds = drawBounds;
                    calls += Draw(p, mesh, sub, buffers[key], plain);
                    if (casterCounts[key] == 0) continue;

                    p.shadowCastingMode = ShadowCastingMode.On;
                    calls += Draw(p, mesh, sub, casters[key], casterCounts[key]);
                }
            }

            calls += DrawMovers();
            calls += DrawWater();
            if (farTubes.Count > 0)
            {
                DrawHalos();
                calls++;
            }

            DrawCallCount = calls;
        }

        // Görünen hücrelerin suyu; lambalar kapalıyken (düz gri görünüm) çizilmez.
        private int DrawWater()
        {
            VisibleWater = 0;
            int calls = 0;
            if (water == null || !isLampLit) return 0;

            var p = new RenderParams(water) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, renderingLayerMask = uint.MaxValue };
            for (int i = 0; i < shown.Count; i++)
            {
                if (!cache.TryGetValue(shown[i], out KitCellView view) || view.Waters.Length == 0 || view.Bounds.SqrDistance(target) > WaterRange * WaterRange) continue;

                bool isSeen = view.Bounds.SqrDistance(target) <= WaterSeenRange * WaterSeenRange;
                VisibleWater++;
                foreach (WaterView w in view.Waters)
                {
                    float since = 0f;
                    if (waterSeen.TryGetValue(w.Key, out float first)) since = Time.time - first;
                    else if (isSeen) waterSeen.Add(w.Key, Time.time);

                    waterProperties.SetFloat(GrowthId, w.Growth(since));
                    waterProperties.SetVector(DripId, w.Drip);
                    p.matProps = waterProperties;
                    p.worldBounds = w.Mesh.bounds;
                    Graphics.RenderMesh(p, w.Mesh, 0, Matrix4x4.identity);
                    calls++;
                }
            }

            return calls;
        }

        /// <summary>Su şeklinin şu anki boyu (0.35-1); hiç görülmediyse ilk boyu (testler).</summary>
        internal float WaterGrowthOf(ulong cellId, int index)
        {
            WaterView w = cache[cellId].Waters[index];
            return w.Growth(waterSeen.TryGetValue(w.Key, out float first) ? Time.time - first : 0f);
        }

        // Suyun ilk görüldüğü an; oturum boyunca durur: dönünce su küçülmez.
        private const float WaterSeenRange = 30f;
        private static readonly int GrowthId = Shader.PropertyToID("_Growth"), DripId = Shader.PropertyToID("_Drip");
        private readonly Dictionary<ulong, float> waterSeen = new Dictionary<ulong, float>();
        private readonly MaterialPropertyBlock waterProperties = new MaterialPropertyBlock();

        private const float WaterRange = 90f;
        private readonly Material water;

        /// <summary>Son karede suyu çizilen hücre sayısı.</summary>
        public int VisibleWater { get; private set; }

        private static int Draw(in RenderParams p, Mesh mesh, int sub, Matrix4x4[] matrices, int count)
        {
            int calls = 0;
            for (int from = 0; from < count; from += MaxInstancesPerCall)
            {
                Graphics.RenderMeshInstanced(p, mesh, sub, matrices, Math.Min(MaxInstancesPerCall, count - from), from);
                calls++;
            }

            return calls;
        }

        // Yakındaki (görünen ya da kapı arkası) hücreler çarpışır; uzaklaşan bırakılır.
        private void UpdateColliderSet()
        {
            for (int i = solid.Count - 1; i >= 0; i--)
            {
                KitCellView view = solid[i];
                if (wanted.Contains(view.Id) && view.Bounds.SqrDistance(target) <= ColliderRelease * ColliderRelease) continue;

                ReleaseColliders(view);
                solid.RemoveAt(i);
            }

            foreach (ulong id in wanted)
            {
                if (!cache.TryGetValue(id, out KitCellView view) || view.Plan.Colliders.Count == 0 || solid.Contains(view)) continue;
                if (view.Bounds.SqrDistance(target) <= ColliderRange * ColliderRange) solid.Add(view);
            }
        }

        // Liste yenilendi: çarpışan hücreler bir sonraki karede seçilir (iki iş aynı kareye binmesin).
        private bool needsColliderSet;

        // Karede en çok bir avuç kutu konur.
        private void UpdateColliders()
        {
            if (needsColliderSet)
            {
                needsColliderSet = false;
                UpdateColliderSet();
            }

            const int PerFrame = 24;
            int placed = 0;
            for (int i = 0; i < solid.Count && placed < PerFrame; i++)
            {
                KitCellView view = solid[i];
                while (!view.HasColliders && placed < PerFrame)
                {
                    Aabb box = view.Plan.Colliders[view.Colliders.Count];
                    BoxCollider collider = freeColliders.Count > 0 ? freeColliders.Pop() : colliderRoot.AddComponent<BoxCollider>();
                    Vector3 min = KitCellView.ToVector(box.Min), max = KitCellView.ToVector(box.Max);
                    collider.center = (min + max) * 0.5f;
                    collider.size = max - min;
                    collider.enabled = true;
                    view.Colliders.Add(collider);
                    ColliderCount++;
                    placed++;
                }
            }
        }

        private void ReleaseColliders(KitCellView view)
        {
            foreach (BoxCollider collider in view.Colliders)
            {
                collider.enabled = false;
                freeColliders.Push(collider);
                ColliderCount--;
            }

            view.Colliders.Clear();
        }

        private void ReleaseAllColliders()
        {
            foreach (KitCellView view in solid) ReleaseColliders(view);
            solid.Clear();
        }

        public void Destroy()
        {
            halos.Destroy();
            foreach (KitCellView view in cache.Values) foreach (WaterView w in view.Waters) Object.Destroy(w.Mesh);
            if (colliderRoot != null) Object.Destroy(colliderRoot);
            Palette.Destroy();
            foreach (Material m in copies.Values) Object.Destroy(m);
        }

        // Motorun duvar ve tavan malzemesi toplu çizime kapalıdır: kopukların yüzeyi açık bir kopyasını kullanır.
        private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();

        private Material Instanced(Material source)
        {
            if (source == null || source.enableInstancing) return source;
            if (!copies.TryGetValue(source, out Material copy)) copies.Add(source, copy = new Material(source) { hideFlags = HideFlags.DontSave, enableInstancing = true });
            return copy;
        }

        // Eski düz ışıkta (L) tavan kendi ışır; lambalar açıkken ışımaz.
        private void ShowCopies()
        {
            foreach (KeyValuePair<Material, Material> pair in copies) pair.Value.SetColor("_EmissionColor", isLampLit ? Color.black : pair.Key.GetColor("_EmissionColor"));
        }
    }
}
