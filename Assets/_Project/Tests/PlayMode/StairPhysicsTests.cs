using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// M6a kabul ölçütleri, CharacterMovement'ın kuralıyla (PlayerMotor): 30 derecelik merdivende ve duvar
    /// rampasında yürüme, durma, zıplama; korkuluk ve parapet üstleri zemin; dik duvarda ve havada zıplama yok;
    /// collider'da basamak yüzü yok; noclip sonrası her şey normal.
    /// </summary>
    public class StairPhysicsTests : StructureTestBase
    {
        private const float MinProgress = 0.9f;
        private const float MaxGap = 0.1f;
        private const float MaxDrift = 0.02f;
        private const float JumpTolerance = 0.1f;

        // Spawn odasının zemini: hedef noktası zeminin 1.1 m üstündedir (WorldStreamerBase).
        private const float SpawnEye = 1.1f;

        // Merdivenin dünyadaki orta çizgisi: üst uç, alt uç, genişlik yönü.
        private struct StairLine
        {
            public Vector3 Top;
            public Vector3 Bottom;
            public Vector3 Across;
            public float Width;
            public float SlopeDegrees;
            public ulong CellId;
            public string Name;

            public Vector3 Down
            {
                get
                {
                    Vector3 d = Bottom - Top;
                    d.y = 0f;
                    return d.normalized;
                }
            }

            public Vector3 At(float t, float s) => Vector3.Lerp(Top, Bottom, t) + Across * ((s - 0.5f) * Width);
        }

        // Üstünde durulacak bir yüzey: katının üst yüzünün ortası.
        private struct Surface
        {
            public Vector3 Point;
            public Vector3 Normal;
            public string Name;
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Merdiven_YurunurDurulurZiplanir_ColliderdaBasamakYok([Values("Stairwell", "StairMaze")] string kind)
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            float flatJump = 0f;
            yield return FlatJump(h => flatJump = h);

            StairLine stair = kind == "Stairwell" ? FindStairwellFlight() : FindMazeStair();
            TestContext.WriteLine($"{stair.Name}: eğim {stair.SlopeDegrees:F1}°, {Vector3.Distance(stair.Top, stair.Bottom):F1} m");
            Assert.That(stair.SlopeDegrees, Is.InRange(25f, 32f), "30 derecelik merdiven");

            Vector3 above = stair.Top - stair.Down * 1.0f;
            Vector3 below = stair.Bottom + stair.Down * 1.0f;
            yield return Place(above);
            AssertNoStepFaces(stair);

            foreach (float speed in new[] { 5f, 7.5f })
            {
                var down = new StairWalk();
                yield return Walk(below, speed, down);
                var up = new StairWalk();
                yield return Walk(above, speed, up);
                TestContext.WriteLine($"{speed} m/sn: iniş {down}; çıkış {up}");
                AssertWalk(down, $"{speed} m/sn iniş");
                AssertWalk(up, $"{speed} m/sn çıkış");
            }

            // Merdiven ortasında dur: 5 sn kayma yok, yerde, zıplama düz zemindekiyle aynı.
            yield return Walk(stair.At(0.5f, 0.5f), 5f, new StairWalk());
            for (int i = 0; i < 10; i++) yield return Stand();
            Vector3 start = body.position;
            for (int i = 0; i < Mathf.RoundToInt(5f / Time.fixedDeltaTime); i++)
            {
                yield return Stand();
                Assert.IsTrue(motor.IsGrounded, "merdiven ortasında yerde");
            }

            float drift = Vector3.Distance(start, body.position);
            float stairJump = 0f;
            yield return Jump(h => stairJump = h);
            TestContext.WriteLine($"merdiven ortası: 5 sn'de kayma {drift * 100f:F2} cm; zıplama {stairJump:F3} m (düzde {flatJump:F3} m)");
            Assert.LessOrEqual(drift, MaxDrift, "dururken kayma");
            Assert.AreEqual(flatJump, stairJump, flatJump * JumpTolerance, "merdivende zıplama yüksekliği");

            ReportColliderTriangles(stair);
        }

        // Çıkarken tuş aniden bırakılınca kapsül yükselmemeli (takipten kalan yukarı hız). 30° merdivenin
        // boyunca ve üst ucunda, duvar rampasında; 5 ve 7.5 m/sn.
        private const float MaxStopRise = 0.02f;

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator CikarkenAnidenDurunca_Yukselmez()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            var results = new List<(string Where, float Rise)>();

            // 30° merdiven: alttan üste; 0.1-0.9 arası 9 nokta, üst uçta 4 nokta (son basamak ve sahanlık).
            StairLine stair = FindStairwellFlight();
            Vector3 below = stair.Bottom + stair.Down * 1.0f;
            Vector3 above = stair.Top - stair.Down * 1.5f;
            float length = Horizontal(above - below);
            float bottomEnd = Horizontal(stair.Bottom - below), topEnd = Horizontal(stair.Top - below);
            var stairStops = new List<float>();
            for (int i = 1; i <= 9; i++) stairStops.Add(bottomEnd + (topEnd - bottomEnd) * i / 10f);
            foreach (float d in new[] { -0.3f, -0.1f, 0.1f, 0.4f }) stairStops.Add(Mathf.Min(topEnd + d, length - 0.2f));

            // Duvar rampası: en çok yükselen düz parça, aşağıdan yukarı; 5 nokta.
            Shaft shaft = RootSite.Shaft;
            List<Vector3> path = RampPath(shaft, 0, 2);
            int best = 0;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                if (path[i].y - path[i + 1].y > path[best].y - path[best + 1].y) best = i;
            }

            Vector3 rampLow = path[best + 1], rampHigh = path[best];
            float rampLength = Horizontal(rampHigh - rampLow);

            foreach (float speed in new[] { 5f, 7.5f })
            {
                foreach (float stop in stairStops)
                {
                    float rise = 0f;
                    yield return RunAndStop(below, above, stop, speed, r => rise = r);
                    results.Add(($"merdiven {stop:F1}/{length:F1} m {speed} m/sn", rise));
                }

                for (int i = 1; i <= 5; i++)
                {
                    float rise = 0f;
                    yield return RunAndStop(rampLow, rampHigh, rampLength * i / 6f, speed, r => rise = r);
                    results.Add(($"duvar rampası {rampLength * i / 6f:F1}/{rampLength:F1} m {speed} m/sn", rise));
                }
            }

            float worst = 0f;
            foreach ((string where, float rise) in results)
            {
                worst = Mathf.Max(worst, rise);
                if (rise > MaxStopRise) TestContext.WriteLine($"  yükseldi: {where}: {rise:F3} m");
            }

            TestContext.WriteLine($"{results.Count} ani duruş ({stair.Name}): en çok yükselme {worst:F3} m");
            Assert.That(results.Count, Is.GreaterThanOrEqualTo(20));
            Assert.LessOrEqual(worst, MaxStopRise, "ani duruşta yükseldi");
        }

        // from'dan to'ya tam hızla yürür, yatayda stopAt metre gidince tuş bırakılır; sonraki 1.5 sn'de duruş
        // anındaki yüksekliğin en çok ne kadar üstüne çıkıldığı.
        private IEnumerator RunAndStop(Vector3 from, Vector3 to, float stopAt, float speed, Action<float> rise)
        {
            yield return Place(from);
            var wait = new WaitForFixedUpdate();
            Vector3 direction = to - from;
            direction.y = 0f;
            direction.Normalize();
            for (int guard = 0; guard < 2000 && Vector3.Dot(body.position - from, direction) < stopAt; guard++)
            {
                motor.Step(direction, speed, speed > 5f);
                yield return wait;
            }

            float stopY = body.position.y, highest = stopY;
            for (int i = 0; i < Mathf.RoundToInt(1.5f / Time.fixedDeltaTime); i++)
            {
                yield return Stand();
                highest = Mathf.Max(highest, body.position.y);
            }

            rise(highest - stopY);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator DuvarRampasi_YerTemasiKopmaz([Values(5f, 7.5f)] float speed)
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            Shaft shaft = RootSite.Shaft;
            yield return Place(ToVector(shaft.GetLandingCenter(0)));
            List<Vector3> path = RampPath(shaft, 0, 2);
            var down = new StairWalk();
            foreach (Vector3 point in path) yield return Walk(point, speed, down);
            var up = new StairWalk();
            for (int i = path.Count - 1; i >= 0; i--) yield return Walk(path[i], speed, up);
            TestContext.WriteLine($"{speed} m/sn duvar rampası: iniş {down}; çıkış {up}");
            AssertWalk(down, "iniş");
            AssertWalk(up, "çıkış");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KorkulukVeParapetUstu_Zemindir_ZiplamaAyni()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            float flatJump = 0f;
            yield return FlatJump(h => flatJump = h);

            var surfaces = new List<List<Surface>>
            {
                InteriorSurfaces(InteriorLayout.Catwalks, IsDeckTop, "catwalk zemini"),
                InteriorSurfaces(InteriorLayout.Catwalks, IsFlatRailTop, "catwalk korkuluğu"),
                InteriorSurfaces(InteriorLayout.StairMaze, IsSlopedRailTop, "merdiven korkuluğu"),
                WallRampRails(),
                InteriorSurfaces(InteriorLayout.StairMaze, IsFlatRailTop, "StairMaze parapeti"),
            };

            foreach (List<Surface> candidates in surfaces)
            {
                Assert.Greater(candidates.Count, 0);
                bool done = false;
                int low = 0;
                string name = candidates[0].Name;
                foreach (Surface surface in candidates)
                {
                    yield return Place(surface.Point, false);
                    if (!HasRoomAbove(surface.Point))
                    {
                        low++;
                        continue;
                    }

                    for (int i = 0; i < 30; i++) yield return Stand();
                    motor.GroundCheck();
                    Assert.IsTrue(motor.IsGrounded, $"{surface.Name}: yerde değil ({surface.Point}, {body.position})");
                    AssertOnSurface(surface);
                    float height = 0f;
                    yield return Jump(h => height = h);
                    TestContext.WriteLine($"{surface.Name} ({surface.Point}; {low} aday tavanı alçak diye geçildi; inişte kayma {Horizontal(body.position - surface.Point):F3} m): yerde, normal {motor.GroundNormal}, zıplama {height:F3} m (düzde {flatJump:F3})");
                    Assert.AreEqual(flatJump, height, flatJump * JumpTolerance, $"{surface.Name}: zıplama yüksekliği");
                    done = true;
                    break;
                }

                Assert.IsTrue(done, $"{name}: {candidates.Count} adayın hiçbirinin üstü 3.5 m boş değil");
            }
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator DikDuvardaVeHavadaZiplanamaz_KorkulugaCikilip_TekrarZiplanir()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            float flatJump = 0f;
            yield return FlatJump(h => flatJump = h);

            // Havada ikinci zıplama yok: tuş her adımda basılı, yere inene kadar tek zıplama.
            int jumps = 0;
            float start = body.position.y;
            float apex = start;
            for (int i = 0; i < 150; i++)
            {
                motor.Step(Vector3.zero, 0f, false, jumps == 0 || body.position.y > start + 0.05f);
                if (motor.Jumped) jumps++;
                yield return new WaitForFixedUpdate();
                apex = Mathf.Max(apex, body.position.y);
                if (i > 10 && motor.IsGrounded && body.linearVelocity.y <= 0.01f && jumps > 0) break;
            }

            TestContext.WriteLine($"havada basılı tuşla: {jumps} zıplama, tepe {apex - start:F3} m");
            Assert.AreEqual(1, jumps, "havada ikinci zıplama");
            Assert.AreEqual(flatJump, apex - start, flatJump * JumpTolerance);

            // Dik duvar: kök şaftın duvarına yaslanıp bir sahanlığın 3 m üstünden düşerken zıplanamaz.
            Shaft shaft = RootSite.Shaft;
            Surface rail = FindClearRampRail(shaft, out Vector3 outward);
            yield return Place(rail.Point, false);
            Assert.IsTrue(Physics.Raycast(rail.Point + Vector3.up * 3f, outward, out RaycastHit wallHit, 10f,
                LayerMask.GetMask("Default", "Ground"), QueryTriggerInteraction.Ignore), "şaft duvarı bulunamadı");
            Vector3 drop = wallHit.point - outward * 0.52f;
            yield return Place(drop - Vector3.up * 1.05f, false);
            int airborne = 0;
            for (int i = 0; i < 200; i++)
            {
                bool high = !motor.IsGrounded;
                motor.Step(outward, 2f, false, true);
                Assert.IsFalse(high && motor.Jumped, $"dik duvarda havada zıpladı (normal {motor.GroundNormal})");
                if (high) airborne++;
                yield return new WaitForFixedUpdate();
                if (motor.IsGrounded && motor.Gap < 0.05f) break;
            }

            TestContext.WriteLine($"duvara yaslı düşüş: {airborne} adım havada (yerde değil), zıplama yok");
            Assert.Greater(airborne, 10);

            // Sahanlıktan korkuluğa zıplayıp çık, oradan tekrar zıpla.
            Vector3 onRamp = rail.Point + outward * 1.3f;
            yield return Place(onRamp);
            bool jumped = false;
            for (int i = 0; i < 200; i++)
            {
                Vector3 toRail = rail.Point - body.position;
                toRail.y = 0f;
                bool there = toRail.magnitude < 0.03f;
                float speed = there ? 0f : Mathf.Min(5f, toRail.magnitude / Time.fixedDeltaTime);
                motor.Step(there ? Vector3.zero : toRail.normalized, speed, false, !jumped);
                jumped |= motor.Jumped;
                yield return new WaitForFixedUpdate();
                if (jumped && i > 30 && motor.IsGrounded && Mathf.Abs(body.linearVelocity.y) < 0.01f) break;
            }

            motor.GroundCheck();
            Assert.IsTrue(motor.IsGrounded, $"korkuluğa çıkamadı: {body.position}, korkuluk {rail.Point}");
            Assert.AreEqual(rail.Point.y + 1f, body.position.y, 0.05f, $"korkuluğun üstünde değil: {body.position}, korkuluk {rail.Point}");
            float again = 0f;
            yield return Jump(h => again = h);
            TestContext.WriteLine($"korkuluğa çıkıldı ({rail.Point}); oradan zıplama {again:F3} m");
            Assert.AreEqual(flatJump, again, flatJump * JumpTolerance, "korkuluktan tekrar zıplama");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator NoclipAcKapa_SonraYuruyusVeZiplamaNormal()
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            var stub = targetObject.AddComponent<MovementStub>();
            var noclip = targetObject.AddComponent<NoclipController>();
            noclip.Configure(targetObject.transform, stub, streamer);
            float before = 0f;
            yield return FlatJump(h => before = h);

            noclip.SetActive(true);
            noclip.SetSimulatedInput(Vector3.up);
            for (int i = 0; i < 30; i++) yield return new WaitForFixedUpdate();
            noclip.SetSimulatedInput(Vector3.zero);
            noclip.SetActive(false);
            Assert.IsTrue(stub.enabled);

            // Düşer, yere iner, yürür ve aynı yükseklikte zıplar.
            for (int i = 0; i < 200; i++)
            {
                yield return Stand();
                if (i > 10 && motor.IsGrounded && motor.Gap < 0.01f && Mathf.Abs(body.linearVelocity.y) < 0.01f) break;
            }

            Assert.IsTrue(motor.IsGrounded, "noclip'ten sonra yere indi");
            var walk = new StairWalk();
            yield return Walk(body.position + Vector3.forward * 1.5f, 5f, walk);
            float after = 0f;
            yield return Jump(h => after = h);
            TestContext.WriteLine($"noclip öncesi zıplama {before:F3} m, sonrası {after:F3} m; yürüyüş {walk}");
            AssertWalk(walk, "noclip sonrası yürüyüş");
            Assert.AreEqual(before, after, before * JumpTolerance);
            Assert.IsFalse(body.isKinematic);
            Assert.IsTrue(body.useGravity);
        }

        private sealed class StairWalk
        {
            public int Steps;
            public int Airborne;
            public float MinProgress = 1f;
            public float MaxGap;
            public Vector3 SlowestAt;

            public override string ToString() =>
                $"{Steps} adım, havada {Airborne}, en düşük ilerleme {MinProgress:P0} ({SlowestAt}), en çok boşluk {MaxGap:F3} m";
        }

        private static void AssertWalk(StairWalk walk, string name)
        {
            Assert.AreEqual(0, walk.Airborne, $"{name}: yer teması koptu");
            Assert.GreaterOrEqual(walk.MinProgress, MinProgress, $"{name}: ilerleme");
            Assert.LessOrEqual(walk.MaxGap, MaxGap, $"{name}: boşluk");
        }

        // Hedefe (yatayda) yürür; her adımda yer teması, ilerleme ve kapsülün altındaki boşluk ölçülür.
        private IEnumerator Walk(Vector3 goal, float speed, StairWalk stats)
        {
            var wait = new WaitForFixedUpdate();
            for (int guard = 0; guard < 5000; guard++)
            {
                Vector3 toGoal = goal - body.position;
                toGoal.y = 0f;
                float distance = toGoal.magnitude;
                if (distance < 0.05f) yield break;

                // Son adımda hedefi geçmemek için hız kısılır; bu adım ilerleme ölçüsüne girmez.
                float step = speed * Time.fixedDeltaTime;
                bool last = distance < step;
                Vector3 direction = toGoal / distance;
                Vector3 before = body.position;
                motor.Step(direction, last ? distance / Time.fixedDeltaTime : speed, speed > 5f);
                yield return wait;

                motor.GroundCheck();
                stats.Steps++;
                if (!motor.IsGrounded) stats.Airborne++;
                else stats.MaxGap = Mathf.Max(stats.MaxGap, motor.Gap);
                Vector3 moved = body.position - before;
                moved.y = 0f;
                float progress = Vector3.Dot(moved, direction) / step;
                if (!last && progress < stats.MinProgress)
                {
                    stats.MinProgress = progress;
                    stats.SlowestAt = body.position;
                }
            }

            Assert.Fail($"Hedefe varılamadı: {body.position} -> {goal}");
        }

        private object Stand()
        {
            motor.Step(Vector3.zero, 0f, false);
            return new WaitForFixedUpdate();
        }

        // Kapsülü yüzey noktasının üstüne koyar (alt ucu 5 cm yukarıda); akışın bitmesini ve oturmayı bekler.
        private IEnumerator Place(Vector3 surface, bool settle = true)
        {
            streamer.TeleportTarget(surface + Vector3.up * 1.05f);
            body.linearVelocity = Vector3.zero;
            yield return WaitUntilIdle();
            if (!settle) yield break;

            for (int i = 0; i < 30; i++) yield return Stand();
            motor.GroundCheck();
            Assert.IsTrue(motor.IsGrounded, $"başlangıçta yerde değil: {body.position}");
        }

        private IEnumerator FlatJump(Action<float> height)
        {
            yield return Place(ChunkStreamer3D.SpawnPosition - Vector3.up * SpawnEye);
            yield return Jump(height);
        }

        // Yerinde zıplar; tepe ile başlangıç arasındaki farkı verir, yere inince biter.
        private IEnumerator Jump(Action<float> height)
        {
            motor.GroundCheck();
            Assert.IsTrue(motor.IsGrounded, "zıplamadan önce yerde");
            float start = body.position.y;
            float apex = start;
            motor.Step(Vector3.zero, 0f, false, true);
            Assert.IsTrue(motor.Jumped, "zıplama başlamadı");
            yield return new WaitForFixedUpdate();
            for (int i = 0; i < 200; i++)
            {
                apex = Mathf.Max(apex, body.position.y);
                yield return Stand();
                if (i > 10 && motor.IsGrounded && body.linearVelocity.y <= 0.01f) break;
            }

            for (int i = 0; i < 20; i++) yield return Stand();
            height(apex - start);
        }

        // Kapsülün başı ve zıplaması için 3.5 m boş mu? (oyuncunun kendi collider'ı sayılmaz)
        private bool HasRoomAbove(Vector3 surface)
        {
            Vector3 low = surface + Vector3.up * 0.6f;
            Vector3 high = surface + Vector3.up * 3.5f;
            Collider[] hits = Physics.OverlapCapsule(low, high, 0.45f, LayerMask.GetMask("Default", "Ground"), QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                if (hit.attachedRigidbody != body) return false;
            }

            return true;
        }

        private void AssertNoStepFaces(in StairLine stair)
        {
            int mask = LayerMask.GetMask("Default", "Ground");
            Vector3 axis = Vector3.Cross(Vector3.up, stair.Down);
            Vector3 expected = Quaternion.AngleAxis(stair.SlopeDegrees, axis) * Vector3.up;
            int rays = 0;
            for (float t = 0.02f; t <= 0.98f; t += 0.01f)
            {
                for (float s = 0.2f; s <= 0.8f; s += 0.15f)
                {
                    Vector3 surface = stair.At(t, s);
                    Assert.IsTrue(Physics.Raycast(surface + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1f, mask,
                        QueryTriggerInteraction.Ignore), $"{stair.Name}: merdivende zemin yok ({t:F2}, {s:F2})");
                    Assert.Less(Vector3.Angle(hit.normal, expected), 0.5f, $"{stair.Name}: ({t:F2}, {s:F2}) eğik yüzey değil: {hit.normal}");
                    Assert.AreEqual(surface.y, hit.point.y, 0.01f, $"{stair.Name}: ({t:F2}, {s:F2}) yüzey yüksekliği");
                    rays++;
                }
            }

            TestContext.WriteLine($"{stair.Name}: {rays} ışın (Default + Ground), hepsi eğik çarpışma yüzeyinde");
        }

        // Merdivene (± 4 m) değen parçaların collider ve çizim üçgenleri.
        private void ReportColliderTriangles(in StairLine stair)
        {
            int walls = 0, ground = 0, drawn = 0, split = 0, parts = 0;
            WorldSettings settings = WorldSettings.Default;
            Vector3 low = Vector3.Min(stair.Top, stair.Bottom) - Vector3.one * 4f;
            Vector3 high = Vector3.Max(stair.Top, stair.Bottom) + Vector3.one * 4f;
            Chunk3Coord min = Chunk3Math.FromWorld(settings, low.x, low.y, low.z);
            Chunk3Coord max = Chunk3Math.FromWorld(settings, high.x, high.y, high.z);
            for (int y = min.Y; y <= max.Y; y++)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    for (int x = min.X; x <= max.X; x++)
                    {
                        if (!streamer.TryGetPartView(new CellPart(new Chunk3Coord(x, y, z), stair.CellId), out ChunkView3D view)) continue;

                        parts++;
                        if (view.IsSplit) split++;
                        if (view.HasWalls) walls += view.WallCollider.sharedMesh.triangles.Length / 3;
                        if (view.HasPlates) ground += view.PlateCollider.sharedMesh.triangles.Length / 3;
                        drawn += (view.WallMesh.triangles.Length + view.PlateMesh.triangles.Length) / 3;
                    }
                }
            }

            TestContext.WriteLine($"{stair.Name}: {parts} parça ({split} ayrışık); collider üçgeni duvar {walls} + Ground {ground}, çizilen {drawn}");
            Assert.Greater(split, 0, "merdivenli parça ayrışmalı");
        }

        // M8: merdiven boşluğu kapı açılınca büyür. Akışın kendi büyüme motoruyla kök sitenin kapılarından
        // (ve büyüyen parçaların çıkışlarından) sırayla açılır, ilk merdiven boşluğunun ilk kolu kullanılır.
        private StairLine FindStairwellFlight()
        {
            GrowthPiece piece = GrowUntil(p => p.CreateStairwell() != null, out int openings);
            Stairwell well = piece.CreateStairwell();
            foreach (InteriorPiece flight in well.Pieces)
            {
                if (flight.Kind != InteriorPieceKind.Stair) continue;

                return Line(flight, well.OriginX, well.OriginZ, well.AxisX, well.AxisZ, well.Id,
                    $"büyüyen merdiven boşluğu {well.Id:X} ({openings}. açılış)");
            }

            Assert.Fail("Merdiven boşluğunun kolu yok.");
            return default;
        }

        private StairLine FindMazeStair()
        {
            foreach (Site site in InteriorSites(InteriorLayout.StairMaze))
            {
                for (int b = 0; b < Math.Min(site.Interior.BandCount, 20); b++)
                {
                    InteriorBand band = site.Interior.PlanBand(b);
                    InteriorBandSpec spec = band.Spec;
                    for (int i = 0; i < band.Pieces.Count; i++)
                    {
                        InteriorPiece piece = band.Pieces[i];
                        if (piece.Kind != InteriorPieceKind.Stair || piece.Rise > -64) continue;
                        if (piece.Parent < 0 || band.Pieces[piece.Parent].Kind != InteriorPieceKind.Deck) continue;

                        return Line(piece, spec.CenterX, spec.CenterZ, spec.AxisX, spec.AxisZ, site.ShaftCell.Id,
                            $"{site} StairMaze bant {b} parça {i}");
                    }
                }
            }

            Assert.Fail("StairMaze merdiveni bulunamadı.");
            return default;
        }

        private IEnumerable<Site> InteriorSites(InteriorLayout layout)
        {
            foreach (SiteCoord coord in Square(3))
            {
                Site site = streamer.Source.GetSite(Seed, coord);
                if (site.Interior.Layout == layout) yield return site;
            }
        }

        private List<Surface> InteriorSurfaces(InteriorLayout layout, Func<ConvexSolid, bool> match, string name)
        {
            var result = new List<Surface>();
            foreach (Site site in InteriorSites(layout))
            {
                for (int b = 1; b < Math.Min(site.Interior.BandCount, 30) && result.Count < 40; b++)
                {
                    InteriorBand band = site.Interior.PlanBand(b);
                    if (band.Connector < 0) continue;

                    foreach (ConvexSolid solid in InteriorSolids.Create(band))
                    {
                        if (match(solid)) result.Add(new Surface { Point = TopCenter(solid), Normal = TopNormal(solid), Name = $"{name} ({site} bant {b})" });
                    }
                }

                if (result.Count >= 40) break;
            }

            return result;
        }

        // Kök şaftın eğik korkulukları (dilimlerden sonra gelen, üstü eğik, basılamaz katılar).
        private List<Surface> WallRampRails()
        {
            var result = new List<Surface>();
            Shaft shaft = RootSite.Shaft;
            for (int i = shaft.Segments.Count; i < shaft.Solids.Count && result.Count < 12; i++)
            {
                ConvexSolid solid = shaft.Solids[i];
                double n = TopNormalY(solid);
                if (!solid.IsWalkable && n < 0.99 && n > 0.8) result.Add(new Surface { Point = TopCenter(solid), Normal = TopNormal(solid), Name = "duvar rampası korkuluğu" });
            }

            return result;
        }

        // Bir sahanlığın düz korkuluğu (en az 2.5 m); outward: şaftın ortasından duvara, yatay.
        private Surface FindClearRampRail(Shaft shaft, out Vector3 outward)
        {
            var center = new Vector3((float)shaft.Room.CenterXMeters, 0f, (float)shaft.Room.CenterZMeters);
            for (int i = shaft.Segments.Count; i < shaft.Solids.Count; i++)
            {
                ConvexSolid solid = shaft.Solids[i];
                if (solid.IsWalkable || TopNormalY(solid) < 0.999) continue;
                if (Math.Max(solid.Bounds.Max.X - solid.Bounds.Min.X, solid.Bounds.Max.Z - solid.Bounds.Min.Z) < 2.5) continue;

                Vector3 point = TopCenter(solid);
                if (point.y > ChunkStreamer3D.SpawnPosition.y - 3f) continue;

                Vector3 d = point - center;
                d.y = 0f;
                outward = d.normalized; // korkuluğun ortası kenarın ortasındadır: yön kenarın normalidir
                return new Surface { Point = point, Normal = Vector3.up, Name = "sahanlık korkuluğu" };
            }

            Assert.Fail("Sahanlık korkuluğu bulunamadı.");
            outward = default;
            return default;
        }

        private static bool IsDeckTop(ConvexSolid s) => s.IsWalkable && s.Role == SolidRole.Both && !s.IsDetail && TopNormalY(s) > 0.999 &&
                                                         s.Bounds.Max.X - s.Bounds.Min.X > 2.0 && s.Bounds.Max.Z - s.Bounds.Min.Z > 2.0;

        private static bool IsFlatRailTop(ConvexSolid s) => s.IsDetail && s.Role == SolidRole.Both && TopNormalY(s) > 0.999 &&
                                                             Math.Max(s.Bounds.Max.X - s.Bounds.Min.X, s.Bounds.Max.Z - s.Bounds.Min.Z) > 2.0;

        private static bool IsSlopedRailTop(ConvexSolid s) => s.IsDetail && s.Role == SolidRole.Both && TopNormalY(s) < 0.99 && TopNormalY(s) > 0.8;

        private static double TopNormalY(ConvexSolid s)
        {
            double best = -1.0;
            foreach (ConvexFace face in s.Faces) best = Math.Max(best, face.Normal.Y);
            return best;
        }

        private static Vector3 TopNormal(ConvexSolid s)
        {
            Vec3 best = default;
            foreach (ConvexFace face in s.Faces)
            {
                if (face.Normal.Y > best.Y) best = face.Normal;
            }

            return ToVector(best);
        }

        private static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // Kapsülün altındaki zemin bu yüzeyin üst yüzü mü: aynı normal, yüzey düzleminde.
        private void AssertOnSurface(in Surface surface)
        {
            Assert.IsTrue(Physics.Raycast(body.position, Vector3.down, out RaycastHit hit, 1.5f, LayerMask.GetMask("Default", "Ground"),
                QueryTriggerInteraction.Ignore), $"{surface.Name}: altında zemin yok ({body.position})");
            Assert.Less(Vector3.Angle(hit.normal, surface.Normal), 1f, $"{surface.Name}: altındaki yüzey başka ({hit.normal})");
            float plane = Vector3.Dot(hit.point - surface.Point, surface.Normal);
            Assert.AreEqual(0f, plane, 0.01f, $"{surface.Name}: altındaki yüzey bu katının üstü değil ({hit.point})");
        }

        private static Vector3 TopCenter(ConvexSolid s)
        {
            ConvexFace top = default;
            double best = -1.0;
            foreach (ConvexFace face in s.Faces)
            {
                if (face.Normal.Y <= best) continue;
                best = face.Normal.Y;
                top = face;
            }

            Vec3 sum = default;
            for (int k = 0; k < top.Count; k++) sum += top.Corner(k);
            return ToVector(sum * (1.0 / top.Count));
        }

        private static StairLine Line(in InteriorPiece piece, double cx, double cz, double ax, double az, ulong cellId, string name)
        {
            Vector3 World(double x, double z, double y) => new Vector3(
                (float)(cx + (x * ax - z * az) / 16.0), (float)(y / 16.0), (float)(cz + (x * az + z * ax) / 16.0));

            Point(piece, 0.0, 0.5, out double x0, out double z0);
            Point(piece, 1.0, 0.5, out double x1, out double z1);
            Point(piece, 0.5, 0.0, out double xa, out double za);
            Point(piece, 0.5, 1.0, out double xb, out double zb);
            Vector3 start = World(x0, z0, piece.YStart);
            Vector3 end = World(x1, z1, piece.YEnd);
            Vector3 across = World(xb, zb, 0) - World(xa, za, 0);
            bool descends = piece.YEnd < piece.YStart;
            Vector3 top = descends ? start : end;
            Vector3 bottom = descends ? end : start;
            Vector3 run = bottom - top;
            float vertical = -run.y;
            run.y = 0f;
            return new StairLine
            {
                Top = top,
                Bottom = bottom,
                Across = across.normalized,
                Width = across.magnitude,
                SlopeDegrees = Mathf.Atan2(vertical, run.magnitude) * Mathf.Rad2Deg,
                CellId = cellId,
                Name = name,
            };
        }

        private static void Point(in InteriorPiece piece, double t, double s, out double x, out double z)
        {
            switch (piece.Direction)
            {
                case 0: x = piece.X0 + (piece.X1 - piece.X0) * t; z = piece.Z0 + (piece.Z1 - piece.Z0) * s; break;
                case 2: x = piece.X1 - (piece.X1 - piece.X0) * t; z = piece.Z0 + (piece.Z1 - piece.Z0) * s; break;
                case 1: z = piece.Z0 + (piece.Z1 - piece.Z0) * t; x = piece.X0 + (piece.X1 - piece.X0) * s; break;
                default: z = piece.Z1 - (piece.Z1 - piece.Z0) * t; x = piece.X0 + (piece.X1 - piece.X0) * s; break;
            }
        }

        private static IEnumerable<SiteCoord> Square(int radius)
        {
            for (int z = -radius; z <= radius; z++)
            {
                for (int x = -radius; x <= radius; x++) yield return new SiteCoord(x, z);
            }
        }
    }
}
