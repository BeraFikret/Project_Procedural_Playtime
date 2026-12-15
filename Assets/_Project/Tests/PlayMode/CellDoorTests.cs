using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Hücre görünürlüğü, kapılar ve sarmal rampada yürüyüş.</summary>
    public class CellDoorTests : StructureTestBase
    {
        // Spawn'ın kapıları: 0 koridor, 4 kuzey odası (açık doğar), 12 güney odası (kapalı doğar).
        private const int ToCorridor = 0;
        private const int ToNorth = 4;
        private const int ToSouth = 12;

        private List<ChunkView3D> ViewsOf(StructureCell cell)
        {
            var views = new List<ChunkView3D>();
            foreach (CellPart part in Snapshot().Keys)
            {
                if (part.CellId == cell.Id && streamer.TryGetPartView(part, out ChunkView3D view)) views.Add(view);
            }

            return views;
        }

        private void AssertShown(StructureCell cell, bool shown)
        {
            List<ChunkView3D> views = ViewsOf(cell);
            Assert.Greater(views.Count, 0, $"{cell}: kurulu parça yok");
            foreach (ChunkView3D view in views)
            {
                Assert.AreEqual(shown, view.IsShown);
                Assert.AreEqual(shown, view.WallCollider.GetComponent<MeshRenderer>().enabled);
                Assert.AreEqual(shown, view.PlateCollider.GetComponent<MeshRenderer>().enabled);
                Assert.AreEqual(shown && view.HasWalls, view.WallCollider.enabled);
                Assert.AreEqual(shown && view.HasPlates, view.PlateCollider.enabled);
            }
        }

        [UnityTest]
        public IEnumerator KapaliKapi_KomsuyuGizler_AcilincaAyniKaredeGosterir()
        {
            CreateStreamer();
            yield return WaitUntilIdle();
            AssertShown(TestComplex.Spawn, true);
            AssertShown(TestComplex.Corridor, false);
            Assert.AreEqual(CellTier.Prepared, streamer.GetTier(TestComplex.Corridor.Id));
            Assert.AreEqual(0, ViewsOf(TestComplex.ShaftCell).Count, "iki kapı ötedeki şaft kurulmaz");

            List<ChunkView3D> before = ViewsOf(TestComplex.Corridor);
            int baked = streamer.BakedPartCount;
            DoorView door = DoorAt(TestComplex.Spawn, ToCorridor);
            Assert.IsTrue(streamer.TryToggleDoor(door));
            AssertShown(TestComplex.Corridor, true);
            Assert.AreEqual(DoorState.Opening, door.State);
            CollectionAssert.AreEqual(before, ViewsOf(TestComplex.Corridor), "parçalar yeniden kurulmaz");
            Assert.AreEqual(baked, streamer.BakedPartCount);

            yield return SetDoor(door, true);
            yield return WaitUntilIdle();
            AssertShown(TestComplex.ShaftCell, false);

            // Kapanırken kapı tamamen kapanana kadar arkası görünür kalır.
            Assert.IsTrue(streamer.TryToggleDoor(door));
            yield return null;
            if (door.IsMoving) AssertShown(TestComplex.Corridor, true);
            yield return SetDoor(door, false);
            yield return null;
            AssertShown(TestComplex.Corridor, false);
        }

        [UnityTest]
        public IEnumerator GizlenenHucre_BeklemeSuresiDolunca_Bosaltilir()
        {
            CreateStreamer();
            DoorView door = DoorAt(TestComplex.Spawn, ToCorridor);
            yield return SetDoor(door, true);
            yield return WaitUntilIdle();
            Assert.Greater(ViewsOf(TestComplex.ShaftCell).Count, 0);

            yield return SetDoor(door, false);
            yield return null;
            Assert.AreEqual(CellTier.Hidden, streamer.GetTier(TestComplex.ShaftCell.Id));
            Assert.Greater(ViewsOf(TestComplex.ShaftCell).Count, 0, "hemen boşaltılmaz");
            yield return new WaitForSeconds(3.2f);
            yield return WaitUntilIdle();
            Assert.AreEqual(0, ViewsOf(TestComplex.ShaftCell).Count);
            AssertShown(TestComplex.Corridor, false);
        }

        // Verilen yöne sabit hızla iter; kapsülün o yönde aldığı en uzun yolu verir.
        private IEnumerator Push(Vector3 direction, int steps, System.Action<float> moved)
        {
            Vector3 start = body.position;
            float farthest = 0f;
            for (int i = 0; i < steps; i++)
            {
                body.linearVelocity = new Vector3(direction.x * 5f, body.linearVelocity.y, direction.z * 5f);
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, Vector3.Dot(body.position - start, direction));
            }

            moved(farthest);
        }

        [UnityTest]
        public IEnumerator KapaliKapi_Gecirmez_AcikGecirir_AradaOyuncuVarkenKapanmaz()
        {
            CreateStreamer(true);
            DoorView door = DoorAt(TestComplex.Spawn, ToCorridor);

            // Kanadın yüzüne 2 m kala başla; kapsül yarıçapı 0.5 m.
            var start = new Vector3(door.Center.x - 2.1f, Eye, 0f);
            streamer.TeleportTarget(start);
            float moved = 0f;
            yield return Push(Vector3.right, 60, value => moved = value);
            Assert.AreEqual(1.5f, moved, 0.05f, "kapalı kapıya dayanmalı");

            yield return SetDoor(door, true);
            streamer.TeleportTarget(new Vector3(door.Center.x, Eye, 0f));
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(streamer.TryToggleDoor(door), "aradayken kapanmamalı");
            Assert.AreEqual(DoorState.Open, door.State);
            Assert.IsFalse(door.IsMoving);

            streamer.TeleportTarget(start);
            yield return new WaitForFixedUpdate();
            yield return Push(Vector3.right, 60, value => moved = value);
            Assert.Greater(moved, 4f, "açık kapıdan geçmeli");
            Assert.AreSame(TestComplex.Corridor, streamer.TargetCell);

            // Koridordan bakınca kapının sahibi (spawn) yalnızca hazırdır; kanat yine de yolu keser.
            yield return SetDoor(door, false);
            yield return null;
            Assert.AreEqual(CellTier.Prepared, streamer.GetTier(TestComplex.Spawn.Id));
            streamer.TeleportTarget(new Vector3(door.Center.x + 2f, Eye, 0f));
            yield return new WaitForFixedUpdate();
            yield return Push(Vector3.left, 60, value => moved = value);
            Assert.AreEqual(1.45f, moved, 0.1f, "öbür taraftan da geçirmemeli");
        }

        [UnityTest]
        public IEnumerator KapanirkenArayaGirilirse_KapiGeriAcilir()
        {
            CreateStreamer(true);
            DoorView door = DoorAt(TestComplex.Spawn, ToCorridor);
            yield return SetDoor(door, true);
            Assert.IsTrue(streamer.TryToggleDoor(door));
            Assert.IsTrue(door.IsClosing);
            var inside = new Vector3(door.Center.x, Eye, 0f);
            targetObject.transform.position = inside;
            body.position = inside;
            Physics.SyncTransforms();
            yield return null;
            Assert.IsFalse(door.IsClosing);
            while (door.IsMoving) yield return null;
            Assert.AreEqual(DoorState.Open, door.State);
        }

        [UnityTest]
        public IEnumerator Etkilesim_BakilanKapiyiBulur_DuvariGormez()
        {
            CreateStreamer();
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(targetObject.transform, false);
            targetObject.SetActive(false);
            DoorInteractor interactor = targetObject.AddComponent<DoorInteractor>();
            interactor.Configure(cameraObject.transform, streamer);
            targetObject.SetActive(true);

            DoorView door = DoorAt(TestComplex.Spawn, ToCorridor);
            cameraObject.transform.rotation = Quaternion.LookRotation(Vector3.right);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsNull(interactor.LookedDoor, "10 m uzaktan bulunmaz");

            targetObject.transform.position = new Vector3(door.Center.x - 2.5f, 1.5f, 0f);
            yield return null;
            Assert.AreSame(door, interactor.LookedDoor);
            Assert.IsTrue(interactor.TryInteract());
            yield return SetDoor(door, true);
            yield return null;
            Assert.AreSame(door, interactor.LookedDoor, "açık kapıya da bakılabilir");
            Assert.IsTrue(interactor.TryInteract());
            yield return SetDoor(door, false);

            targetObject.transform.position += Vector3.forward * 1.5f;
            yield return null;
            Assert.IsNull(interactor.LookedDoor, "duvar kapı değildir");
        }

        [UnityTest]
        public IEnumerator KapiDurumu_HucreBosalipDonunceKorunur()
        {
            CreateStreamer(false, 0f);
            yield return SetDoor(DoorAt(TestComplex.Spawn, ToSouth), true);
            yield return SetDoor(DoorAt(TestComplex.Spawn, ToNorth), false);

            // Kompleksin yükleme alanının dışındaki bir odaya git: spawn bütünüyle boşalır.
            StructureCell far = RandomCells(r => r.HasFloor).Find(c => System.Math.Abs(c.Rooms[0].CenterXMeters) > 500.0);
            streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(far.Rooms[0]));
            yield return null;
            yield return WaitUntilIdle();
            Assert.AreEqual(0, Snapshot().Count);

            streamer.TeleportTarget(ChunkStreamer3D.SpawnPosition);
            Assert.AreEqual(DoorState.Open, DoorAt(TestComplex.Spawn, ToSouth).State);
            Assert.AreEqual(DoorState.Closed, DoorAt(TestComplex.Spawn, ToNorth).State);
            Assert.IsFalse(DoorAt(TestComplex.Spawn, ToSouth).LeafCollider.enabled);
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(TestComplex.SouthRoom.Id));
            Assert.AreEqual(CellTier.Prepared, streamer.GetTier(TestComplex.NorthRoom.Id));
        }

        [UnityTest]
        public IEnumerator Pencere_KomsuyuGosterir_AmaGecirmez()
        {
            CreateStreamer(true);
            streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(TestComplex.NorthRoom.Rooms[0]));
            yield return WaitUntilIdle();
            AssertShown(TestComplex.ObservationRoom, true);

            // Pencere doğu duvarının ortasında; ışın geçer, kapsül geçmez.
            MiddleOf(TestComplex.NorthRoom.Rooms[0], 1, out Vector3 middle, out Vector3 outward);
            Vector3 origin = middle - outward + Vector3.up * 1.7f;
            Assert.IsTrue(Physics.Raycast(origin, outward, out RaycastHit hit, 20f));
            Assert.AreEqual(1f + 0.6f + 5f, hit.distance, 0.01f, "ışın gözlem odasının karşı duvarına değmeli");

            float moved = 0f;
            yield return Push(outward, 80, value => moved = value);
            Assert.AreEqual(2.5f, moved, 0.1f, "pencerenin altındaki duvara dayanmalı");
            Assert.AreSame(TestComplex.NorthRoom, streamer.TargetCell);
        }

        [UnityTest]
        public IEnumerator Boslukta_HicbirSeyGorunmez()
        {
            CreateStreamer();
            yield return WaitUntilIdle();
            targetObject.transform.position = new Vector3(0f, -60f, 0f);
            yield return null;
            Assert.IsNull(streamer.TargetCell);
            Assert.AreEqual(0, streamer.RenderedCellCount + streamer.PreparedCellCount);
            Assert.AreEqual(0, streamer.CountMeshes(true));
            Assert.AreEqual(0, streamer.CountActiveColliders());
            Assert.AreEqual(0, streamer.DoorCount);
        }

        [UnityTest]
        public IEnumerator SaftaGidipDon_ColliderMeshleriBirebirAyni()
        {
            CreateStreamer(false, 0f);
            streamer.TeleportToNextStop();
            streamer.TeleportToNextStop();
            yield return null;
            yield return WaitUntilIdle();
            Dictionary<CellPart, Vector3[]> before = Snapshot();
            Assert.Greater(before.Count, 20);

            StructureCell far = RandomCells(r => r.HasFloor).Find(c => c.Rooms[0].CenterXMeters < -500.0);
            streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(far.Rooms[0]));
            yield return null;
            yield return WaitUntilIdle();
            Assert.AreEqual(0, Snapshot().Count);

            streamer.TeleportTarget(ToVector(TestComplex.Stops[2]) + Vector3.up * Eye);
            yield return null;
            yield return WaitUntilIdle();
            AssertSame(before, Snapshot());
        }

        // CharacterMovement ile aynı kural: yatay hız doğrudan verilir, yerden kesilince yarıya iner.
        private IEnumerator WalkTo(Vector3 goal, float speed, WalkStats stats)
        {
            int stuck = 0;
            while (true)
            {
                Vector3 toGoal = goal - body.position;
                toGoal.y = 0f;
                if (toGoal.magnitude < 0.3f) yield break;

                // CharacterMovement'ın yer kontrolü: kapsül merkezinden 1.2 m aşağı, "Ground" layer'ı.
                Assert.IsTrue(
                    Physics.Raycast(body.position, Vector3.down, out RaycastHit floor, 10f, LayerMask.GetMask("Ground")),
                    $"altında zemin yok: {body.position}");
                bool grounded = floor.distance <= 1.2f;
                Vector3 velocity = toGoal.normalized * (grounded ? speed : speed * 0.5f);
                body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.z);
                Vector3 before = body.position;
                yield return new WaitForFixedUpdate();

                stats.Steps++;
                if (!grounded) stats.Airborne++;
                stats.HighestGap = Mathf.Max(stats.HighestGap, floor.distance);
                Vector3 step = body.position - before;
                step.y = 0f;
                stats.Distance += step.magnitude;
                stuck = step.magnitude < speed * Time.fixedDeltaTime * 0.2f ? stuck + 1 : 0;
                Assert.Less(stuck, 10, $"takıldı: {body.position} hedef {goal}");
            }
        }

        private sealed class WalkStats
        {
            public int Steps;
            public int Airborne;
            public float HighestGap;
            public float Distance;
        }

        // Rampanın orta çizgisinin, dilim sınırlarındaki noktaları; üst platformun ortasından başlar.
        private static List<Vector3> RampPath(int levels)
        {
            Shaft shaft = TestComplex.Shaft;
            var footprint = new RoomFootprint();
            footprint.Compute(shaft.Room);
            var path = new List<Vector3> { ToVector(shaft.GetLandingCenter(0)) };
            int landings = 0;
            foreach (RampSegment segment in shaft.Segments)
            {
                if (segment.IsLanding && landings++ == levels) break;

                Vector3 corner = ToVector(footprint.InsetCorner(footprint.Next(segment.Edge), 2.0));
                corner.y = (float)segment.EndY;
                path.Add(corner);
            }

            path.Add(ToVector(shaft.GetLandingCenter(levels)));
            return path;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator SpawndanSaftaYuru_UcKatInVeGeriCik([Values(5f, 7.5f)] float speed)
        {
            CreateStreamer(true);
            Time.timeScale = 8f;
            yield return new WaitForFixedUpdate();

            // Kapıların önünde durup açar, gerçek oyuncu gibi yürür.
            var approach = new WalkStats();
            yield return WalkTo(new Vector3(8f, 0f, 0f), speed, approach);
            yield return SetDoor(DoorAt(TestComplex.Spawn, ToCorridor), true);
            Vector3 shaftDoor = ToVector(TestComplex.ShaftCell.GetFootprint(0).OuterMiddle(32));
            yield return WalkTo(shaftDoor + Vector3.left * 2f, speed, approach);
            Assert.AreSame(TestComplex.Corridor, streamer.TargetCell);
            yield return SetDoor(DoorAt(TestComplex.Corridor, 1), true);

            List<Vector3> path = RampPath(3);
            var down = new WalkStats();
            foreach (Vector3 point in path) yield return WalkTo(point, speed, down);
            Assert.AreSame(TestComplex.ShaftCell, streamer.TargetCell);
            Assert.AreEqual(-42f + 1f, body.position.y, 0.1f, "üç kat aşağıda, platformun üstünde");

            var up = new WalkStats();
            for (int i = path.Count - 1; i >= 0; i--)
            {
                yield return WalkTo(path[i], speed, up);
                Assert.AreEqual(path[i].y + 1f, body.position.y, 0.25f, "rampadan ayrılmamalı");
            }

            yield return WalkTo(new Vector3(8f, 0f, 0f), speed, approach);
            Assert.AreSame(TestComplex.Spawn, streamer.TargetCell);
            TestContext.WriteLine(
                $"{speed} m/sn: iniş {down.Distance:F0} m, havada {down.Airborne}/{down.Steps} adım, yerden en çok {down.HighestGap:F3}; " +
                $"çıkış {up.Distance:F0} m, havada {up.Airborne}/{up.Steps} adım, en çok {up.HighestGap:F3}");

            // Yerdeyken kapsül merkezi zeminden 1 m yukarıdadır. Yürürken hiç ayrılmaz. Koşarken eğimle düz
            // platform arasındaki geçişte bir an ayrılır (bkz. DESIGN.md, 8); yalnızca yüksekliği sınırlanır.
            if (speed <= 5f) Assert.AreEqual(0, down.Airborne + up.Airborne, "yürürken havaya sıçramamalı");
            Assert.Less(Mathf.Max(down.HighestGap, up.HighestGap), 1.5f);
        }

        [UnityTest]
        public IEnumerator Korkuluk_OyuncuyuTutar()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            Shaft shaft = TestComplex.Shaft;
            var footprint = new RoomFootprint();
            footprint.Compute(shaft.Room);
            for (int i = 0; i < 12; i++)
            {
                RampSegment segment = shaft.Segments[i];
                Vec3 wall = (footprint.Inner[segment.Edge] + footprint.Inner[footprint.Next(segment.Edge)]) * 0.5;
                Vector3 inward = ToVector(footprint.Normals[segment.Edge]) * -1f;
                Vector3 start = ToVector(wall) + inward * 2f + Vector3.up * ((float)(segment.StartY + segment.EndY) * 0.5f + 1.3f);
                streamer.TeleportTarget(start);
                for (int step = 0; step < 100; step++)
                {
                    body.linearVelocity = new Vector3(inward.x * 7.5f, body.linearVelocity.y, inward.z * 7.5f);
                    yield return new WaitForFixedUpdate();
                }

                float depth = Vector3.Dot(body.position - ToVector(wall), inward);
                Assert.That(depth, Is.InRange(3.2f, 3.4f), $"dilim {i}: korkuluğa (3.85 m) dayanmalı");
            }

            // En üst platformun açık başı: rampanın tersine doğru.
            streamer.TeleportTarget(ToVector(shaft.GetLandingCenter(0)) + Vector3.up * Eye);
            Vector3 back = ToVector(footprint.Along(32)) * -1f;
            float moved = 0f;
            yield return Push(back, 250, value => moved = value);
            Assert.That(moved, Is.InRange(5f, 6f));
            Assert.AreEqual(1f, body.position.y, 0.05f);
        }
    }
}
