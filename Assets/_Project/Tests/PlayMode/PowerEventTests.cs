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
                    Assert.Greater(beam, 0f, "fener tamamen söndü");
                    wasDark |= sum == 0f;
                    hadFlicker |= sum > 0f && sum < 30f;
                    if (changed) changes.Add(time);
                }

                Assert.IsTrue(wasDark && hadFlicker, "olay görünmedi");
                for (int i = 3; i < changes.Count; i++) Assert.Greater(changes[i] - changes[i - 3], 1f, $"seed {seed}: saniyede 3'ten çok değişim");
            }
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
