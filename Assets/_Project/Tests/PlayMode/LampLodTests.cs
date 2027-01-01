using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Uzun koridorda ışık kademeleri (DESIGN.md bölüm 21), gerçek sahnede: uzak uçtaki dilimlerin zemini yakındaki kadar
    /// aydınlık, yürürken ortalama parlaklık sıçramaz (titreme kapalı), yakın hücreler aynı ışık katmanında değil.
    /// Parlaklık testleri grafik ister (-nographics'te atlanır).
    /// </summary>
    public sealed class LampLodTests : SceneShotBase
    {
        private const float WalkSpeed = 5f;
        private const int ProbeSize = 32, WalkWidth = 320, WalkHeight = 180;
        private Texture2D pixels;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Galeri_UzakUcAydinlik_YururkenSicramaz()
        {
            yield return Check("galeri", info => info.Kind == FacilityPieceKind.Gallery, 110f, 2.2f);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator LojistikKanali_UzakUcAydinlik_YururkenSicramaz()
        {
            yield return Check("lojistik kanalı", info => info.Kind == FacilityPieceKind.Link, 90f, 1.6f);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator YakinHucreler_AyniKatmanda_Degil()
        {
            yield return LoadScene("IsikLOD");
            Find(_ => false, () => true, 1000);
            var cells = new List<StructureCell>();
            var random = new System.Random(3);
            int touching = 0, near = 0, views = 0, most = 0, opened = 0;
            // Çok kapılı koridorlar: bütün kapılar açılınca yan yana en çok hücre görünür.
            var hubs = new List<StructureCell>();
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces) foreach (StructureCell c in piece.Cells) if (c.Portals.Count >= 4 && c.Kind != CellKind.Shaft) hubs.Add(c);
            for (int i = 0; i < 40; i++)
            {
                StructureCell at = hubs[random.Next(hubs.Count)];
                PrismRoom r = at.Rooms[0];
                streamer.TeleportTarget(new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters + 1.6f, (float)r.CenterZMeters));
                for (int k = 0; k < 5 || (k < 5000 && (!streamer.IsIdle || !streamer.IsKitIdle)); k++) yield return null;
                foreach (CellPortal portal in at.Portals)
                {
                    if (streamer.TryGetDoor(portal.DoorId, out DoorView door) && door.State == DoorState.Closed && streamer.TryToggleDoor(door)) opened++;
                }

                for (int k = 0; k < 600; k++)
                {
                    yield return null;
                    streamer.GetRenderedCells(cells);
                    views++;
                    most = Mathf.Max(most, cells.Count);
                    for (int a = 0; a < cells.Count; a++)
                    {
                        for (int b = a + 1; b < cells.Count; b++)
                        {
                            if (streamer.LightLayerOf(cells[a].Id) != streamer.LightLayerOf(cells[b].Id)) continue;
                            float gap = Gap(cells[a], cells[b]);
                            if (gap < 0.5f) touching++;
                            if (gap < 12f) near++;
                        }
                    }
                }
            }

            TestContext.WriteLine($"{views} kare, {opened} kapı açıldı, en çok {most} görünen hücre; aynı katmanda bitişik {touching}, 12 m'den yakın {near}");
            Assert.That(opened, Is.GreaterThan(20));
            Assert.That(touching, Is.Zero, "bitişik iki hücre aynı ışık katmanında");
            Assert.That(near, Is.Zero, "12 m'den yakın iki hücre aynı ışık katmanında");
        }

        private static float Gap(StructureCell a, StructureCell b)
        {
            float x = Mathf.Max(0f, (float)Math.Max(a.Bounds.Min.X - b.Bounds.Max.X, b.Bounds.Min.X - a.Bounds.Max.X));
            float y = Mathf.Max(0f, (float)Math.Max(a.Bounds.Min.Y - b.Bounds.Max.Y, b.Bounds.Min.Y - a.Bounds.Max.Y));
            float z = Mathf.Max(0f, (float)Math.Max(a.Bounds.Min.Z - b.Bounds.Max.Z, b.Bounds.Min.Z - a.Bounds.Max.Z));
            return new Vector3(x, y, z).magnitude;
        }

        private IEnumerator Check(string name, Predicate<FacilityPieceInfo> match, float atLeast, float eye)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Grafik yok (-nographics).");
            yield return LoadScene("IsikLOD");
            StructureCell cell = LongCell(match, atLeast);
            PrismRoom r = cell.Rooms[0];
            bool isX = r.HalfWidth >= r.HalfDepth;
            Vector3 along = isX ? Vector3.right : Vector3.forward;
            float half = (isX ? r.HalfWidth : r.HalfDepth) / 16f;
            var middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters);
            Vector3 start = middle - along * (half - 2f), end = middle + along * (half - 2f);
            streamer.IsFlickerOn = false;
            pixels = new Texture2D(WalkWidth, WalkHeight, TextureFormat.RGBAFloat, false, true);
            int captured = Time.captureFramerate;
            try
            {
                // Zemin: oyuncu bir uçtayken her dilim; aynı yerler oyuncu yakınken.
                yield return LookFrom(start + Vector3.up * eye, end);
                Assert.IsTrue(streamer.TryGetKitPlan(cell.Id, out KitPlan plan), "kit planı yok");
                var probes = new List<Vector3>();
                for (float s = 4f; s < 2f * half - 4f; s += 8f)
                {
                    Vector3 at = middle + along * (s - half);
                    foreach (KitLamp lamp in plan.Lamps)
                    {
                        if (!lamp.IsGlowing || Mathf.Abs(Vector3.Dot(ToVector(lamp.Position) - at, along)) > 2f) continue;
                        probes.Add(at);
                        break;
                    }
                }

                var far = new List<float>();
                foreach (Vector3 p in probes) far.Add(Probe(p));
                float lowest = float.MaxValue, highest = 0f, farthest = 0f;
                var ratios = new System.Text.StringBuilder();
                for (int i = 0; i < probes.Count; i++)
                {
                    yield return LookFrom(probes[i] + Vector3.up * eye + along * (i < probes.Count / 2 ? 6f : -6f), end + Vector3.up * eye);
                    float near = Probe(probes[i]), ratio = far[i] / near, distance = Vector3.Distance(probes[i], start);
                    ratios.Append($" {distance:F0}m:{ratio:F2}({near:F2})");
                    lowest = Mathf.Min(lowest, ratio);
                    highest = Mathf.Max(highest, ratio);
                    farthest = Mathf.Max(farthest, distance);
                }

                TestContext.WriteLine($"{name}: {2f * half:F0} m, {probes.Count} yanan dilim; zemin uzaktan/yakından{ratios}");

                // Yürüyüş: bir uçtan öbürüne, sabit 60 kare/sn.
                yield return LookFrom(start + Vector3.up * eye, end + Vector3.up * eye);
                Time.captureFramerate = 60;
                float last = 0f, worst = 0f, worstAt = 0f, lightWorst = 0f, lightAt = 0f;
                var jumps = new List<(float Jump, float At)>();
                int mostLights = 0, mostUnits = 0;
                for (float s = 0f; s < 2f * half - 10f; s += WalkSpeed / 60f)
                {
                    Vector3 at = start + along * s + Vector3.up * eye;
                    player.transform.position = at;
                    yield return null;

                    // Kamera yerindeyken yalnızca ışık ve kit değişimi; sonra kamera da ilerler.
                    float still = last > 0f ? Mathf.Abs(Mean(WalkWidth, WalkHeight) - last) / last : 0f;
                    if (still > lightWorst) (lightWorst, lightAt) = (still, s);
                    shot.transform.SetPositionAndRotation(at, Quaternion.LookRotation(along));
                    float mean = Mean(WalkWidth, WalkHeight);
                    float jump = last > 0f ? Mathf.Abs(mean - last) / last : 0f;
                    if (jump > worst) (worst, worstAt) = (jump, s);
                    jumps.Add((jump, s));
                    last = mean;
                    mostLights = Mathf.Max(mostLights, streamer.LampLightCount + streamer.SupportLightCount);
                    mostUnits = Mathf.Max(mostUnits, streamer.ShadowAtlasUnits);
                }

                TestContext.WriteLine($"{name}: kare arası en büyük parlaklık farkı %{100f * worst:F2} ({worstAt:F0}. m), kamera dururken yalnızca ışıktan %{100f * lightWorst:F2} ({lightAt:F0}. m); en çok {mostLights} ışık, {mostUnits}/64 atlas birimi");
                jumps.Sort((a, b) => b.Jump.CompareTo(a.Jump));
                for (int i = 0; i < 8; i++) TestContext.WriteLine($"  %{100f * jumps[i].Jump:F2} @ {jumps[i].At:F2} m");
                // Bütün ışıklar sönükten yerine kaç saniyede oturur (kapı açılınca da aynı yol işler)?
                float full = TotalIntensity();
                streamer.IsLampLit = false;
                yield return null;
                yield return null;
                float off = TotalIntensity();
                streamer.IsLampLit = true;
                int lightFrames = 0;
                do
                {
                    yield return null;
                    lightFrames++;
                } while (TotalIntensity() < 0.99f * full && lightFrames < 120);

                TestContext.WriteLine($"{name}: ışıklar {lightFrames} karede ({lightFrames / 60f:F2} sn, 60 kare/sn) tamam (toplam güç {off:F0} -> {full:F0})");
                Assert.That(off, Is.LessThan(0.1f * full), "ışıklar sönmedi (deney boş)");
                Assert.That(lightFrames / 60f, Is.LessThanOrEqualTo(0.2f), "ışıklar 0.2 sn'de tamamlanmadı");
                Assert.That(farthest, Is.GreaterThan(atLeast - 20f), "uzak uçta yanan dilim yok");
                Assert.That(lowest, Is.GreaterThan(0.75f), "uzaktaki dilimin zemini karanlık");
                Assert.That(highest, Is.LessThan(1.35f), "uzaktaki dilimin zemini fazla parlak");
                // Ham fark kameranın yürüyüşünü de taşır (kirişin ya da tüpün kadrajdan çıkması); sınır ışık ve kitin payınadır.
                Assert.That(lightWorst, Is.LessThanOrEqualTo(0.02f), "yürürken ışık sıçradı");
                Assert.That(worst, Is.LessThanOrEqualTo(0.05f), "yürürken görüntü sıçradı");
                Assert.That(mostLights, Is.LessThanOrEqualTo(200));
                Assert.That(mostUnits, Is.LessThanOrEqualTo(64));
            }
            finally
            {
                Time.captureFramerate = captured;
                streamer.IsFlickerOn = true;
                UnityEngine.Object.Destroy(pixels);
            }
        }

        private static float TotalIntensity()
        {
            float sum = 0f;
            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (light.enabled && light.type != LightType.Directional) sum += light.intensity;
            }

            return sum;
        }

        // Zemindeki 3 m'lik karenin ortalama parlaklığı (LINEAR), 2 m yukarıdan dik bakışla.
        private float Probe(Vector3 floor)
        {
            float angle = shot.fieldOfView;
            shot.transform.SetPositionAndRotation(floor + Vector3.up * 2f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            shot.fieldOfView = 74f;
            float mean = Mean(ProbeSize, ProbeSize);
            shot.fieldOfView = angle;
            return mean;
        }

        private float Mean(int width, int height)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            shot.targetTexture = target;
            shot.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            shot.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            var data = pixels.GetRawTextureData<Vector4>();
            double sum = 0.0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector4 c = data[y * pixels.width + x];
                    sum += 0.2126 * c.x + 0.7152 * c.y + 0.0722 * c.z;
                }
            }

            return (float)(sum / (width * height));
        }
    }
}
