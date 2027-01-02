using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Oynar eşyanın fiziği (DESIGN.md bölüm 23). Uzaktaki eşya toplu çizimdedir; oyuncu 12 m'ye gelince havuzdan Rigidbody
    /// alır, ilk seferde hafifçe kıpırdar, durunca yine toplu çizilir ama yakındayken itilebilir. Son duruş KitProp'ta
    /// kalır. Dururken bellek ayrılmaz; üretime ve kayda dokunmaz.
    /// </summary>
    internal sealed class KitPropSet
    {
        public const float WakeRange = 12f;
        public const int MaxAwake = 40, MaxBodies = 72;

        private const float ReleaseRange = 15f, AwakeReleaseRange = 45f, ScanSeconds = 0.15f, FogDrop = 70f;
        private const int StartsPerScan = 10;

        // Bu kadar uyanık kalıp yavaşlayan eşya elle uyutulur (5 sn içinde dursun).
        private const float CalmAfter = 2f, CalmSpeed = 0.25f, StopAfter = 4f, StopSpeed = 0.6f;

        private readonly KitViewSet kit;
        private readonly Func<ulong, bool> isBuilt;
        private readonly Collider[] player;
        private readonly GameObject root;
        private readonly Stack<KitPropBody> free = new Stack<KitPropBody>(MaxBodies);
        private readonly List<KitPropBody> bodies = new List<KitPropBody>(MaxBodies);
        private readonly List<KitProp> found = new List<KitProp>(128);

        // Olayların kendi eşyası (merdiven ve şaftta): hiçbir planda yoktur, hep burada çizilir.
        private readonly List<KitProp> extras = new List<KitProp>(8);
        private readonly Dictionary<KitPart, Mesh> hulls = new Dictionary<KitPart, Mesh>();
        private readonly Dictionary<KitPart, Bounds> sizes = new Dictionary<KitPart, Bounds>();
        private readonly KitPart[] parts;
        private readonly Matrix4x4[][] live;
        private readonly int[] liveCounts;
        private readonly KitPropEvents events;
        private Bounds liveBounds;
        private float nextScan;
        private uint random;

        public KitPropSet(Transform parent, KitViewSet kit, KitSet set, Func<ulong, bool> isBuilt, int seed, Collider[] player)
        {
            this.kit = kit;
            this.isBuilt = isBuilt;
            this.player = player;
            random = (uint)seed * 2654435769u | 1u;
            root = new GameObject("KitProps");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < MaxBodies; i++) free.Push(new KitPropBody(root.transform));

            var movable = new List<KitPart>();
            foreach (KitPart part in (KitPart[])Enum.GetValues(typeof(KitPart)))
            {
                if (!KitPlan.IsMovable(part) || !set.TryGet(part, out _)) continue;

                movable.Add(part);
                Bounds b = set.SolidBoundsOf(part);
                sizes[part] = b;
                if (part == KitPart.Varil || part == KitPart.Gaz_Tupu || part == KitPart.Kova) hulls[part] = Prism(b, part.ToString());
            }

            parts = movable.ToArray();
            live = Array.ConvertAll(parts, _ => new Matrix4x4[MaxBodies + 8]);
            liveCounts = new int[parts.Length];
            events = new KitPropEvents(this, kit, seed, Clock);
        }

        public int AwakeCount { get; private set; }
        public int BodyCount => bodies.Count;
        public float LastTickMs { get; private set; }
        public KitPropEvents Events => events;

        /// <summary>Olayların ve takipçinin izlerinin ortak saati.</summary>
        public TraceClock Clock { get; } = new TraceClock();
        internal IReadOnlyList<KitPropBody> Bodies => bodies;
        internal IReadOnlyList<KitProp> Extras => extras;

        /// <summary>İlk yaklaşmanın itişi verilsin mi (testler durağan eşya için kapatır)?</summary>
        internal bool IsNudging { get; set; } = true;

        public void Tick(Vector3 target, Vector3 forward, StructureCell cell, float deltaTime)
        {
            long start = Stopwatch.GetTimestamp();
            if (!kit.IsEnabled)
            {
                for (int i = bodies.Count - 1; i >= 0; i--) Release(i);
                AwakeCount = 0;
                return;
            }

            Array.Clear(liveCounts, 0, liveCounts.Length);
            liveBounds = new Bounds(target, Vector3.one * 200f);
            UpdateBodies(target, deltaTime);
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + ScanSeconds;
                Scan(target);
                events.Tick(target, forward, cell);
            }

            for (int i = 0; i < extras.Count; i++) if (!extras[i].IsGone && !extras[i].IsLive && kit.IsShown(extras[i].CellId)) AddLive(extras[i]);
            for (int i = 0; i < parts.Length; i++) kit.DrawLive(parts[i], live[i], liveCounts[i], liveBounds);
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private void UpdateBodies(Vector3 target, float deltaTime)
        {
            int awake = 0;
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                KitPropBody body = bodies[i];
                KitProp prop = body.Prop;
                Vector3 at = body.Position;
                float squared = (at - target).sqrMagnitude;
                if (body.IsAwake && at.y < target.y - FogDrop && body.Body.linearVelocity.y < -2f) // Düşüyor ve siste.
                {
                    prop.IsGone = true;
                    Release(i);
                    continue;
                }

                // Hücresi görünmeyenin zemini de çarpışmaz: eşya olduğu yerde kalır.
                if (!kit.IsShown(prop.CellId) || squared > AwakeReleaseRange * AwakeReleaseRange)
                {
                    Release(i);
                    continue;
                }

                if (!body.IsAwake)
                {
                    if (prop.IsLive) SetLive(body, false);
                    if (squared > ReleaseRange * ReleaseRange) Release(i);
                    continue;
                }

                awake++;
                body.AwakeSeconds += deltaTime;
                if (!prop.IsLive) SetLive(body, true);
                float speed = body.Body.linearVelocity.magnitude + 0.3f * body.Body.angularVelocity.magnitude;
                if (body.AwakeSeconds > CalmAfter && speed < CalmSpeed || body.AwakeSeconds > StopAfter && speed < StopSpeed) body.Settle();
                prop.Pose = body.ReadPose();
                AddLive(prop);
            }

            AwakeCount = awake;
        }

        private void AddLive(KitProp prop)
        {
            if (prop.Part == KitPart.Projektor) return; // Işığıyla birlikte KitMover çizer.

            int k = Array.IndexOf(parts, prop.Part);
            if (k >= 0 && liveCounts[k] < live[k].Length) live[k][liveCounts[k]++] = prop.Pose * kit.ModelTurn;
        }

        private void SetLive(KitPropBody body, bool isLive)
        {
            body.Prop.Pose = body.ReadPose();
            body.Prop.IsLive = isLive;
            if (!isLive) body.AwakeSeconds = 0f;
            if (!extras.Contains(body.Prop)) kit.OnPropChanged(body.Prop);
        }

        private void Release(int i)
        {
            KitPropBody body = bodies[i];
            bool isExtra = extras.Contains(body.Prop);
            if (body.Prop.IsLive || body.Prop.IsGone)
            {
                body.Prop.Pose = body.ReadPose();
                body.Prop.IsLive = false;
                if (!isExtra) kit.OnPropChanged(body.Prop);
            }

            if (isExtra && body.Prop.IsGone) extras.Remove(body.Prop);
            body.End();
            free.Push(body);
            bodies[i] = bodies[bodies.Count - 1];
            bodies.RemoveAt(bodies.Count - 1);
        }

        private void Scan(Vector3 target)
        {
            if (free.Count == 0) return;

            found.Clear();
            kit.CollectProps(found, target, WakeRange);
            for (int i = 0; i < extras.Count; i++) if (!extras[i].IsLive && (extras[i].Position - target).sqrMagnitude <= WakeRange * WakeRange) found.Add(extras[i]);

            int started = 0, awake = AwakeCount;
            for (int i = 0; i < found.Count && started < StartsPerScan && free.Count > 0; i++)
            {
                KitProp prop = found[i];
                if (HasBody(prop)) continue;
                if (awake >= MaxAwake || !isBuilt(prop.CellId)) continue;

                KitPropBody body = Add(prop);
                started++;
                if (prop.IsNudged || !IsNudging) continue;

                prop.IsNudged = true;
                awake++;
                float angle = Next() * Mathf.PI * 2f, speed = Mathf.Lerp(0.2f, 0.8f, Next());
                body.Push(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * speed, new Vector3(Next() - 0.5f, Next() - 0.5f, Next() - 0.5f) * 1.6f);
            }
        }

        private bool HasBody(KitProp prop)
        {
            for (int i = 0; i < bodies.Count; i++) if (bodies[i].Prop == prop) return true;
            return false;
        }

        private KitPropBody Add(KitProp prop)
        {
            KitPropBody body = free.Pop();
            hulls.TryGetValue(prop.Part, out Mesh hull);
            body.Begin(prop, sizes[prop.Part], hull, MassOf(prop.Part), player);
            bodies.Add(body);
            return body;
        }

        /// <summary>Eşyayı güçlü iter ("az önce biri geçti"); gövde yoksa false.</summary>
        internal bool TryShove(KitProp prop, Vector3 velocity)
        {
            KitPropBody body = null;
            for (int i = 0; i < bodies.Count; i++) if (bodies[i].Prop == prop) body = bodies[i];
            if (body == null)
            {
                if (free.Count == 0 || !isBuilt(prop.CellId)) return false;
                body = Add(prop);
            }

            prop.IsNudged = true;
            Vector3 roll = Vector3.Cross(Vector3.up, velocity);
            body.Push(velocity, roll * 1.5f + new Vector3(0f, Next() - 0.5f, 0f) * 2f);
            return true;
        }

        /// <summary>Planda olmayan eşya (merdiven ve şaft olayı).</summary>
        internal KitProp AddExtra(KitPart part, ulong cellId, Matrix4x4 pose)
        {
            var prop = new KitProp(((ulong)Next32() << 32) | Next32(), part, cellId, pose);
            extras.Add(prop);
            return prop;
        }

        internal bool IsBuilt(ulong cellId) => isBuilt(cellId);

        /// <summary>Görüntü için sayı (0-1); üretime girmez.</summary>
        internal float Next() => (Next32() & 0xFFFFFF) / 16777216f;

        private uint Next32()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return random;
        }

        private static float MassOf(KitPart part)
        {
            switch (part)
            {
                case KitPart.Varil: return 18f;
                case KitPart.Gaz_Tupu: return 22f;
                case KitPart.Beton_Parca: return 20f;
                case KitPart.Palet: return 14f;
                case KitPart.Tekerlekli_Sandalye: return 12f;
                case KitPart.Alet_Sehpasi: return 9f;
                case KitPart.Projektor: return 7f;
                case KitPart.Kova: return 1.5f;
                default: return 4f;
            }
        }

        // Yuvarlanan eşyanın gövdesi: 12 kenarlı dik prizma.
        private static Mesh Prism(Bounds b, string name)
        {
            const int Sides = 12;
            var vertices = new Vector3[Sides * 2];
            var triangles = new List<int>();
            for (int i = 0; i < Sides; i++)
            {
                float a = Mathf.PI * 2f * i / Sides, x = b.center.x + b.extents.x * Mathf.Cos(a), z = b.center.z + b.extents.z * Mathf.Sin(a);
                vertices[2 * i] = new Vector3(x, b.min.y, z);
                vertices[2 * i + 1] = new Vector3(x, b.max.y, z);
                int j = (i + 1) % Sides;
                triangles.AddRange(new[] { 2 * i, 2 * i + 1, 2 * j, 2 * j, 2 * i + 1, 2 * j + 1 });
                if (i >= 2) triangles.AddRange(new[] { 0, 2 * i - 2, 2 * i, 1, 2 * i + 1, 2 * i - 1 });
            }

            var mesh = new Mesh { name = "KitProp" + name, hideFlags = HideFlags.DontSave, vertices = vertices };
            mesh.SetTriangles(triangles, 0);
            Physics.BakeMesh(mesh.GetEntityId(), true);
            return mesh;
        }

        public void Destroy()
        {
            foreach (Mesh hull in hulls.Values) Object.Destroy(hull);
            if (root != null) Object.Destroy(root);
        }
    }
}
