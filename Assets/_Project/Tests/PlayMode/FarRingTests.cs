using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Uzak halka (LOD, sis bitene kadar): şaft boyunca delik yok, yakın ve uzak parça üst üste çizilmez,
    /// geçişte bir karelik boşluk olmaz, yalnızca portal görünürlüğündeki hücreler çizilir.
    /// </summary>
    public sealed class FarRingTests : StructureTestBase
    {
        private readonly List<ChunkView3D> farViews = new List<ChunkView3D>();

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator UzakHalka_SaftBoyuncaInerken_DelikCakismaBoslukYok()
        {
            CreateStreamer(false, 3f, ChunkStreamer3D.DefaultFarRangeMeters);
            Assert.IsTrue(streamer.HasFarRing);
            Site site = RootSite;
            StructureCell cell = site.ShaftCell;
            Vector3 top = ToVector(site.Shaft.GetLandingCenter(0)) + Vector3.up * Eye;
            streamer.TeleportTarget(top);
            yield return WaitUntilIdle();

            var wanted = new List<CellPart>();
            AssertAllCovered(cell, wanted, "başlangıçta");
            AssertFarViewsVisibleOnly();
            TestContext.WriteLine($"{site}: başlangıçta {wanted.Count} parça istenir; yakın {streamer.LoadedPartCount} " +
                                  $"(dolu {streamer.FilledPartCount}), uzak {streamer.FarLoadedPartCount} (dolu {streamer.FarFilledPartCount}), " +
                                  $"GameObject {streamer.GameObjectCount}, sis {streamer.FogStartMeters}-{streamer.FogEndMeters} m");

            // 400 m iniş, karede 0.5 m: her karede çakışma yok, önceki karede çizilen istenen parça hâlâ çizili.
            var before = new HashSet<CellPart>();
            var now = new HashSet<CellPart>();
            Covered(cell, wanted, before);
            float worst = 0f;
            int deferredMax = 0;
            for (int frame = 0; frame < 800; frame++)
            {
                targetObject.transform.position += Vector3.down * 0.5f;
                yield return null;

                float refreshMs = streamer.LastRefreshFrame == Time.frameCount ? streamer.LastRefreshMs : 0f;
                worst = Mathf.Max(worst, streamer.LastBuildMs + refreshMs);
                deferredMax = Mathf.Max(deferredMax, streamer.DeferredUnloadCount);
                Covered(cell, wanted, now);
                foreach (CellPart part in before)
                {
                    if (wanted.Contains(part) && !now.Contains(part))
                    {
                        Assert.Fail($"Kare {frame}: {part} bir önceki karede çiziliydi, şimdi boş (yakın/uzak geçişi)");
                    }
                }

                AssertNoOverlap(wanted, frame);
                (before, now) = (now, before);
            }

            yield return WaitUntilIdle();
            AssertAllCovered(cell, wanted, "inişten sonra");
            AssertFarViewsVisibleOnly();
            TestContext.WriteLine($"iniş: en kötü kare (kurma + plan) {worst:F2} ms, en çok {deferredMax} bekleyen yakın söküm; " +
                                  $"sonda yakın {streamer.LoadedPartCount}, uzak {streamer.FarLoadedPartCount} (dolu {streamer.FarFilledPartCount}), " +
                                  $"GameObject {streamer.GameObjectCount}");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator UzakHalka_KapaliKapininArkasiCizilmez()
        {
            CreateStreamer(false, 3f, ChunkStreamer3D.DefaultFarRangeMeters);
            yield return WaitUntilIdle();
            AssertFarViewsVisibleOnly();
            int behindDoors = streamer.PreparedCellCount;
            TestContext.WriteLine($"spawn: {streamer.RenderedCellCount} görünen hücre, {behindDoors} kapı arkası; uzak {streamer.FarLoadedPartCount} parça");
        }

        /// <summary>Ölçüm: kök şaftta 400 m iniş, uzak halka kapalı ve açık (önce/sonra tablosu için).</summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Olcum_SaftInisi([Values(0f, 512f)] float farRange)
        {
            CreateStreamer(false, 3f, farRange);
            Site site = RootSite;
            streamer.TeleportTarget(ToVector(site.Shaft.GetLandingCenter(0)) + Vector3.up * Eye);
            yield return WaitUntilIdle();

            var build = new List<float>();
            var refresh = new List<float>();
            int maxObjects = 0;
            for (int frame = 0; frame < 800; frame++)
            {
                targetObject.transform.position += Vector3.down * 0.5f;
                yield return null;
                build.Add(streamer.LastBuildMs);
                bool refreshed = streamer.LastRefreshFrame == Time.frameCount;
                refresh.Add(refreshed ? streamer.LastRefreshMs : 0f);
                if (refreshed && streamer.LastRefreshMs > 2f)
                {
                    TestContext.WriteLine($"kare {frame}: plan {streamer.LastRefreshMs:F1} ms = görünürlük {streamer.LastVisibilityMs:F1} + " +
                                          $"plan {streamer.LastPlanMs:F1} + yakın çevre {streamer.LastNeighborhoodMs:F1}; chunk {streamer.TargetChunk}");
                }
                maxObjects = Mathf.Max(maxObjects, streamer.GameObjectCount);
            }

            yield return WaitUntilIdle();
            var total = new List<float>();
            for (int i = 0; i < build.Count; i++) total.Add(build[i] + refresh[i]);
            TestContext.WriteLine($"uzak halka {farRange} m: GameObject {streamer.GameObjectCount} (en çok {maxObjects}), " +
                                  $"mesh {streamer.CountMeshes(true)} yakın + {streamer.FarFilledPartCount} uzak parça, collider {streamer.CountActiveColliders()}, " +
                                  $"çizilen üçgen {streamer.CountDrawnTriangles()}; kare (kurma+plan) en kötü {Max(total):F2} ms, " +
                                  $"%99 {Percentile(total, 0.99f):F2} ms, 2 ms'yi aşan {Over(total, 2f)} kare; plan en kötü {Max(refresh):F2} ms, kurma en kötü {Max(build):F2} ms; " +
                                  $"en uzun tek adım {streamer.LongestStepMs:F2} ms ({streamer.LongestStepKind})");
        }

        private static float Max(List<float> values)
        {
            float max = 0f;
            foreach (float v in values) max = Mathf.Max(max, v);
            return max;
        }

        private static float Percentile(List<float> values, float p)
        {
            var sorted = new List<float>(values);
            sorted.Sort();
            return sorted[Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1)];
        }

        private static int Over(List<float> values, float limit)
        {
            int count = 0;
            foreach (float v in values) if (v > limit) count++;
            return count;
        }

        // Hücrenin uzak yükleme kutusundaki parçaları (görünürse).
        private void Wanted(StructureCell cell, List<CellPart> result)
        {
            result.Clear();
            if (streamer.GetTier(cell.Id) != CellTier.Rendered) return;

            WorldSettings settings = WorldSettings.Default;
            int radius = Mathf.CeilToInt(streamer.FarRangeMeters / (float)settings.ChunkWorldSizeMeters);
            int vertical = Mathf.CeilToInt(streamer.FarRangeMeters / (float)settings.ChunkHeightMeters);
            Chunk3Coord center = streamer.TargetChunk;
            Chunk3Coord min = Chunk3Math.FromWorld(settings, cell.Bounds.Min.X, cell.Bounds.Min.Y, cell.Bounds.Min.Z);
            Chunk3Coord max = Chunk3Math.FromWorld(settings, cell.Bounds.Max.X, cell.Bounds.Max.Y, cell.Bounds.Max.Z);
            for (int y = Mathf.Max(min.Y, center.Y - vertical); y <= Mathf.Min(max.Y, center.Y + vertical); y++)
            {
                for (int z = Mathf.Max(min.Z, center.Z - radius); z <= Mathf.Min(max.Z, center.Z + radius); z++)
                {
                    for (int x = Mathf.Max(min.X, center.X - radius); x <= Mathf.Min(max.X, center.X + radius); x++)
                    {
                        result.Add(new CellPart(new Chunk3Coord(x, y, z), cell.Id));
                    }
                }
            }
        }

        private void Covered(StructureCell cell, List<CellPart> wanted, HashSet<CellPart> result)
        {
            Wanted(cell, wanted);
            result.Clear();
            foreach (CellPart part in wanted)
            {
                if (streamer.IsNearCovering(part) || streamer.IsFarShowing(part)) result.Add(part);
            }
        }

        private void AssertAllCovered(StructureCell cell, List<CellPart> wanted, string when)
        {
            Wanted(cell, wanted);
            Assert.Greater(wanted.Count, 0);
            int near = 0, farCount = 0;
            foreach (CellPart part in wanted)
            {
                bool isNear = streamer.IsNearCovering(part);
                bool isFar = streamer.IsFarShowing(part);
                Assert.IsTrue(isNear || isFar, $"{when}: {part} çizilmiyor (delik)");
                if (isNear) near++;
                else farCount++;
            }

            TestContext.WriteLine($"{when}: şaftın {wanted.Count} parçası çizili ({near} yakın, {farCount} uzak)");
        }

        // Aynı anahtarın yakın ve uzak görünümü birlikte çizilmez.
        private void AssertNoOverlap(List<CellPart> wanted, int frame)
        {
            foreach (CellPart part in wanted)
            {
                if (!streamer.TryGetFarView(part, out ChunkView3D farView) || !farView.IsShown) continue;
                // Yakın görünüm, mesh'i yüklenene kadar çizmez (IsShown olsa da renderer'ı kapalıdır).
                if (!streamer.TryGetPartView(part, out ChunkView3D nearView) || !nearView.IsShown || !streamer.IsNearCovering(part)) continue;

                Assert.Fail($"Kare {frame}: {part} hem yakın hem uzak çiziliyor");
            }
        }

        // Çizilen her uzak görünümün hücresi görünür (kapalı kapının arkası değil).
        private void AssertFarViewsVisibleOnly()
        {
            streamer.GetFarViews(farViews);
            int shown = 0;
            foreach (ChunkView3D view in farViews)
            {
                if (!view.IsShown) continue;

                shown++;
                Assert.AreEqual(CellTier.Rendered, streamer.GetTier(view.Part.CellId), $"{view.Part}: görünmeyen hücre uzakta çiziliyor");
            }

            TestContext.WriteLine($"{farViews.Count} uzak görünüm, {shown} çizili; hepsi görünen hücrelerin");
        }
    }
}
