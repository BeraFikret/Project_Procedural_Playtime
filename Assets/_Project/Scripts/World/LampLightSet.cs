using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünen lambaların havuzlu ışıkları (DESIGN.md bölüm 21): en yakın 16 lamba gölgeli (25 m), 45 m'ye kadar gölgesiz,
    /// ötesinde yalnızca parlayan tüp. Geçişler yumuşaktır; sınırda gidip gelmesin diye yanan lambaya pay verilir. Seçim
    /// yalnızca kitin örnek listesi yenilenince yapılır; dururken bellek ayrılmaz.
    /// </summary>
    internal sealed class LampLightSet
    {
        public const int MaxShadowed = 16;

        private const int MaxLights = 48;
        private const int PoolSize = 64;
        private const float ShadowRange = 25f, LightRange = 45f, Hysteresis = 1.5f;
        private const float FadeSeconds = 0.4f;

        // Işık açmak pahalıdır; kalabalık yerde birkaç kareye yayılır (en yakından başlar).
        private const int StartsPerFrame = 2;

        // Başka katta ya da hücredeki lamba, aynı uzaklıktakinden sonra gelir (yürüyüşte daha uzaktır).
        private const float VerticalWeight = 1.6f, OtherCell = 3f;

        private readonly KitViewSet kit;
        private readonly GameObject root;
        private readonly LampLight[] pool = new LampLight[PoolSize];
        private readonly List<LampSource> sources = new List<LampSource>(256);
        private readonly List<(float Rank, float Distance, int Index)> order = new List<(float, float, int)>(256);
        private readonly Comparison<(float Rank, float Distance, int Index)> byRank = (a, b) => a.Rank.CompareTo(b.Rank);
        private int seenVersion = -1;
        private bool isWaiting;

        public LampLightSet(Transform parent, KitViewSet kit)
        {
            this.kit = kit;
            root = new GameObject("LampLights");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < PoolSize; i++) pool[i] = new LampLight(root.transform);
        }

        private int shadowLimit = MaxShadowed;

        /// <summary>Gölge haritası sınırı: taşıyıcı ayak görünürken bir kısmı onundur (toplam 16).</summary>
        public int ShadowLimit
        {
            get => shadowLimit;
            set
            {
                if (shadowLimit == value) return;

                shadowLimit = value;
                isWaiting = true;
            }
        }

        public int ShadowedCount { get; private set; }
        public int UnshadowedCount { get; private set; }
        public float LastTickMs { get; private set; }

        public void Tick(Vector3 target, ulong targetCell, bool isOn, float deltaTime, float time)
        {
            long start = Stopwatch.GetTimestamp();
            if (seenVersion != kit.LampVersion || isWaiting)
            {
                seenVersion = kit.LampVersion;
                Select(target, targetCell, isOn);
            }

            Fade(deltaTime / FadeSeconds, time);
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private void Select(Vector3 target, ulong targetCell, bool isOn)
        {
            isWaiting = false;
            sources.Clear();
            order.Clear();
            if (isOn) kit.CollectSources(sources, target, LightRange + Hysteresis);
            for (int i = 0; i < sources.Count; i++)
            {
                LampSource s = sources[i];
                Vector3 d = s.Position - target;
                d.y *= VerticalWeight;
                float distance = d.magnitude;
                LampLight current = Find(s.Id);
                bool isLit = current != null && current.IsWanted;
                if (distance > LightRange + (isLit ? Hysteresis : -Hysteresis)) continue;

                order.Add((distance + (s.CellId == targetCell ? 0f : OtherCell) - (isLit ? Hysteresis : 0f) - (isLit && current.WantsShadow ? Hysteresis : 0f), distance, i));
            }

            order.Sort(byRank);
            foreach (LampLight light in pool) light.IsWanted = false;
            int shadowed = 0, started = 0;
            for (int k = 0; k < order.Count && k < MaxLights; k++)
            {
                LampSource s = sources[order[k].Index];
                LampLight light = Find(s.Id);
                if (light == null)
                {
                    light = started < StartsPerFrame ? FindFree() : null;
                    if (light == null)
                    {
                        isWaiting = true;
                        continue;
                    }

                    started++;

                    light.Begin(s, kit.Palette, ChunkView3D.LayerOf(s.CellId));
                    light.WantsShadow = false;
                }

                light.IsWanted = true;
                light.WantsShadow = shadowed < shadowLimit && order[k].Distance <= ShadowRange + (light.WantsShadow ? Hysteresis : -Hysteresis);
                if (light.WantsShadow) shadowed++;
            }
        }

        private void Fade(float step, float time)
        {
            int shadowed = 0;
            for (int i = 0; i < pool.Length; i++) if (pool[i].IsUsed && pool[i].HasShadow) shadowed++;

            int lit = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                LampLight light = pool[i];
                if (!light.IsUsed) continue;

                // Yeni ışık gölgesiyle doğar (duvardan sızarak belirmez); boş gölge yoksa bekler, sayı 16'yı aşmaz.
                bool starts = light.Fade <= 0f;
                if (light.IsWanted && light.WantsShadow && (light.HasShadow || shadowed < shadowLimit))
                {
                    if (!light.HasShadow) shadowed++;
                    light.SetShadow(starts ? 1f : Mathf.Min(1f, light.Shadow + step));
                }
                else if (light.HasShadow && light.IsWanted)
                {
                    light.SetShadow(Mathf.Max(0f, light.Shadow - step));
                    if (!light.HasShadow) shadowed--;
                }

                light.Fade = Mathf.Clamp01(light.Fade + (light.IsWanted ? step : -step));
                if (light.Fade <= 0f && !light.IsWanted)
                {
                    if (light.HasShadow) shadowed--;
                    light.End();
                    continue;
                }

                lit++;
                light.Show(time);
            }

            ShadowedCount = shadowed;
            UnshadowedCount = lit - shadowed;
        }

        /// <summary>Şu an ışık veren lambaların hücreleri (testler için).</summary>
        public void CollectLitCells(List<ulong> output)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i].IsUsed) output.Add(pool[i].Source.CellId);
        }

        private LampLight Find(ulong id)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i].IsUsed && pool[i].Source.Id == id) return pool[i];
            return null;
        }

        private LampLight FindFree()
        {
            for (int i = 0; i < pool.Length; i++) if (!pool[i].IsUsed) return pool[i];
            return null;
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
