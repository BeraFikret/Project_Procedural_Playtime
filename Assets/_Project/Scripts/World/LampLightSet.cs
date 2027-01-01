using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünen lambaların havuzlu ışıkları, uzaklığa göre kademeli (DESIGN.md bölüm 21): en yakın 8'i 1024, sonraki 24'ü
    /// 512 haritayla gölgeli (45 m), 70 m'ye kadar gölgesiz, 220 m'ye kadar ~8 m'lik dilim başına tek ışık. Tavandaki
    /// parlama (lamba ya da çift başına küçük ışık) da 220 m'ye kadar sürer, en yakın 40'ı.
    /// <para>
    /// Kademeler uzaklıkla karışır: payların toplamı hep 1'dir, aynı lamba iki kademede aynı biçim ve güçtedir. Bir
    /// kademeye sınırından çok lamba düşerse o kademe, sığmayan ilk lambanın uzaklığında biter. Süre yalnızca yeni görünen
    /// (kapı açılınca) ya da kaybolan lambada işler. Dururken bellek ayrılmaz.
    /// </para>
    /// </summary>
    internal sealed class LampLightSet
    {
        /// <summary>Gölge atlası (8192) 512'lik karelerle: 256 birim. 1024'lük harita 4, fenerin 2048'liği 16 birimdir.</summary>
        public const int AtlasUnits = 256, SharpUnits = 4;

        /// <summary>Havuzlar: toplam 160 ışık; ayağınkilerle birlikte 200'ü geçmez (URP sınırı 256).</summary>
        public const int MaxSharp = 8, MaxSoft = 24, MaxGlow = 40, MaxPlain = 88;
        public const float FarRange = 220f, SliceMeters = 8f;

        private const float ShadowRange = 45f, PlainRange = 70f;
        private const float Blend = 8f, FarBlend = 10f;

        // Kapı açılınca ışıklar 0.2 sn içinde tamam olsun: birkaç karede açılır, hızla belirir.
        private const float FadeSeconds = 0.1f;
        private const int StartsPerFrame = 16;

        // Başka kattaki lamba, aynı uzaklıktakinden sonra gelir (yürüyüşte daha uzaktır).
        private const float VerticalWeight = 1.6f;

        private readonly KitViewSet kit;
        private readonly CellLayers layers;
        private readonly GameObject root;
        private readonly Stack<LampLight>[] free = new Stack<LampLight>[3];
        private readonly List<LampLight> active = new List<LampLight>(MaxSharp + MaxSoft + MaxGlow + MaxPlain);
        private readonly Dictionary<ulong, LampLight> byKey = new Dictionary<ulong, LampLight>(512);
        private readonly List<LampSlice> slices = new List<LampSlice>(256);

        // Bu karenin lambaları: uzaklık ve dilime göre art arda.
        private ulong nearestFan;
        private bool[] first = new bool[256];
        private float[] distances = new float[512], sliceDistances = new float[256], sorted = new float[512];
        private int seenVersion = -1;
        private int started;
        private bool wasOn;

        public LampLightSet(Transform parent, KitViewSet kit, CellLayers layers)
        {
            this.kit = kit;
            this.layers = layers;
            root = new GameObject("LampLights");
            root.transform.SetParent(parent, false);
            Fill(LampLightKind.Shadowed, MaxSharp + MaxSoft);
            Fill(LampLightKind.Plain, MaxPlain);
            Fill(LampLightKind.Glow, MaxGlow);
        }

        private void Fill(LampLightKind kind, int count)
        {
            var pool = new Stack<LampLight>(count);
            for (int i = 0; i < count; i++) pool.Push(new LampLight(root.transform, kind));
            free[(int)kind] = pool;
        }

        /// <summary>Atlasta bu kümeye ayrılan birim; taşıyıcı ayak görünürken kalanı onundur.</summary>
        public int UnitLimit { get; set; } = AtlasUnits;

        /// <summary>Atlasta şu an tutulan birim.</summary>
        public int UsedUnits { get; private set; }

        public int ShadowedCount { get; private set; }

        /// <summary>Gölgesiz spotlar (uzak dilimler dahil) ve bütün ışıklar.</summary>
        public int UnshadowedCount { get; private set; }
        public int LightCount => active.Count;
        public float LastTickMs { get; private set; }

        public void Tick(Vector3 target, bool isOn, float deltaTime, float time)
        {
            long start = Stopwatch.GetTimestamp();
            if (seenVersion != kit.LampVersion || wasOn != isOn)
            {
                seenVersion = kit.LampVersion;
                wasOn = isOn;
                slices.Clear();
                if (isOn) kit.CollectSlices(slices, target, FarRange);
            }

            for (int i = 0; i < active.Count; i++) active[i].Target = 0f;
            started = 0;
            if (slices.Count > 0) Evaluate(target, time);
            Apply(isOn ? deltaTime / FadeSeconds : 1f, time);
            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private void Evaluate(Vector3 target, float time)
        {
            int lamps = Measure(target);
            SplitUnits(out int sharp, out int shadowed);
            float shadowEnd = Cut(lamps, shadowed, ShadowRange);
            float sharpEnd = Cut(lamps, sharp, ShadowRange);
            float shadowStart = Start(shadowEnd, Blend);

            // Oyuncunun koridoru (ve onunla aynı doğrultudaki uzun koridorlar) önce yer alır; kalanı ötekilerindir.
            float firstGlow = GlowCut(true, MaxGlow, out int used), otherGlow = GlowCut(false, MaxGlow - used, out _);
            float firstPlain = PlainCut(true, MaxPlain, shadowStart, out used), otherPlain = PlainCut(false, MaxPlain - used, shadowStart, out _);
            Ends = new Vector4(shadowEnd, firstPlain, otherPlain, firstGlow);

            int index = 0;
            for (int s = 0; s < slices.Count; s++)
            {
                LampSlice slice = slices[s];
                bool isSingle = slice.Members.Length == 1;
                float merged = 0f, glowEnd = first[s] ? firstGlow : otherGlow, plainEnd = first[s] ? firstPlain : otherPlain;
                float glowStart = Start(glowEnd, Blend), plainStart = Start(plainEnd, FarBlend);
                for (int m = 0; m < slice.Members.Length; m++)
                {
                    LampSource lamp = slice.Members[m];
                    float d = distances[index++];
                    float power = lamp.PowerAt(kit.Outage, kit.Palette.Areas[lamp.Tint], time);

                    // Tek lambalı dilimin uzak ışığı lambanın kendisidir; geçiş gerekmez.
                    float far = isSingle ? 0f : 1f - Share(d, PlainRange - Blend, PlainRange);
                    float shadow = Share(d, shadowStart, shadowEnd);

                    // Aynı anda en çok bir fan (en yakını) gölgelidir.
                    if (lamp.Kind == KitLampKind.Fan && lamp.Id != nearestFan) shadow = 0f;
                    merged += far * power;
                    Want(LampLightKind.Shadowed, lamp.Id, lamp, shadow, power, d < sharpEnd);
                    Want(LampLightKind.Plain, lamp.Id + 1UL, lamp, (1f - shadow) * (1f - far) * Share(d, plainStart, plainEnd), power, false);
                    if (lamp.Kind < KitLampKind.Projector) Want(LampLightKind.Glow, lamp.Id + 2UL, lamp, Share(d, glowStart, glowEnd), power, false);
                }

                // Hepsi o an kesik olan titreyen dilim de yerini korur (ışık söner, havuza dönmez).
                if (!isSingle && HasFar(slice, index)) Want(LampLightKind.Plain, slice.Merged.Id, slice.Merged, Share(sliceDistances[s], plainStart, plainEnd), merged, false);
            }
        }

        // index: dilimin son lambasından sonrası.
        private bool HasFar(LampSlice slice, int index)
        {
            for (int i = index - slice.Members.Length; i < index; i++) if (distances[i] > PlainRange - Blend) return true;
            return false;
        }

        private int Measure(Vector3 target)
        {
            int lamps = 0;
            float fan = float.PositiveInfinity;
            nearestFan = 0UL;
            if (sliceDistances.Length < slices.Count)
            {
                sliceDistances = new float[slices.Count * 2];
                first = new bool[slices.Count * 2];
            }

            for (int s = 0; s < slices.Count; s++)
            {
                first[s] = IsCorridorFirst && IsInLine(slices[s].Cell, target);
                LampSource[] members = slices[s].Members;
                if (distances.Length < lamps + members.Length)
                {
                    Array.Resize(ref distances, (lamps + members.Length) * 2);
                }

                for (int m = 0; m < members.Length; m++)
                {
                    float d = Distance(members[m].Position, target);
                    KitLampKind kind = members[m].Kind;
                    distances[lamps++] = d;
                    if (kind != KitLampKind.Fan || d >= fan) continue;

                    fan = d;
                    nearestFan = members[m].Id;
                }

                sliceDistances[s] = Distance(slices[s].Merged.Position, target);
            }

            return lamps;
        }

        private static float Distance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, y = (a.y - b.y) * VerticalWeight, z = a.z - b.z;
            return Mathf.Sqrt(x * x + y * y + z * z);
        }

        // Atlas payı: ayak yokken 8 + 24; ayağın payı arttıkça ikisi birlikte azalır.
        private void SplitUnits(out int sharp, out int shadowed)
        {
            const int Full = MaxSharp * SharpUnits + MaxSoft;
            int units = Mathf.Clamp(UnitLimit, 0, Full);
            sharp = units * MaxSharp / Full;
            shadowed = sharp + Mathf.Min(MaxSoft, units - sharp * SharpUnits);
        }

        // Kademenin sonu: range; oraya limit'ten çok lamba düşüyorsa sığmayan ilk lambanın uzaklığı.
        private float Cut(int count, int limit, float range)
        {
            int inside = 0;
            if (sorted.Length < count) sorted = new float[count * 2];
            for (int i = 0; i < count; i++) if (distances[i] < range) sorted[inside++] = distances[i];
            return End(inside, limit, range, out _);
        }

        private float End(int count, int limit, float range, out int used)
        {
            used = Mathf.Min(count, limit);
            return count <= limit ? range : limit <= 0 ? 0f : Mathf.Min(range, Nth(sorted, count, limit));
        }

        /// <summary>Koridor önceliği (testler kapatıp eski davranışı ölçer) ve son karenin sınırları: gölge, koridorun ve ötekilerin gölgesizi, koridorun parlaması.</summary>
        internal static bool IsCorridorFirst { get; set; } = true;
        internal Vector4 Ends { get; private set; }

        // Hedef hücrenin içinde ya da uzun hücrenin ekseni doğrultusunda mı?
        private const float LongMeters = 12f, LineMargin = 0.5f;

        private static bool IsInLine(Bounds cell, Vector3 target)
        {
            Vector3 min = cell.min, max = cell.max;
            bool x = target.x > min.x - LineMargin && target.x < max.x + LineMargin, z = target.z > min.z - LineMargin && target.z < max.z + LineMargin;
            if (target.y < min.y - LineMargin || target.y > max.y + LineMargin) return false;
            return x && z || z && cell.size.x >= LongMeters && cell.size.x > cell.size.z || x && cell.size.z >= LongMeters && cell.size.z > cell.size.x;
        }

        // Tavandaki parlama isteyen lambaların sınırı.
        private float GlowCut(bool isFirst, int limit, out int used)
        {
            int count = 0, index = 0;
            if (sorted.Length < distances.Length) sorted = new float[distances.Length];
            for (int s = 0; s < slices.Count; s++)
            {
                LampSource[] members = slices[s].Members;
                for (int m = 0; m < members.Length; m++)
                {
                    float d = distances[index++];
                    if (first[s] == isFirst && d < FarRange && members[m].Kind < KitLampKind.Projector) sorted[count++] = d;
                }
            }

            return End(count, limit, FarRange, out used);
        }

        // Gölgesiz spot isteyen her şey (lamba ya da dilim) için sınır.
        private float PlainCut(bool isFirst, int limit, float shadowStart, out int used)
        {
            int count = 0, index = 0;
            if (sorted.Length < distances.Length + slices.Count) sorted = new float[distances.Length + slices.Count];
            for (int s = 0; s < slices.Count; s++)
            {
                int members = slices[s].Members.Length;
                if (first[s] != isFirst)
                {
                    index += members;
                    continue;
                }

                bool isFar = false;
                for (int m = 0; m < members; m++)
                {
                    float d = distances[index++];
                    isFar |= d > PlainRange - Blend;
                    if (d > shadowStart && d < FarRange && (members == 1 || d < PlainRange)) sorted[count++] = d;
                }

                if (members > 1 && isFar) sorted[count++] = sliceDistances[s];
            }

            return End(count, limit, FarRange, out used);
        }

        // Dizinin n'inci küçüğü (diziyi karıştırır; Array.Sort gibi bellek ayırmaz).
        private static float Nth(float[] values, int count, int n)
        {
            int low = 0, high = count - 1;
            while (low < high)
            {
                float pivot = values[(low + high) / 2];
                int i = low, j = high;
                while (i <= j)
                {
                    while (values[i] < pivot) i++;
                    while (values[j] > pivot) j--;
                    if (i > j) break;
                    (values[i], values[j]) = (values[j], values[i]);
                    i++;
                    j--;
                }

                if (n <= j) high = j;
                else if (n >= i) low = i;
                else break;
            }

            return values[n];
        }

        private static float Start(float end, float blend) => end - Mathf.Min(blend, end * 0.5f);

        // start'a kadar 1, end'de 0, arası doğrusal.
        private static float Share(float d, float start, float end) => d <= start ? 1f : d >= end ? 0f : (end - d) / (end - start);

        private void Want(LampLightKind kind, ulong key, in LampSource source, float weight, float power, bool isSharp)
        {
            if (weight <= 0f) return;

            if (!byKey.TryGetValue(key, out LampLight light))
            {
                if (started >= StartsPerFrame || free[(int)kind].Count == 0 || (kind == LampLightKind.Shadowed && UsedUnits >= UnitLimit)) return;

                started++;
                light = free[(int)kind].Pop();
                light.Begin(key, source, kit.Palette);
                byKey.Add(key, light);
                active.Add(light);
                if (kind == LampLightKind.Shadowed) UsedUnits++;
            }

            light.Target = weight;
            light.Power = power;
            light.SetLayer(layers.Of(source.CellId));
            if (kind == LampLightKind.Shadowed && isSharp != light.IsSharp && (!isSharp || UsedUnits + SharpUnits - 1 <= UnitLimit))
            {
                light.IsSharp = isSharp;
                UsedUnits += isSharp ? SharpUnits - 1 : 1 - SharpUnits;
            }
        }

        private void Apply(float step, float time)
        {
            int shadowed = 0, plain = 0, units = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                LampLight light = active[i];
                light.Weight = Mathf.MoveTowards(light.Weight, light.Target, step);
                if (light.Weight <= 0f && light.Target <= 0f)
                {
                    light.End();
                    byKey.Remove(light.Key);
                    free[(int)light.Kind].Push(light);
                    active[i] = active[active.Count - 1];
                    active.RemoveAt(active.Count - 1);
                    continue;
                }

                if (light.Target <= 0f && light.Kind == LampLightKind.Shadowed) light.IsSharp = false;
                light.Show(time);
                if (light.Kind == LampLightKind.Shadowed)
                {
                    shadowed++;
                    units += light.IsSharp ? SharpUnits : 1;
                }
                else if (light.Kind == LampLightKind.Plain) plain++;
            }

            ShadowedCount = shadowed;
            UnshadowedCount = plain;
            UsedUnits = units;
        }

        /// <summary>Şu an ışık veren lambaların hücreleri (testler için).</summary>
        public void CollectLitCells(List<ulong> output)
        {
            for (int i = 0; i < active.Count; i++) output.Add(active[i].CellId);
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
