using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Elektrik olayı (DESIGN.md bölüm 22): nerede başlar, lambaları nasıl geri verir, azaltılmış titreme.</summary>
    public sealed class PowerEventTests : SceneShotBase
    {
        private PowerEvent power;

        [TearDown]
        public void RestoreFlicker()
        {
            LampFlicker.IsOn = true;
            LampFlicker.IsReduced = false;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Olay_YalnizcaKendiAlanlarindaBaslar()
        {
            yield return Begin();
            int started = 0, ended = 0;
            power.Started += () => started++;
            power.Ended += () => ended++;
            foreach (string area in new[] { FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik })
            {
                yield return GoTo(area);
                Assert.Less(power.SecondsToNext, 0f, area);
                for (int i = 0; i < 2000; i++) power.Advance(10f);
                Assert.IsFalse(power.IsRunning, $"{area}: olay başladı");
            }

            Assert.AreEqual(0, started);
            foreach ((string area, float least, float most) in new[] { (FacilityCatalog.EskiTesis, 120f, 300f), (FacilityCatalog.Gizli, 240f, 480f) })
            {
                yield return GoTo(area);
                float seconds = 0f, shown = power.SecondsToNext;
                while (!power.IsRunning && seconds < 1000f)
                {
                    power.Advance(1f);
                    seconds++;
                }

                TestContext.WriteLine($"{area}: {seconds:F0} sn sonra (F3: {shown:F0})");
                Assert.That(seconds, Is.InRange(Mathf.Min(least, 60f), most + 2f), area);
                power.End();
                while (power.IsRunning) yield return null;
            }

            Assert.AreEqual(2, started);
            Assert.AreEqual(2, ended);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Olay_Bitince_LambalarPlanliHalineDoner()
        {
            yield return Begin();
            LampFlicker.IsOn = false; // Planlı titreme ölçümü bozmasın.
            yield return GoTo(FacilityCatalog.Lojistik);
            float logistics = Sum();
            Assert.Greater(logistics, 0f);
            Assert.IsTrue(power.Begin(1f));
            while (power.IsRunning)
            {
                Assert.That(Sum(), Is.EqualTo(logistics).Within(0.02f * logistics), "Lojistik lambası etkilendi");
                yield return null;
            }

            yield return GoTo(FacilityCatalog.EskiTesis);
            float before = Sum(), least = float.MaxValue;
            Assert.Greater(before, 0f);
            Assert.IsTrue(power.Begin(1f));
            Assert.IsFalse(power.Begin(1f), "üst üste başladı");
            while (power.IsRunning)
            {
                yield return null;
                least = Mathf.Min(least, Sum());
            }

            for (int i = 0; i < 5; i++) yield return null;
            TestContext.WriteLine($"Eski Tesis: önce {before:F1}, en az {least:F1}, sonra {Sum():F1}; Lojistik {logistics:F1}");
            Assert.Less(least, 0.02f * before, "tam karanlık olmadı");
            Assert.That(Sum(), Is.EqualTo(before).Within(0.02f * before), "planlı hâline dönmedi");
        }

        [Test]
        public void TitremeyiAzalt_SaniyedeUcSiniriniTutar()
        {
            LampFlicker.IsReduced = true;
            var changes = new List<float>();
            for (uint seed = 1; seed <= 20; seed++)
            {
                var outage = new LampOutage();
                outage.SetAreas(new[] { "a" });
                outage.Begin(seed, 3.13f, 0.2f, 12f, 1.7f, 2f, 1f);
                changes.Clear();
                var last = new float[41];
                for (int i = 0; i < 41; i++) last[i] = -1f;
                bool wasDark = false, hadFlicker = false;
                for (float time = 1f; time < outage.EndTime + 3f; time += 1f / 120f)
                {
                    bool changed = false;
                    float sum = 0f;
                    for (int i = 0; i < 40; i++)
                    {
                        float level = outage.Level("a", i % 3 != 0, i / 41f, time);
                        changed |= last[i] >= 0f && level != last[i];
                        last[i] = level;
                        sum += level;
                    }

                    float beam = outage.FlashlightLevel(time);
                    changed |= last[40] >= 0f && beam != last[40];
                    last[40] = beam;
                    Assert.That(beam, Is.InRange(0f, 1f), "fener");
                    wasDark |= sum == 0f;
                    hadFlicker |= sum > 0f && sum < 30f;
                    if (changed) changes.Add(time);
                }

                Assert.IsTrue(wasDark && hadFlicker, "olay görünmedi");
                for (int i = 3; i < changes.Count; i++) Assert.Greater(changes[i] - changes[i - 3], 1f, $"seed {seed}: saniyede 3'ten çok değişim");
            }
        }

        // Patlamalar: 0.4-3 sn ara, 2-7 kesinti (0.03-0.15 sn, 0-0.5), bazen 0.5-1.5 sn 0.05; en az %55 yanar; ritim yok.
        [Test]
        public void Fener_OlaydaDuzensizKesilir_EnAzYuzde55Yanar()
        {
            int longOnes = 0;
            float least = 1f;
            for (uint seed = 1; seed <= 200; seed++)
            {
                float seconds = 10f + seed % 26;
                var outage = new LampOutage();
                outage.SetAreas(new[] { "a" });
                outage.Begin(seed * 7919u, 0f, 0f, seconds, 1f, 2f, 1f);
                int lit = 0, all = 0, cuts = 0;
                float last = 1f, since = 0f, gapFrom = 0f;
                var gaps = new List<float>();
                for (float time = 0f; time < seconds; time += 0.002f, all++)
                {
                    float level = outage.FlashlightLevel(time);
                    if (level >= 1f) lit++;
                    if (level == last) continue;

                    if (last < 1f)
                    {
                        cuts++;
                        float length = time - since;
                        if (last == FlashlightBursts.Dim && length > 0.2f) longOnes++;
                        else Assert.That(last, Is.InRange(0f, 0.5f), $"seed {seed}");
                        Assert.Less(length, 1.66f, $"seed {seed}: kesinti");
                        gapFrom = time;
                    }
                    else if (time - gapFrom > 0.35f) gaps.Add(time - gapFrom);

                    last = level;
                    since = time;
                }

                least = Mathf.Min(least, lit / (float)all);
                Assert.Greater(cuts, 4, $"seed {seed}: kesinti yok");
                Assert.That(lit / (float)all, Is.GreaterThanOrEqualTo(0.55f), $"seed {seed}: yanan pay");
                float mean = 0f, spread = 0f;
                foreach (float g in gaps) mean += g / gaps.Count;
                foreach (float g in gaps) spread += Mathf.Abs(g - mean) / gaps.Count;
                if (gaps.Count > 3) Assert.Greater(spread, 0.1f * mean, $"seed {seed}: aralıklar eşit (ritim)");
            }

            TestContext.WriteLine($"en az yanan pay {least:P0}, uzun sönüklük {longOnes}");
            Assert.Greater(longOnes, 0);
        }

        private IEnumerator Begin()
        {
            yield return LoadScene("Atmosfer");
            power = streamer.GetComponent<PowerEvent>();
            Assert.IsNotNull(power, "sahnede PowerEvent yok (Atmosfer Kur)");
            yield return null;
        }

        private IEnumerator GoTo(string area)
        {
            FindCorridor(FacilityPieceKind.SideCorridor, area, 1.6f, 0, out Vector3 eye, out Vector3 look, out _);
            yield return LookFrom(eye, look);
            Assert.IsTrue(streamer.TryGetKitState(out string id, out _) && id == area, $"{area} yerine {id}");
        }

        // Görünen lambaların toplam gücü; yalnızca oyuncunun alanındaki hücreler.
        private float Sum()
        {
            float sum = 0f;
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (light.enabled && light.name.StartsWith("LampLight") && (light.transform.position - player.transform.position).sqrMagnitude < 400f) sum += light.intensity;
            }

            return sum;
        }
    }
}
