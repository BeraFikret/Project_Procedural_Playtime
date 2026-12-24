using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Noclip (serbest uçuş): duvardan geçer, kapanınca çarpışma ve yerçekimi döner; B görünürlük modu;
    /// 3000 m'lik şaftta 300 m/sn uçuşta obje sayısı ve kare bütçesi; dipteki rampanın collider'ı.
    /// </summary>
    public sealed class NoclipTests : StructureTestBase
    {
        private const float BudgetMs = 2f; // StructureTestBase.CreateStreamer'daki bütçe.

        private NoclipController noclip;
        private MovementStub movement;

        private void CreateNoclip(float farRange = 0f)
        {
            CreateStreamer(true, 3f, farRange);
            movement = targetObject.AddComponent<MovementStub>();
            noclip = targetObject.AddComponent<NoclipController>();
            noclip.Configure(targetObject.transform, movement, streamer);
        }

        private void Place(Vector3 position)
        {
            targetObject.transform.position = position;
            body.position = position;
        }

        [UnityTest]
        public IEnumerator Noclip_DuvardanGecer_KapanincaCarpismaVeYercekimiDoner()
        {
            CreateNoclip();
            yield return WaitUntilIdle();
            for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
            Vector3 start = body.position;

            // Spawn odasının kapısız bir duvarı (ışın kapıya değil, duvara çarpar).
            Vector3 direction = Vector3.zero;
            float wall = 0f;
            foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                if (!Physics.Raycast(start, d, out RaycastHit hit, 30f) || streamer.TryGetDoor(hit.collider, out _)) continue;
                direction = d;
                wall = hit.distance;
                break;
            }

            Assert.AreNotEqual(Vector3.zero, direction, "spawn odasında duvar bulunamadı");

            noclip.SetActive(true);
            Assert.IsTrue(noclip.IsActive);
            Assert.IsFalse(movement.enabled, "hareket bileşeni kapanır");
            Assert.IsTrue(streamer.IsNoclip);
            Assert.IsTrue(body.isKinematic);
            Assert.IsFalse(body.detectCollisions);

            // Giriş yokken süzülür: yerçekimi yok.
            noclip.SetSimulatedInput(Vector3.zero);
            for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(start.y, body.position.y, 0.01f, "noclip'te düşmez");

            // Duvara doğru bakıp uçar; duvarın 2 m ötesine geçer.
            targetObject.transform.rotation = Quaternion.LookRotation(direction);
            noclip.SetBaseSpeed(5f);
            noclip.SetSimulatedInput(Vector3.forward);
            int steps = 0;
            while (Vector3.Dot(body.position - start, direction) < wall + 2f)
            {
                yield return new WaitForFixedUpdate();
                Assert.Less(++steps, 500, $"duvardan geçemedi: {body.position}");
            }

            // Düşme güvenliği de kapalı: eşiğin altında spawn'a dönülmez.
            Vector3 beyond = body.position;
            Place(new Vector3(beyond.x, (float)WorldSettings.Default.FallResetY - 10f, beyond.z));
            noclip.SetSimulatedInput(Vector3.zero);
            yield return null;
            yield return null;
            Assert.Less(body.position.y, (float)WorldSettings.Default.FallResetY, "noclip'te düşme güvenliği kapalı");

            // Odaya, zeminin 2 m üstüne geri dönüp kapatır: hız sıfırdır, düşer ve zemine oturur.
            Place(start + Vector3.up * 2f);
            yield return new WaitForFixedUpdate();
            noclip.SetActive(false);
            Assert.IsFalse(streamer.IsNoclip);
            Assert.IsTrue(movement.enabled, "hareket bileşeni geri açılır");
            Assert.IsFalse(body.isKinematic);
            Assert.IsTrue(body.detectCollisions);
            Assert.AreEqual(Vector3.zero, body.linearVelocity);
            for (int i = 0; i < 90; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(start.y, body.position.y, 0.05f, "yerçekimiyle zemine iner, zeminden geçmez");

            // Duvar yine durdurur.
            for (int i = 0; i < 150; i++)
            {
                Vector3 push = direction * 5f;
                body.linearVelocity = new Vector3(push.x, body.linearVelocity.y, push.z);
                yield return new WaitForFixedUpdate();
            }

            Assert.Less(Vector3.Dot(body.position - start, direction), wall, "kapanınca duvardan geçilmez");
        }

        [UnityTest]
        public IEnumerator BModu_PortalSuzgeciniAtlar_KapanincaNormalGorunurluk()
        {
            CreateNoclip();
            yield return WaitUntilIdle();
            var normal = new HashSet<ulong>(RenderedIds());
            Assert.Greater(normal.Count, 0);

            // Açılışta portal süzgeci atlanır: yükleme kutusundaki bütün hücreler.
            noclip.SetActive(true);
            Assert.IsTrue(streamer.ShowAllCells);
            yield return WaitUntilIdle();
            var all = new HashSet<ulong>(RenderedIds());
            Assert.IsTrue(all.IsSupersetOf(normal));
            Assert.Greater(all.Count, normal.Count, "kapalı kapıların ardındaki hücreler de görünür");

            // B: noclip'te normal görünürlüğe döner, yeniden B: hepsi.
            streamer.ShowAllCells = false;
            yield return WaitUntilIdle();
            CollectionAssert.AreEquivalent(normal, RenderedIds());
            streamer.ShowAllCells = true;
            yield return WaitUntilIdle();
            CollectionAssert.AreEquivalent(all, RenderedIds());

            noclip.SetActive(false);
            Assert.IsFalse(streamer.ShowAllCells, "noclip kapanınca B modu da kapanır");
            yield return WaitUntilIdle();
            CollectionAssert.AreEquivalent(normal, RenderedIds());

            // Noclip kapalıyken B modu açılmaz.
            streamer.ShowAllCells = true;
            Assert.IsFalse(streamer.ShowAllCells);
        }

        private List<ulong> RenderedIds()
        {
            var ids = new List<ulong>();
            var cells = new List<StructureCell>();
            // Spawn'ın yükleme kutusunu (±256 m) rahatça kapsar.
            streamer.Source.Query(Seed, new Aabb(new Vec3(-700, -WorldSettings.Default.MaxWorldDepthMeters - 10, -700),
                new Vec3(700, 100, 700)), cells);
            foreach (StructureCell cell in cells)
            {
                if (streamer.GetTier(cell.Id) == CellTier.Rendered) ids.Add(cell.Id);
            }

            Assert.AreEqual(streamer.RenderedCellCount, ids.Count, "görünen hücrelerin hepsi bu kutuda");
            return ids;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator N_SiradakiDolguTipininEnYakinSaftinaIsinlar()
        {
            CreateNoclip();
            yield return WaitUntilIdle();
            Assert.IsFalse(noclip.JumpToNextLayout(out _), "noclip kapalıyken N çalışmaz");

            noclip.SetActive(true);
            var seen = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                Core.Interiors.InteriorLayout before = streamer.TargetSite.Interior.Layout;
                Assert.IsTrue(noclip.JumpToNextLayout(out Site reached), $"{before}: sıradaki dolgu bulunamadı");
                Assert.AreNotEqual(before, reached.Interior.Layout);
                yield return null;
                yield return WaitUntilIdle();
                Assert.AreEqual(reached.Coord, streamer.TargetSite.Coord, "hedefin sitesi");
                Assert.IsNotNull(streamer.TargetCell, "şaftın içinde");
                seen.Add($"{reached.Interior.Layout} {reached}");
            }

            TestContext.WriteLine("N ile: " + string.Join("; ", seen));
            CollectionAssert.AllItemsAreUnique(seen);
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator DerinSaftta300MsUcus_ObjeSinirli_KareButcesiKorunur_DiptekiRampaSaglam(
            [Values(0f, ChunkStreamer3D.DefaultFarRangeMeters)] float farRange)
        {
            CreateNoclip(farRange);
            Vec3 bottom = DeepestLanding(out Site site);
            StructureCell shaft = site.ShaftCell;
            var top = new Vector3((float)bottom.X, (float)shaft.Bounds.Max.Y - 3f, (float)bottom.Z);
            var low = new Vector3((float)bottom.X, (float)bottom.Y + 5f, (float)bottom.Z);
            float depth = top.y - low.y;
            Assert.Greater(depth, WorldSettings.Default.MaxWorldDepthMeters - 100, $"{site}");

            noclip.SetActive(true);
            noclip.SetBaseSpeed(NoclipController.MaxBaseSpeed);
            Place(top); // Kinematik gövde: TeleportTarget hız yazardı; akış yeni chunk'ı kendisi fark eder.
            yield return null;
            yield return WaitUntilIdle();

            // İki iniş ve bir çıkış: ikinci inişte havuz ısınmıştır, obje sayısı ilk inişin en çoğunu aşmaz.
            var first = new FlightStats();
            yield return Fly(low, -1f, first);
            var climb = new FlightStats();
            yield return Fly(top, 1f, climb);
            long created = streamer.ViewsCreated;
            var second = new FlightStats();
            yield return Fly(low, -1f, second);

            TestContext.WriteLine($"{site}: uzak halka {farRange} m, {depth:F0} m, 300 m/sn. İlk iniş: {first}. Çıkış: {climb}. İkinci iniş: {second}. " +
                                  $"Yaratılan görünüm {streamer.ViewsCreated}, kapı {streamer.DoorsCreated}; testin en uzun Refresh'i " +
                                  $"{streamer.MaxRefreshMs:F2} ms (ışınlanma dahil), " +
                                  $"arka planda üretilen site {streamer.Source.PrefetchedCount}, ana iş parçacığında " +
                                  $"{streamer.Source.GeneratedNowCount}");
            Assert.Greater(first.WorkFrames, 50, "uçuşta akış çalışmadı");
            // Isınma = ilk iniş + çıkış (uzak halkada çıkışta kurulum sırası farklıdır, havuz orada da büyüyebilir).
            // Chunk görünümleri (mesh + collider) havuzu ikinci inişte hiç büyümez. Kapıların menzili kare
            // zamanlamasına göre bir kapı fazla ya da eksik yakalanabilir: kapı havuzuna iki kapılık pay.
            Assert.AreEqual(created, streamer.ViewsCreated, "ısınan havuz yeni görünüm yaratmaz");
            Assert.LessOrEqual(second.MaxMeshes, first.MaxMeshes, "mesh sayısı uçuşla büyümez");
            int warmObjects = Math.Max(first.MaxObjects, climb.MaxObjects);
            Assert.LessOrEqual(second.MaxObjects, warmObjects + 2 * DoorView.GameObjectsPerView, "obje sayısı uçuşla büyümez");

            // Bütçe: kurma/sökme döngüsü bütçe dolunca durur; en çok bir adım taşabilir. İş yapılan karelerin
            // %95'i bütçenin yarım ms fazlasını geçmez.
            Assert.Greater(second.WorkFrames, 0);
            Assert.LessOrEqual(second.OverBudget, second.WorkFrames / 20, $"bütçeyi aşan kare çok: {second}");

            // Dipte: noclip'i kapatıp platforma düşer, rampa collider'ı boyunca zemin vardır.
            yield return WaitUntilIdle();
            noclip.SetActive(false);
            for (int i = 0; i < 120; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual((float)bottom.Y + 1f, body.position.y, 0.05f, $"{site}: en alt platformda durur");

            int landings = 0;
            foreach (RampSegment segment in site.Shaft.Segments) if (segment.IsLanding) landings++;
            List<Vector3> path = RampPath(site.Shaft, Math.Max(0, landings - 3), landings - 1);
            int checkedPoints = 0;
            foreach (Vector3 point in path)
            {
                if (Vector3.Distance(point, body.position) > 3f * WorldSettings.Default.ChunkWorldSizeMeters) continue;
                Assert.IsTrue(Physics.Raycast(point + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f, LayerMask.GetMask("Ground")),
                    $"rampada zemin yok: {point}");
                Assert.AreEqual(point.y, hit.point.y, 0.1f, $"rampa yüzeyi: {point}");
                checkedPoints++;
            }

            Assert.Greater(checkedPoints, 4);
            TestContext.WriteLine($"Dipte ({bottom.Y:F1} m) {checkedPoints} rampa noktası sağlam");
        }

        // Hedefe dikey uçar; her karede obje, mesh ve bütçe ölçülür.
        private IEnumerator Fly(Vector3 goal, float vertical, FlightStats stats)
        {
            noclip.SetSimulatedInput(new Vector3(0f, vertical, 0f));
            // Batchmode'da kareler çok kısadır: sınır kare sayısı değil, oyun süresidir (beklenenin üç katı).
            float limit = Time.time + Mathf.Abs(goal.y - body.position.y) / noclip.BaseSpeed * 3f + 10f;
            while ((goal.y - body.position.y) * vertical > 0f)
            {
                yield return null;
                stats.Frames++;
                if (streamer.LastBuildMs > 0f) stats.WorkFrames++;
                stats.MaxObjects = Math.Max(stats.MaxObjects, streamer.GameObjectCount);
                stats.MaxMeshes = Math.Max(stats.MaxMeshes, streamer.CountMeshes(false));
                stats.MaxBuildMs = Math.Max(stats.MaxBuildMs, streamer.LastBuildMs);
                stats.MaxRefreshMs = Math.Max(stats.MaxRefreshMs, streamer.LastRefreshMs);
                if (streamer.LastBuildMs > BudgetMs + 0.5f) stats.OverBudget++;
                Assert.Less(Time.time, limit, $"uçuş bitmiyor: {body.position}");
            }

            noclip.SetSimulatedInput(Vector3.zero);
            Place(goal);
            yield return null;
        }

        private sealed class FlightStats
        {
            public int Frames;
            public int WorkFrames;
            public int MaxObjects;
            public int MaxMeshes;
            public float MaxBuildMs;
            public float MaxRefreshMs;
            public int OverBudget;

            public override string ToString() =>
                $"{Frames} kare ({WorkFrames} işli), en çok {MaxObjects} GameObject, {MaxMeshes} mesh, en uzun kare {MaxBuildMs:F2} ms, en uzun Refresh {MaxRefreshMs:F2} ms, " +
                $"bütçeyi aşan {OverBudget} kare";
        }
    }
}
