using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünen taşıyıcı ayağın lambaları (DESIGN.md bölüm 21, "Taşıyıcı ayak"): tüpler instanced çizilir; her kapının tek
    /// ışığı hep açıktır (en yakın 6'sı gölgeli), rampa, köprü ve küp lambalarının en yakın 12'si gerçek ışık alır (4'ü
    /// gölgeli). Haleler ve toz tek çağrıdır. Oyuncu ayaktayken çevresinde çok zayıf bir dolgu ışığı vardır. Dururken
    /// bellek ayırmaz. Aynı anda en çok bir ayak görünür (aralarında 700 m vardır).
    /// </summary>
    internal sealed class SupportLightSet
    {
        private const int DoorShadows = 6, SmallLights = 12, SmallShadows = 4;

        // Sönmekte olanlar için pay.
        private const int SmallPool = SmallLights + 4;

        // URP gölgeyi kameradan 50 m ötede söndürür: bundan uzaktaki kapının gölge haritası boşa gider.
        private const float ShadowReach = 78f;
        private const float FadeSeconds = 0.4f, Hysteresis = 2f, ReselectStep = 1f;
        private const int StartsPerFrame = 4;
        private const float TubeGlow = 2.2f, TubeOut = 0.12f;

        // Kapı ışığı: korkuluğun (4 m) ötesinde, açıklığın üstünde; duvara ve biraz aşağı bakar. Korkuluk duvara gölge düşürür.
        private const float DoorOut = 6f, DoorUp = 5f, DoorTilt = 0.2f, DoorAngle = 168f, HalfDoorShare = 0.6f;

        // Hale: kapı, rampa, köprü, küp, yukarıdakiler.
        private static readonly float[] HaloRadius = { 0.9f, 0.75f, 0.5f, 0.6f, 0.6f };
        private static readonly float[] HaloStrength = { 1.6f, 1.2f, 0.9f, 0.7f, 0.45f };
        private const float HaloMinPixels = 3.5f;

        private const float DustBox = 14f, DustRadius = 0.006f, DustShare = 0.3f, DustFade = 2f;

        private struct Halo
        {
            public Vector3 Position;
            public float Radius;
            public Vector3 Color;
            public float MinPixels;
            public const int Stride = 32;
        }

        private readonly SupportLightData look;
        private readonly WorldLedger ledger;
        private readonly GameObject root;
        private readonly Mesh lampMesh, quad;
        private readonly Matrix4x4 modelTurn;
        private readonly RenderParams[] body;
        private readonly bool[] isTube;
        private readonly Material litTube, halfTube, darkTube;
        private readonly Material haloMaterial;
        private readonly MaterialPropertyBlock haloProperties = new MaterialPropertyBlock();
        private readonly List<SupportLight> doorLights = new List<SupportLight>();
        private readonly SupportLight[] smallLights = new SupportLight[SmallPool];
        private readonly SupportLight fill;
        private readonly Color linearTint;

        // Görünen ayak.
        private ulong legCell;
        private bool isShown;
        private uint layer;
        private SupportLamp[] lamps = Array.Empty<SupportLamp>();
        private Vector3[] tubePositions = Array.Empty<Vector3>();
        private float[] phases = Array.Empty<float>();
        private readonly List<(Vector3 Sill, Vector3 Inward, float Share)> doors = new List<(Vector3, Vector3, float)>();
        private Matrix4x4[] all = Array.Empty<Matrix4x4>(), steady = Array.Empty<Matrix4x4>(), dark = Array.Empty<Matrix4x4>(), half = Array.Empty<Matrix4x4>();
        private int steadyCount, darkCount;
        private Bounds bounds;

        private readonly List<(float Distance, int Index)> order = new List<(float, int)>(256);
        private readonly Comparison<(float Distance, int Index)> byDistance = (a, b) => a.Distance.CompareTo(b.Distance);
        private Vector3 selectedAt;
        private bool mustSelect;
        private int wantedShadows;

        private GraphicsBuffer buffer;
        private Halo[] halos = Array.Empty<Halo>();
        private int haloCount;
        private readonly Vector3[] dust;

        public SupportLightSet(Transform parent, KitSet set, WorldLedger ledger)
        {
            look = set.Support;
            this.ledger = ledger;
            root = new GameObject("SupportLights");
            root.transform.SetParent(parent, false);
            linearTint = look.LampColor.linear;
            for (int i = 0; i < smallLights.Length; i++) smallLights[i] = new SupportLight(root.transform, LightType.Spot);
            fill = new SupportLight(root.transform, LightType.Point);
            modelTurn = set.Turn180 ? Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) : Matrix4x4.identity;
            if (set.TryGet(KitPart.Lamba_Floresan, out KitPartData lamp))
            {
                lampMesh = lamp.Mesh;
                isTube = Array.ConvertAll(lamp.Materials, m => m != null && m.name == KitViewSet.TubeMaterial);
                body = Array.ConvertAll(lamp.Materials, m => new RenderParams(m) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, renderingLayerMask = uint.MaxValue });
                Material tube = Array.Find(lamp.Materials, m => m != null && m.name == KitViewSet.TubeMaterial);
                if (tube != null)
                {
                    litTube = Tube(tube, linearTint * TubeGlow);
                    halfTube = Tube(tube, linearTint * (TubeGlow * LampFlicker.Half));
                    darkTube = Tube(tube, Color.black);
                }
            }

            Shader shader = set.HaloShader != null ? set.HaloShader : Shader.Find("ProjectProceduralPlaytime/LampHalo");
            if (shader != null) haloMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            quad = new Mesh { name = "Halo", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f) };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };

            dust = new Vector3[look.DustCount];
            for (int i = 0; i < dust.Length; i++)
            {
                ulong h = Core.Hashing.WorldHash.Mix64((ulong)i + 1UL);
                dust[i] = new Vector3((h & 0xFFFF) / 65536f, ((h >> 16) & 0xFFFF) / 65536f, ((h >> 32) & 0xFFFF) / 65536f) * DustBox;
            }
        }

        private static Material Tube(Material source, Color emission)
        {
            var material = new Material(source) { hideFlags = HideFlags.DontSave };
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        public int ShadowedCount { get; private set; }
        public float LastTickMs { get; private set; }
        public int LightCount { get; private set; }

        /// <summary>Bu kümenin istediği ya da hâlâ tuttuğu gölge haritası sayısı; kalanı koridor lambalarınındır.</summary>
        public int ReservedShadows => Mathf.Max(wantedShadows, ShadowedCount);

        /// <summary>Kapı arkasında bekleyen ayağın planı da önceden yapılır; yalnızca çizilen ayak ışık verir.</summary>
        public void Sync(List<StructureCell> rendered, List<StructureCell> prepared)
        {
            isShown = Load(rendered);
            if (!isShown) Load(prepared);
        }

        private bool Load(List<StructureCell> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                StructureCell cell = cells[i];
                if (cell.Kind != CellKind.Shaft || !ledger.TryGetPiece(cell.Id, out GrowthPiece piece) || !(piece.Shape is FacilitySupportShape shape)) continue;

                if (cell.Id != legCell)
                {
                    LedgerEntry e = piece.Entry;
                    Use(cell.Id, SupportLampPlanner.Plan(shape.Layout.Seed,
                        shape.ShaftOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ),
                        shape.InteriorOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ)));
                }

                return true;
            }

            return false;
        }

        private void Use(ulong cell, SupportLamp[] plan)
        {
            TurnOff();
            legCell = cell;
            layer = ChunkView3D.LayerOf(cell);
            lamps = plan;
            doors.Clear();
            all = new Matrix4x4[plan.Length];
            steady = new Matrix4x4[plan.Length];
            dark = new Matrix4x4[plan.Length];
            half = new Matrix4x4[plan.Length];
            tubePositions = new Vector3[plan.Length];
            phases = new float[plan.Length];
            steadyCount = darkCount = 0;
            for (int i = 0; i < plan.Length; i++)
            {
                SupportLamp lamp = plan[i];
                Vector3 at = KitCellView.ToVector(lamp.Position), facing = KitCellView.ToVector(lamp.Facing);
                all[i] = MatrixOf(at, KitCellView.ToVector(lamp.Along), facing, (float)lamp.Scale) * modelTurn;
                tubePositions[i] = at + facing * TubeOut;
                phases[i] = (lamp.Hash & 0xFFFF) / 65536f;
                if (lamp.State == KitLampState.Lit) steady[steadyCount++] = all[i];
                else if (lamp.State == KitLampState.Dark) dark[darkCount++] = all[i];
                if (i == 0) bounds = new Bounds(at, Vector3.one);
                else bounds.Encapsulate(at);

                // Kapının iki lambası art arda gelir.
                if (lamp.Kind != SupportLampKind.Door || i == 0 || plan[i - 1].Kind != SupportLampKind.Door || plan[i - 1].Door != lamp.Door) continue;
                Vector3 middle = (KitCellView.ToVector(plan[i - 1].Position) + at) * 0.5f;
                doors.Add((middle + Vector3.down * (float)SupportLampRule.Default.DoorHeight, facing, lamp.IsGlowing && plan[i - 1].IsGlowing ? 1f : HalfDoorShare));
            }

            bounds.Expand(2f * DustBox);
            while (doorLights.Count < doors.Count) doorLights.Add(new SupportLight(root.transform, LightType.Spot));
            int capacity = plan.Length + dust.Length;
            if (halos.Length < capacity)
            {
                halos = new Halo[capacity];
                buffer?.Dispose();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Math.Max(1, capacity), Halo.Stride);
                haloProperties.SetBuffer("_Halos", buffer);
            }

            mustSelect = true;
        }

        // Modelin X'i tüp boyunca, -Z'si odaya bakar.
        private static Matrix4x4 MatrixOf(Vector3 at, Vector3 along, Vector3 facing, float scale)
        {
            Vector3 z = -facing, y = Vector3.Cross(z, along);
            return new Matrix4x4(along * scale, y * scale, z * scale, new Vector4(at.x, at.y, at.z, 1f));
        }

        /// <param name="isInside">Oyuncu ayağın içinde mi (dolgu ışığı ve toz)?</param>
        /// <param name="otherShadows">Koridor lambalarının şu an tuttuğu gölge haritası sayısı.</param>
        public void Tick(Vector3 target, bool isOn, bool isInside, int otherShadows, float deltaTime, float time)
        {
            if (!isOn || !isShown)
            {
                TurnOff();
                return;
            }

            long start = Stopwatch.GetTimestamp();
            if (mustSelect || (target - selectedAt).sqrMagnitude > ReselectStep * ReselectStep) Select(target);
            Fade(deltaTime / FadeSeconds, otherShadows, time);
            TickFill(target, isInside, deltaTime / FadeSeconds);
            DrawTubes(time);
            DrawHalos(target, isInside, time);
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private void Select(Vector3 target)
        {
            selectedAt = target;
            mustSelect = false;
            wantedShadows = 0;
            order.Clear();
            for (int i = 0; i < doors.Count; i++) order.Add(((DoorPosition(i) - target).magnitude - (doorLights[i].WantsShadow ? Hysteresis : 0f), i));
            order.Sort(byDistance);
            int started = 0;
            for (int k = 0; k < order.Count; k++)
            {
                SupportLight light = doorLights[order[k].Index];
                if (!light.IsUsed)
                {
                    if (started == StartsPerFrame)
                    {
                        mustSelect = true;
                        continue;
                    }

                    started++;
                    StartDoor(order[k].Index, light);
                }

                light.IsWanted = true;
                light.WantsShadow = k < DoorShadows && order[k].Distance < ShadowReach;
                if (light.WantsShadow) wantedShadows++;
            }

            order.Clear();
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i].Kind == SupportLampKind.Door || !lamps[i].IsGlowing) continue;
                SupportLight current = Find(i);
                order.Add(((tubePositions[i] - target).magnitude - (current != null && current.IsWanted ? Hysteresis : 0f), i));
            }

            order.Sort(byDistance);
            foreach (SupportLight light in smallLights) light.IsWanted = false;
            for (int k = 0; k < order.Count && k < SmallLights; k++)
            {
                SupportLight light = Find(order[k].Index);
                if (light == null)
                {
                    light = started < StartsPerFrame ? FindFree() : null;
                    if (light == null)
                    {
                        mustSelect = true;
                        continue;
                    }

                    started++;
                    StartSmall(order[k].Index, light);
                }

                light.IsWanted = true;
                light.WantsShadow = k < SmallShadows && order[k].Distance < ShadowReach;
                if (light.WantsShadow) wantedShadows++;
            }
        }

        private Vector3 DoorPosition(int door) => doors[door].Sill + doors[door].Inward * DoorOut + Vector3.up * DoorUp;

        private void StartDoor(int door, SupportLight light) =>
            light.Begin(door, DoorPosition(door), (-doors[door].Inward + Vector3.down * DoorTilt).normalized, DoorAngle, look.DoorRange,
                look.DoorPower * doors[door].Share, look.LampColor, layer);

        private void StartSmall(int index, SupportLight light)
        {
            Vector3 at = KitCellView.ToVector(lamps[index].Position), facing = KitCellView.ToVector(lamps[index].Facing);
            switch (lamps[index].Kind)
            {
                case SupportLampKind.Catwalk:
                    light.Begin(index, at + facing * 0.3f + Vector3.up * 0.5f, (Vector3.down + facing * 0.5f).normalized, 155f, 9f, look.SmallPower * 0.6f, look.LampColor, layer);
                    break;
                case SupportLampKind.Cube:
                    // Alttan yukarı: küpün altı seçilsin.
                    light.Begin(index, at + Vector3.down * 2.5f, Vector3.up, 150f, 10f, look.SmallPower * 0.5f, look.LampColor, layer);
                    break;
                case SupportLampKind.Upper:
                    light.Begin(index, at + facing * 1.5f, (-facing + Vector3.down * 0.3f).normalized, 155f, 12f, look.SmallPower * 0.3f, look.LampColor, layer);
                    break;
                default:
                    light.Begin(index, at + facing * 2.5f + Vector3.up * 0.5f, (Vector3.down - facing * 0.6f).normalized, 165f, 14f, look.SmallPower, look.LampColor, layer);
                    break;
            }
        }

        private void Fade(float step, int otherShadows, float time)
        {
            int shadowed = 0;
            foreach (SupportLight light in doorLights) if (light.HasShadow) shadowed++;
            foreach (SupportLight light in smallLights) if (light.HasShadow) shadowed++;
            int lit = 0, free = LampLightSet.MaxShadowed - otherShadows - shadowed;
            foreach (SupportLight light in doorLights) FadeOne(light, step, 1f, ref shadowed, ref free, ref lit);
            foreach (SupportLight light in smallLights)
            {
                if (!light.IsUsed) continue;
                float level = lamps[light.Key].State == KitLampState.Flickering ? LampFlicker.Level(LampFlicker.LevelIndex(phases[light.Key], time)) : 1f;
                FadeOne(light, step, level, ref shadowed, ref free, ref lit);
            }

            ShadowedCount = shadowed;
            LightCount = lit;
        }

        private static void FadeOne(SupportLight light, float step, float level, ref int shadowed, ref int free, ref int lit)
        {
            if (!light.IsUsed) return;

            if (light.IsWanted && light.WantsShadow && (light.HasShadow || free > 0))
            {
                if (!light.HasShadow)
                {
                    shadowed++;
                    free--;
                }

                // Yeni ışık gölgesiyle doğar.
                light.SetShadow(light.Fade <= 0f ? 1f : Mathf.Min(1f, light.Shadow + step));
            }
            else if (light.HasShadow)
            {
                light.SetShadow(Mathf.Max(0f, light.Shadow - step));
                if (!light.HasShadow)
                {
                    shadowed--;
                    free++;
                }
            }

            light.Fade = Mathf.Clamp01(light.Fade + (light.IsWanted ? step : -step));
            if (light.Fade <= 0f && !light.IsWanted)
            {
                if (light.HasShadow) shadowed--;
                light.End();
                return;
            }

            lit++;
            light.Show(light.Fade * level);
        }

        private void TickFill(Vector3 target, bool isInside, float step)
        {
            bool wanted = isInside && look.FillPower > 0f;
            if (!wanted && !fill.IsUsed) return;

            if (!fill.IsUsed) fill.Begin(0, target, Vector3.down, 0f, look.FillRange, look.FillPower, look.LampColor, layer);
            fill.Fade = Mathf.Clamp01(fill.Fade + (wanted ? step : -step));
            fill.Move(target);
            fill.Show(fill.Fade);
            if (!wanted && fill.Fade <= 0f) fill.End();
        }

        private void DrawTubes(float time)
        {
            if (lampMesh == null || litTube == null) return;

            // Titreyenler bu karenin parlaklığındaki dizinin sonuna eklenir.
            int lit = steadyCount, off = darkCount, mid = 0;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i].State != KitLampState.Flickering) continue;
                int level = LampFlicker.LevelIndex(phases[i], time);
                if (level == 2) steady[lit++] = all[i];
                else if (level == 1) half[mid++] = all[i];
                else dark[off++] = all[i];
            }

            for (int sub = 0; sub < body.Length; sub++)
            {
                RenderParams p = body[sub];
                p.worldBounds = bounds;
                if (!isTube[sub])
                {
                    Graphics.RenderMeshInstanced(p, lampMesh, sub, all, all.Length);
                    continue;
                }

                Draw(p, sub, litTube, steady, lit);
                Draw(p, sub, halfTube, half, mid);
                Draw(p, sub, darkTube, dark, off);
            }
        }

        private void Draw(RenderParams p, int sub, Material material, Matrix4x4[] matrices, int count)
        {
            if (count == 0) return;
            p.material = material;
            Graphics.RenderMeshInstanced(p, lampMesh, sub, matrices, count);
        }

        private void DrawHalos(Vector3 target, bool isInside, float time)
        {
            haloCount = 0;
            if (haloMaterial == null || buffer == null) return;

            var tint = new Vector3(linearTint.r, linearTint.g, linearTint.b);
            if (look.Halo > 0f)
            {
                for (int i = 0; i < lamps.Length; i++)
                {
                    if (!lamps[i].IsGlowing) continue;
                    float level = lamps[i].State == KitLampState.Flickering ? LampFlicker.Level(LampFlicker.LevelIndex(phases[i], time)) : 1f;
                    int kind = (int)lamps[i].Kind;
                    halos[haloCount++] = new Halo { Position = tubePositions[i], Radius = HaloRadius[kind], Color = tint * (HaloStrength[kind] * look.Halo * level), MinPixels = HaloMinPixels };
                }
            }

            if (isInside && look.DustBrightness > 0f) AddDust(target, tint, time);
            if (haloCount == 0) return;

            buffer.SetData(halos, 0, 0, haloCount);
            var p = new RenderParams(haloMaterial) { worldBounds = bounds, matProps = haloProperties, shadowCastingMode = ShadowCastingMode.Off, renderingLayerMask = uint.MaxValue };
            Graphics.RenderMeshPrimitives(p, quad, 0, haloCount);
        }

        // Parçacıklar dünyada durur, kutu oyuncuyla kayar; parlaklık çevredeki ışıklardan gelir (karanlıkta görünmez).
        private void AddDust(Vector3 center, Vector3 tint, float time)
        {
            var drift = new Vector3(0.05f * time, -0.03f * time, 0.035f * time);
            for (int i = 0; i < dust.Length; i++)
            {
                Vector3 sway = new Vector3(Mathf.Sin(time * 0.31f + i), Mathf.Sin(time * 0.23f + 2f * i), Mathf.Cos(time * 0.27f + 3f * i)) * 0.15f;
                Vector3 local = dust[i] + drift + sway - center;
                local = new Vector3(Mathf.Repeat(local.x, DustBox), Mathf.Repeat(local.y, DustBox), Mathf.Repeat(local.z, DustBox)) - Vector3.one * (DustBox * 0.5f);
                float edge = Mathf.Clamp01((DustBox * 0.5f - local.magnitude) / DustFade);
                if (edge <= 0f) continue;

                Vector3 at = center + local;
                float light = edge * (LightAt(at, doorLights) + LightAt(at, smallLights)) * DustShare * look.DustBrightness;
                if (light < 0.004f) continue;
                halos[haloCount++] = new Halo { Position = at, Radius = DustRadius * (1f + (i % 3) * 0.5f), Color = tint * light, MinPixels = -1.2f };
            }
        }

        private static float LightAt(Vector3 point, IReadOnlyList<SupportLight> lights)
        {
            float sum = 0f;
            for (int i = 0; i < lights.Count; i++)
            {
                SupportLight light = lights[i];
                if (!light.IsUsed) continue;
                float d2 = (point - light.Position).sqrMagnitude, r2 = light.Range * light.Range;
                if (d2 >= r2) continue;
                float window = 1f - d2 / r2;
                sum += light.Shown * window * window / (d2 + 1f);
            }

            return sum;
        }

        /// <summary>Şu an ışık veren her şey: haleler (erim 0) ve gerçek ışıklar (erim = menzil); oyuncunun dolgusu hariç (testler).</summary>
        public void CollectGlow(List<(Vector3 Position, float Reach)> output)
        {
            if (!isShown) return;
            for (int i = 0; i < haloCount; i++) if (halos[i].MinPixels > 0f) output.Add((halos[i].Position, 0f));
            foreach (SupportLight light in doorLights) if (light.Shown > 0f) output.Add((light.Position, light.Range));
            foreach (SupportLight light in smallLights) if (light.Shown > 0f) output.Add((light.Position, light.Range));
        }

        private SupportLight Find(int key)
        {
            foreach (SupportLight light in smallLights) if (light.Key == key) return light;
            return null;
        }

        private SupportLight FindFree()
        {
            foreach (SupportLight light in smallLights) if (!light.IsUsed) return light;
            return null;
        }

        private void TurnOff()
        {
            haloCount = 0;
            mustSelect = true;
            if (LightCount == 0 && !fill.IsUsed) return;

            foreach (SupportLight light in doorLights) if (light.IsUsed) light.End();
            foreach (SupportLight light in smallLights) if (light.IsUsed) light.End();
            if (fill.IsUsed) fill.End();
            ShadowedCount = LightCount = wantedShadows = 0;
        }

        public void Destroy()
        {
            buffer?.Dispose();
            if (root != null) Object.Destroy(root);
            Object.Destroy(quad);
            if (haloMaterial != null) Object.Destroy(haloMaterial);
            if (litTube != null) Object.Destroy(litTube);
            if (halfTube != null) Object.Destroy(halfTube);
            if (darkTube != null) Object.Destroy(darkTube);
        }
    }
}
