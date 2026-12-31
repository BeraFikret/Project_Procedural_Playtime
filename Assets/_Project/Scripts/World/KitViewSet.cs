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
        /// <summary>Ayna (Korkuluk_Uc) türü: parça türlerinden sonra.</summary>
        private const int MirrorKey = (int)KitPart.Korkuluk_Uc + 1;
        private const int KeyCount = MirrorKey + 1;

        private const int MaxInstancesPerCall = 1000;
        private const double PlanBudgetMs = 0.2;
        private const int MaxCachedCells = 2048;
        private const float SmallRange = 40f, NormalRange = 90f, LampRange = 150f;

        // Örnek listesi hedef bu kadar yer değiştirince yenilenir; menzile o pay eklenir.
        private const float RebuildStep = 2f;

        // Collider'lar hedefe bundan yakın hücrelerde; bırakma mesafesi daha uzun (sınırda gidip gelmesin).
        private const float ColliderRange = 48f, ColliderRelease = 60f;

        private readonly KitPlanner planner;
        private readonly Matrix4x4 modelTurn;
        private readonly GameObject colliderRoot;
        private readonly Stack<BoxCollider> freeColliders = new Stack<BoxCollider>();

        private readonly Mesh[] meshes = new Mesh[KeyCount];
        private readonly RenderParams[][] materials = new RenderParams[KeyCount][];
        private readonly float[] ranges = new float[KeyCount];
        private readonly Matrix4x4[][] buffers = new Matrix4x4[KeyCount][];
        private readonly int[] counts = new int[KeyCount];

        private readonly Dictionary<ulong, KitCellView> cache = new Dictionary<ulong, KitCellView>();
        private readonly List<StructureCell> unplanned = new List<StructureCell>();
        private readonly List<ulong> shown = new List<ulong>();
        private readonly HashSet<ulong> wanted = new HashSet<ulong>();
        private readonly List<ulong> scratch = new List<ulong>();
        private readonly List<KitCellView> solid = new List<KitCellView>();
        private readonly int[] order = new int[KeyCount + 1];

        private int nextUnplanned;
        private bool isDirty;
        private bool isEnabled = true;
        private Vector3 builtAt;
        private Vector3 target;
        private Bounds drawBounds;

        public KitViewSet(Transform parent, KitPlanner planner, KitSet set)
        {
            this.planner = planner;
            modelTurn = set.Turn180 ? Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) : Matrix4x4.identity;
            colliderRoot = new GameObject("KitColliders");
            colliderRoot.transform.SetParent(parent, false);
            for (int key = 0; key < KeyCount; key++)
            {
                KitPart part = key == MirrorKey ? KitPart.Korkuluk_Uc : (KitPart)key;
                ranges[key] = RangeOf(part);
                buffers[key] = new Matrix4x4[64];
                if (!set.TryGet(part, out KitPartData data)) continue;

                meshes[key] = key == MirrorKey ? set.MirroredRailEnd : data.Mesh;
                materials[key] = Array.ConvertAll(data.Materials, m => new RenderParams(m)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                });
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

        /// <summary>Son karede çizilen örnek sayısı.</summary>
        public int InstanceCount { get; private set; }

        /// <summary>Son karenin çizim çağrısı sayısı.</summary>
        public int DrawCallCount { get; private set; }

        /// <summary>Son Tick'in ana iş parçacığı süresi (ms).</summary>
        public float LastTickMs { get; private set; }

        /// <summary>Plan bekleyen iş kalmadı mı?</summary>
        public bool IsIdle => nextUnplanned >= unplanned.Count && !isDirty;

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

            foreach (ulong id in scratch) cache.Remove(id);
        }

        /// <summary>Kare başına iş: bütçeyle plan, gerekiyorsa liste, collider'lar ve çizim.</summary>
        public void Tick(Vector3 targetPosition)
        {
            long start = Stopwatch.GetTimestamp();
            target = targetPosition;
            bool worked = PlanWithinBudget(start);
            if ((targetPosition - builtAt).sqrMagnitude > RebuildStep * RebuildStep) isDirty = true;

            // Plan yapılan karede liste yenilenmez (iki iş aynı kareye binmesin); plan bitince ya da yerinden oynayınca.
            if (isDirty && !worked) Rebuild();
            else if (isEnabled && !worked) UpdateColliders();
            if (isEnabled) Draw();
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private bool PlanWithinBudget(long start)
        {
            bool worked = false;
            while (nextUnplanned < unplanned.Count)
            {
                worked = true;
                if (planner.History.CatchUp(4))
                {
                    StructureCell cell = unplanned[nextUnplanned++];
                    if (!cache.ContainsKey(cell.Id)) cache.Add(cell.Id, CreateView(cell));
                }

                if ((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency >= PlanBudgetMs) break;
            }

            if (worked) isDirty = true;
            return worked;
        }

        private KitCellView CreateView(StructureCell cell)
        {
            KitPlan plan = planner.Plan(cell);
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
            for (int i = 0; i < placements.Count; i++) matrices[order[KeyOf(placements[i])]++] = MatrixOf(placements[i]) * modelTurn;
            return new KitCellView(cell.Id, plan, bounds, matrices, starts);
        }

        private static int KeyOf(in KitPlacement p) => p.ScaleX < 0f ? MirrorKey : (int)p.Part;

        /// <summary>Yerleşimin matrisi (KitPlacement.ToWorld ile aynı). Aynalı parçanın mesh'i zaten aynadır.</summary>
        internal static Matrix4x4 MatrixOf(in KitPlacement p)
        {
            // Aynalı parçada x' = -x mesh'in içindedir; ölçek ve eğim aynen uygulanır.
            return Compose(p, KitPlacement.AxisX(p.Turns), KitPlacement.AxisZ(p.Turns), Mathf.Abs(p.ScaleX), p.Slope);
        }

        private static Matrix4x4 Compose(in KitPlacement p, Vec3 ax, Vec3 az, float scale, float slope)
        {
            var x = new Vector4((float)ax.X * scale, slope * scale, (float)ax.Z * scale, 0f);
            Vector4 y, z;
            if (p.Mount == KitMount.Upright)
            {
                y = new Vector4(0f, 1f, 0f, 0f);
                z = new Vector4((float)az.X, 0f, (float)az.Z, 0f);
            }
            else
            {
                x.y = 0f;
                y = new Vector4(-(float)az.X, 0f, -(float)az.Z, 0f);
                z = new Vector4(0f, 1f, 0f, 0f);
            }

            Vector3 at = KitCellView.ToVector(p.Position);
            return new Matrix4x4(x, y, z, new Vector4(at.x, at.y, at.z, 1f));
        }

        private static float RangeOf(KitPart part)
        {
            switch (part)
            {
                case KitPart.Lamba_Floresan:
                case KitPart.Lamba_Floresan_Bozuk:
                case KitPart.Lamba_Tavan_Bozuk:
                    return LampRange;
                case KitPart.Kablo_Demet:
                case KitPart.Korkuluk_Dikme:
                case KitPart.Korkuluk_Dikme_Merdiven:
                case KitPart.Boru_Kelepce:
                case KitPart.Kablo_Tava_Ayak:
                case KitPart.Boru_Vana:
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
            Array.Clear(counts, 0, counts.Length);
            InstanceCount = 0;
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
                    int from = view.Starts[key], to = view.Starts[key + 1];
                    if (from < to && near <= ranges[key] * ranges[key]) Collect(key, view.Matrices, from, to);
                }
            }

            for (int key = 0; key < KeyCount; key++) InstanceCount += counts[key];
            UpdateColliderSet();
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

            float limit = ranges[key] * ranges[key];
            for (int i = from; i < to; i++)
            {
                float dx = source[i].m03 - target.x, dy = source[i].m13 - target.y, dz = source[i].m23 - target.z;
                if (dx * dx + dy * dy + dz * dz <= limit) buffer[count++] = source[i];
            }

            counts[key] = count;
        }

        private void Draw()
        {
            int calls = 0;
            for (int key = 0; key < KeyCount; key++)
            {
                int count = counts[key];
                Mesh mesh = meshes[key];
                if (count == 0 || mesh == null) continue;

                RenderParams[] list = materials[key];
                for (int sub = 0; sub < list.Length; sub++)
                {
                    list[sub].worldBounds = drawBounds;
                    for (int from = 0; from < count; from += MaxInstancesPerCall)
                    {
                        Graphics.RenderMeshInstanced(list[sub], mesh, sub, buffers[key], Math.Min(MaxInstancesPerCall, count - from), from);
                        calls++;
                    }
                }
            }

            DrawCallCount = calls;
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

        // Karede en çok bir avuç kutu konur.
        private void UpdateColliders()
        {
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
            if (colliderRoot != null) Object.Destroy(colliderRoot);
        }
    }
}
