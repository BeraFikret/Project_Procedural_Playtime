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
    /// <summary>Site ağacında yürüyüş: trunk, iki çapta rampa, oda kapıları, uzun koridorda akış, düşme.</summary>
    public class SiteWalkTests : StructureTestBase
    {
        // Dikdörtgen koridorun uçları: batı (sahibin şaftı) ve doğu (komşunun şaftı).
        private const int TrunkWest = 3;
        private const int TrunkEast = 1;

        private static readonly WorldSettings Settings = WorldSettings.Default;

        // Kökün ilk bağlantısı (doğu): kökün sahibi olduğu trunk.
        private void RootTrunk(out SiteLink link, out StructureCell trunk, out Site neighbor)
        {
            Site root = RootSite;
            link = root.Links[0];
            Assert.AreEqual(SiteDirection.East, link.Direction);
            Assert.IsTrue(link.IsOwned);
            Assert.IsTrue(root.TryGetCell(link.TrunkId, out trunk));
            neighbor = streamer.Source.GetSite(Seed, SiteCoord.Root.Step(link.Direction));
        }

        // Kökün doğu trunk'ının parçaları, batıdan doğuya.
        private List<StructureCell> TrunkSegments()
        {
            SiteTrunks.GetJoints(Seed, Settings, SiteCoord.Root, true, out int first, out int last);
            var segments = new List<StructureCell>();
            for (int j = 0; j < SiteTrunks.SegmentCount(first, last); j++)
            {
                Assert.IsTrue(RootSite.TryGetCell(SiteTrunks.SegmentId(Seed, SiteCoord.Root, true, j), out StructureCell segment));
                segments.Add(segment);
            }

            return segments;
        }

        private static Vector3 OuterMiddle(StructureCell cell, int edge) => ToVector(cell.GetFootprint(0).OuterMiddle(edge));

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator KoktenTrunkBoyuncaKomsuSaftaYuru_RampadaInVeCik()
        {
            CreateStreamer(true);
            Time.timeScale = 8f;
            RootTrunk(out SiteLink link, out StructureCell trunk, out Site neighbor);
            Site root = RootSite;
            int rootEdge = root.Shape.DoorEdge(0);
            int rootLanding = LandingIndexOf(root.Shaft, rootEdge, link.Y / 16.0);
            streamer.TeleportTarget(ToVector(root.Shaft.GetLandingCenter(0)) + Vector3.up * Eye);
            yield return new WaitForFixedUpdate();

            // Kök şaftın üst platformundan trunk kapısının platformuna in.
            var ramp = new WalkStats();
            foreach (Vector3 point in RampPath(root.Shaft, 0, rootLanding)) yield return WalkTo(point, 7.5f, ramp);
            Assert.AreEqual(link.Y / 16f + 1f, body.position.y, 0.1f);
            int slot = SiteGenerator.SlotOnShaft(Seed, Settings, SiteCoord.Root, rootEdge, link.Y);
            yield return SetDoor(DoorAtSlot(root.ShaftCell, slot), true);

            // Trunk boyunca hızlı koş; parçalar önünden kurulur, hiç boşluğa basılmaz.
            List<StructureCell> segments = TrunkSegments();
            StructureCell lastSegment = segments[segments.Count - 1];
            Vector3 west = OuterMiddle(trunk, TrunkWest), east = OuterMiddle(lastSegment, TrunkEast);
            var corridor = new WalkStats();
            yield return WalkTo(west + Vector3.right * 2f, 7.5f, corridor);
            Assert.AreEqual(trunk.Id, streamer.TargetCell.Id);
            int maxObjects = 0, maxParts = 0;
            for (float x = west.x + 20f; x < east.x - 2f; x += 20f)
            {
                yield return WalkTo(new Vector3(Mathf.Min(x, east.x - 2f), 0f, west.z), 15f, corridor);
                maxObjects = Mathf.Max(maxObjects, streamer.GameObjectCount);
                maxParts = Mathf.Max(maxParts, streamer.FilledPartCount);
            }

            yield return WalkTo(east - Vector3.right * 2f, 7.5f, corridor);
            Assert.AreEqual(lastSegment.Id, streamer.TargetCell.Id);
            Assert.AreEqual(link.Y / 16f + 1f, body.position.y, 0.05f, "trunk düz");
            yield return SetDoor(DoorAt(lastSegment, TrunkEast), true);

            // Komşu şaftın aynı yükseklikteki platformuna gir, bir kat in ve geri çık.
            int neighborEdge = neighbor.Shape.DoorEdge(4);
            int landing = LandingIndexOf(neighbor.Shaft, neighborEdge, link.Y / 16.0);
            yield return WalkTo(ToVector(neighbor.Shaft.GetLandingCenter(landing)), 7.5f, corridor);
            Assert.AreEqual(neighbor.ShaftCell.Id, streamer.TargetCell.Id);
            Assert.AreEqual(neighbor.Coord, streamer.TargetSite.Coord, "HUD'un sitesi komşu site");

            int landings = CountLandings(neighbor.Shaft);
            List<Vector3> path = landing + 1 < landings
                ? RampPath(neighbor.Shaft, landing, landing + 1)
                : RampPath(neighbor.Shaft, landing - 1, landing);
            if (landing + 1 >= landings) path.Reverse();
            var spiral = new WalkStats();
            foreach (Vector3 point in path) yield return WalkTo(point, 5f, spiral);
            for (int i = path.Count - 1; i >= 0; i--)
            {
                yield return WalkTo(path[i], 5f, spiral);
                Assert.AreEqual(path[i].y + 1f, body.position.y, 0.25f, "rampadan ayrılmamalı");
            }

            TestContext.WriteLine(
                $"Kök rampa {ramp.Distance:F0} m, trunk {corridor.Distance:F0} m ({segments.Count} parça, {east.x - west.x:F1} m, " +
                $"y {link.Y / 16f:F1}), komşu {neighbor} rampa {spiral.Distance:F0} m; trunk'ta en çok {maxObjects} GameObject, " +
                $"{maxParts} dolu parça; havada {ramp.Airborne + spiral.Airborne} adım");
            Assert.AreEqual(0, spiral.Airborne, "5 m/sn'de rampadan sıçramamalı");
        }

        private static int CountLandings(Shaft shaft)
        {
            int count = 0;
            foreach (RampSegment segment in shaft.Segments) if (segment.IsLanding) count++;
            return count;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator IkiFarkliCaptaSaft_RampadaInVeCik_TakilmadanVeKorkuluktanDusmeden()
        {
            CreateStreamer(true);
            Time.timeScale = 8f;
            Vec3 otherTop = TourStops[SiteTour.OtherShaftTop];
            Site other = streamer.Source.GetSite(Seed, SiteMath.SiteOf(Settings, otherTop.X, otherTop.Z));
            foreach (Site site in new[] { RootSite, other })
            {
                int levels = Mathf.Min(2, CountLandings(site.Shaft) - 1);
                streamer.TeleportTarget(ToVector(site.Shaft.GetLandingCenter(0)) + Vector3.up * Eye);
                yield return new WaitForFixedUpdate();
                List<Vector3> path = RampPath(site.Shaft, 0, levels);
                var down = new WalkStats();
                foreach (Vector3 point in path)
                {
                    yield return WalkTo(point, 5f, down);
                    Assert.AreEqual(point.y + 1f, body.position.y, 0.25f, $"{site}: rampadan ayrılmamalı");
                }

                Assert.AreEqual(site.ShaftCell.Id, streamer.TargetCell.Id);
                var up = new WalkStats();
                for (int i = path.Count - 1; i >= 0; i--)
                {
                    yield return WalkTo(path[i], 5f, up);
                    Assert.AreEqual(path[i].y + 1f, body.position.y, 0.25f, $"{site}: rampadan ayrılmamalı");
                }

                TestContext.WriteLine(
                    $"{site}: {levels} kat, iniş {down.Distance:F0} m (havada {down.Airborne}/{down.Steps}, en çok {down.HighestGap:F3}), " +
                    $"çıkış {up.Distance:F0} m (havada {up.Airborne}/{up.Steps}, en çok {up.HighestGap:F3})");
                Assert.AreEqual(0, down.Airborne + up.Airborne, $"{site}: yürürken havaya sıçramamalı");
                Assert.Less(Mathf.Max(down.HighestGap, up.HighestGap), 1.5f);
            }

            Assert.AreNotEqual(SiteTour.ShapeKey(RootSite.Shape), SiteTour.ShapeKey(other.Shape));
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator OdayaGir_HerKapidanCikVeGeriGir()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            StructureCell room = TwoDoorRoom();
            PrismRoom shape = room.Rooms[0];
            int doors = 0;
            for (int edge = 0; edge < shape.SideCount; edge++)
            {
                if (shape.GetEdge(edge) != EdgeState.Door) continue;

                MiddleOf(shape, edge, out Vector3 middle, out Vector3 outward);
                streamer.TeleportTarget(middle - outward * 2f + Vector3.up * Eye);
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(room.Id, streamer.TargetCell.Id);
                CellPortal portal = PortalAt(room, edge);
                yield return SetDoor(DoorAt(room, edge), true);

                var walk = new WalkStats();
                yield return WalkTo(middle + outward * 2.5f, 5f, walk);
                // timeScale 4'te yürüyüş tek karenin fizik adımlarında bitebilir: hedef hücre bir sonraki Update'te güncellenir.
                yield return null;
                Assert.AreEqual(portal.LinkedCellId, streamer.TargetCell.Id, $"kenar {edge}: kapının arkasındaki koridor");
                yield return WalkTo(middle - outward * 2f, 5f, walk);
                yield return null;
                Assert.AreEqual(room.Id, streamer.TargetCell.Id, $"kenar {edge}: odaya geri girildi");
                Assert.AreEqual(0, walk.Airborne, "eşikte basamak yok");
                doors++;
            }

            TestContext.WriteLine($"{room}: {doors} kapıdan çıkıp girildi");
            Assert.AreEqual(2, doors);
        }

        // Kökün ya da komşularının iki odalı kolundaki ilk oda (iki kapılı).
        private StructureCell TwoDoorRoom()
        {
            foreach (SiteCoord coord in new[] { SiteCoord.Root, new SiteCoord(1, 0), new SiteCoord(0, 1), new SiteCoord(-1, 0), new SiteCoord(0, -1) })
            {
                Site site = streamer.Source.GetSite(Seed, coord);
                foreach (ChamberChain chain in site.Chambers)
                {
                    if (chain.HasSecond && site.TryGetCell(chain.Room.Id, out StructureCell room)) return room;
                }
            }

            throw new AssertionException("Köke yakın iki kapılı oda yok.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator UzunTrunkBoyunca_ParcaVeObjeSayisiSinirli_HavuzSabitlenir()
        {
            CreateStreamer(false, 0f);
            RootTrunk(out SiteLink link, out StructureCell trunk, out _);
            List<StructureCell> segments = TrunkSegments();
            Vector3 west = OuterMiddle(trunk, TrunkWest), east = OuterMiddle(segments[segments.Count - 1], TrunkEast);
            StructureCell[] cells = segments.ToArray();
            long created = 0;
            int firstMaxObjects = 0, maxObjects = 0, maxTrunkParts = 0, maxMeshes = 0, maxColliders = 0;
            for (int pass = 0; pass < 4; pass++)
            {
                // Bir uçtan öbür uca 8 m'lik adımlarla (oyuncunun ~30 m/sn koşusu), sonra geri.
                for (int step = 0; step <= 2 * 64; step++)
                {
                    float t = step <= 64 ? step / 64f : 2f - step / 64f;
                    // Dış yüz ortası y = 0 verir; yükseklik trunk'ın zemininden gelir.
                    Vector3 point = Vector3.Lerp(west + Vector3.right * 2f, east - Vector3.right * 2f, t);
                    targetObject.transform.position = new Vector3(point.x, link.Y / 16f + Eye, point.z);
                    yield return null;
                    if (step % 16 != 0) continue;

                    yield return WaitUntilIdle();
                    maxObjects = Mathf.Max(maxObjects, streamer.GameObjectCount);
                    maxTrunkParts = Mathf.Max(maxTrunkParts, Snapshot(cells).Count);
                    maxMeshes = Mathf.Max(maxMeshes, streamer.CountMeshes(false));
                    maxColliders = Mathf.Max(maxColliders, streamer.CountActiveColliders());
                }

                if (pass == 0) firstMaxObjects = maxObjects;
                if (pass == 1) created = streamer.ViewsCreated;
            }

            TestContext.WriteLine(
                $"Trunk {east.x - west.x:F1} m, {segments.Count} parça (y {link.Y / 16f:F1}): en çok {maxObjects} GameObject, " +
                $"{maxTrunkParts} trunk parçası, {maxMeshes} mesh, {maxColliders} collider; yaratılan parça {streamer.ViewsCreated}, " +
                $"yeniden kullanılan {streamer.ViewsReused}");
            Assert.AreEqual(created, streamer.ViewsCreated, "Isınan havuz yeni görünüm yaratmamalı.");
            Assert.AreEqual(firstMaxObjects, maxObjects, "obje sayısı ilk geçişteki en çoktan büyümez");

            // Yarıçap 3 + pay 1: eksen boyunca en çok 9 chunk; trunk Y ve Z'de en çok iki chunk'a taşar.
            Assert.LessOrEqual(maxTrunkParts, 9 * 2 * 2);
            Assert.Greater(maxTrunkParts, 4);
        }

        [UnityTest]
        public IEnumerator TrunkOrtasindanUzaklasipDon_ColliderMeshleriBirebirAyni()
        {
            CreateStreamer(false, 0f);
            RootTrunk(out _, out StructureCell trunk, out Site neighbor);
            var cells = new List<StructureCell>(RootSite.Cells);
            cells.AddRange(neighbor.Cells);
            TeleportToNextStop();
            TeleportToNextStop(); // Trunk ortası.
            yield return null;
            yield return WaitUntilIdle();
            Assert.AreEqual(trunk.Id, streamer.TargetCell.Id);
            Dictionary<CellPart, Vector3[]> before = Snapshot(cells);
            Assert.Greater(before.Count, 5);

            streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(FarRoom().Rooms[0]));
            yield return null;
            yield return WaitUntilIdle();
            Assert.AreEqual(0, Snapshot(cells).Count);

            streamer.TeleportTarget(ToVector(TourStops[SiteTour.TrunkMiddle]) + Vector3.up * Eye);
            yield return null;
            yield return WaitUntilIdle();
            AssertSame(before, Snapshot(cells));
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EnDerinSaftinDibinde_Durulur_AltindaSpawnaDonulur()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;

            // Haritanın dibine inen şaftın en alt platformu: düşme eşiğinin 100 m üstü; dönülmez.
            Vec3 bottom = DeepestLanding(out Site site);
            streamer.TeleportTarget(ToVector(bottom) + Vector3.up * Eye);
            for (int i = 0; i < 60; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual((float)bottom.Y + 1f, body.position.y, 0.05f, $"{site}: platformda durmalı");
            Assert.AreEqual(site.ShaftCell.Id, streamer.TargetCell.Id);
            TestContext.WriteLine($"{site}: dipte {streamer.FilledPartCount} dolu parça, {streamer.GameObjectCount} GameObject, " +
                                  $"{streamer.CountMeshes(false)} mesh, {streamer.CountActiveColliders()} collider");

            // Eşiğin 5 m üstünde boşlukta: henüz dönmez, düşer; eşiği geçince spawn'a döner.
            var air = new Vector3((float)bottom.X, (float)Settings.FallResetY + 5f, (float)bottom.Z);
            targetObject.transform.position = air;
            body.position = air;
            body.linearVelocity = Vector3.zero;
            body.WakeUp(); // Platformda uyumuş gövde, konumu değişince kendiliğinden uyanmaz.
            yield return null;
            Assert.Greater(body.position.y, (float)Settings.FallResetY, "eşiğin üstünde dönülmez");
            Assert.Greater(Vector3.Distance(ChunkStreamer3D.SpawnPosition, body.position), 100f);
            // Kare değil fizik adımı sayılır: batchmode'da kareler çok kısa olabilir. 5 m serbest düşüş ~1 sn.
            int steps = 0;
            while (Vector3.Distance(ChunkStreamer3D.SpawnPosition, body.position) > 0.5f)
            {
                yield return new WaitForFixedUpdate();
                Assert.Less(++steps, 500, $"10 sn'de spawn'a dönmedi: {body.position}");
            }

            yield return null;

            Assert.AreSame(TestComplex.Spawn, streamer.TargetCell);
        }
    }
}
