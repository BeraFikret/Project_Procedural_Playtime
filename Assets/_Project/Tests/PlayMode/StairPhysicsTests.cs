using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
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
    /// M6a kabul ölçütleri: 30 derecelik merdivende ve duvar rampasında CharacterMovement'ın kuralıyla (PlayerMotor)
    /// yürüme, durma, zıplama; collider'da basamak yüzü olmaması.
    /// </summary>
    public class StairPhysicsTests : StructureTestBase
    {
        private const float MinProgress = 0.9f;
        private const float MaxGap = 0.1f;
        private const float MaxDrift = 0.02f;
        private const float JumpTolerance = 0.1f;

        // Merdivenin dünyadaki orta çizgisi: üst uç (t = 0, ebeveyn), alt uç, eğim ve genişlik yönü.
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

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Merdiven_YurunurDurulurZiplanir_ColliderdaBasamakYok(
            [Values("Stairwell", "StairMaze")] string kind)
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            StairLine stair = kind == "Stairwell" ? FindStairwellFlight() : FindMazeStair();
            TestContext.WriteLine($"{stair.Name}: eğim {stair.SlopeDegrees:F1}°, {Vector3.Distance(stair.Top, stair.Bottom):F1} m, üst {stair.Top}, alt {stair.Bottom}");
            Assert.That(stair.SlopeDegrees, Is.InRange(25f, 32f), "30 derecelik merdiven");

            Vector3 above = stair.Top - stair.Down * 1.0f;
            Vector3 below = stair.Bottom + stair.Down * 1.0f;
            streamer.TeleportTarget(above + Vector3.up * (Eye + 0.05f));
            yield return WaitUntilIdle();
            yield return Settle();

            // Collider'da basamak yüzü yok: merdivenin her yerinde aşağı ışın eğik yüzeye çarpar.
            AssertNoStepFaces(stair);

            foreach (float speed in new[] { 5f, 7.5f })
            {
                var down = new StairWalk();
                yield return Walk(below, speed, down);
                var up = new StairWalk();
                yield return Walk(above, speed, up);
                TestContext.WriteLine($"{speed} m/sn: iniş {down}, çıkış {up}");
                Assert.AreEqual(0, down.Airborne + up.Airborne, $"{speed} m/sn: yer teması koptu");
                Assert.GreaterOrEqual(Mathf.Min(down.MinProgress, up.MinProgress), MinProgress, $"{speed} m/sn: ilerleme");
                Assert.LessOrEqual(Mathf.Max(down.MaxGap, up.MaxGap), MaxGap, $"{speed} m/sn: havalanma");
            }

            // Düz zeminde (üst sahanlık) zıplama yüksekliği.
            float flatJump = 0f;
            yield return Jump(h => flatJump = h);

            // Merdiven ortasında dur: 5 sn kayma yok, yerde, zıplama aynı.
            Vector3 middle = stair.At(0.5f, 0.5f);
            var toMiddle = new StairWalk();
            yield return Walk(middle, 5f, toMiddle);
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
            TestContext.WriteLine($"durma: 5 sn'de kayma {drift * 100f:F2} cm; zıplama düzde {flatJump:F3} m, merdivende {stairJump:F3} m");
            Assert.LessOrEqual(drift, MaxDrift, "dururken kayma");
            Assert.AreEqual(flatJump, stairJump, flatJump * JumpTolerance, "zıplama yüksekliği");

            ReportColliderTriangles(stair);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator DuvarRampasi_YerTemasiKopmaz([Values(5f, 7.5f)] float speed)
        {
            CreateStreamer(true);
            Time.timeScale = 4f;
            Shaft shaft = RootSite.Shaft;
            streamer.TeleportTarget(ToVector(shaft.GetLandingCenter(0)) + Vector3.up * (Eye + 0.05f));
            yield return WaitUntilIdle();
            yield return Settle();
            List<Vector3> path = RampPath(shaft, 0, 2);
            var down = new StairWalk();
            foreach (Vector3 point in path) yield return Walk(point, speed, down);
            var up = new StairWalk();
            for (int i = path.Count - 1; i >= 0; i--) yield return Walk(path[i], speed, up);
            TestContext.WriteLine($"{speed} m/sn duvar rampası: iniş {down}, çıkış {up}");
            Assert.AreEqual(0, down.Airborne + up.Airborne, "yer teması koptu");
            Assert.GreaterOrEqual(Mathf.Min(down.MinProgress, up.MinProgress), MinProgress, "ilerleme");
            Assert.LessOrEqual(Mathf.Max(down.MaxGap, up.MaxGap), MaxGap, "havalanma");
        }

        private sealed class StairWalk
        {
            public int Steps;
            public int Airborne;
            public float MinProgress = 1f;
            public float MaxGap;
            public Vector3 SlowestAt;
            public Vector3 SlowestNormal;

            public override string ToString() =>
                $"{Steps} adım, havada {Airborne}, en düşük ilerleme {MinProgress:P0} ({SlowestAt}, normal {SlowestNormal}), " +
                $"en çok boşluk {MaxGap:F3} m";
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
                    stats.SlowestNormal = motor.GroundNormal;
                }
            }

            Assert.Fail($"Hedefe varılamadı: {body.position} -> {goal}");
        }

        private object Stand()
        {
            motor.Step(Vector3.zero, 0f, false);
            return new WaitForFixedUpdate();
        }

        private IEnumerator Settle()
        {
            for (int i = 0; i < 30; i++) yield return Stand();
            motor.GroundCheck();
            Assert.IsTrue(motor.IsGrounded, $"başlangıçta yerde değil: {body.position}");
        }

        // Yerinde zıplar; tepe ile başlangıç arasındaki yükseklik farkını verir, yere inince biter.
        private IEnumerator Jump(Action<float> height)
        {
            motor.GroundCheck();
            Assert.IsTrue(motor.IsGrounded, "zıplamadan önce yerde");
            float start = body.position.y;
            float apex = start;
            motor.Step(Vector3.zero, 0f, false, true);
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

        private void AssertNoStepFaces(in StairLine stair)
        {
            int mask = LayerMask.GetMask("Ground");
            Vector3 axis = Vector3.Cross(Vector3.up, stair.Down);
            var expected = Quaternion.AngleAxis(stair.SlopeDegrees, axis) * Vector3.up;
            var fillet = Quaternion.AngleAxis(15f, axis) * Vector3.up;

            // Alçak uçtaki 15 derecelik geçiş kaması (InteriorSolids.AddFillet) eğik yüzeyin bu kadarını örter.
            float slope = Mathf.Tan(stair.SlopeDegrees * Mathf.Deg2Rad);
            float tan15 = Mathf.Tan(15f * Mathf.Deg2Rad);
            float filletRun = InteriorSolids.FilletUnits / 16f * tan15 / (slope - tan15);
            float run = Vector3.Distance(new Vector3(stair.Top.x, 0f, stair.Top.z), new Vector3(stair.Bottom.x, 0f, stair.Bottom.z));
            int rays = 0, filletRays = 0;
            for (float t = 0.02f; t <= 0.98f; t += 0.01f)
            {
                for (float s = 0.2f; s <= 0.8f; s += 0.15f)
                {
                    Vector3 surface = stair.At(t, s);
                    Assert.IsTrue(Physics.Raycast(surface + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1f, mask),
                        $"{stair.Name}: merdivende zemin yok ({t:F2}, {s:F2})");
                    rays++;
                    if ((1f - t) * run < filletRun + 0.02f)
                    {
                        // Geçişte: ya eğik yüzey ya kama; ikisi de basamak değil, yüzeyin en çok 0.14 m üstünde.
                        bool onFillet = Vector3.Angle(hit.normal, fillet) < 0.5f;
                        Assert.IsTrue(onFillet || Vector3.Angle(hit.normal, expected) < 0.5f, $"{stair.Name}: ({t:F2}, {s:F2}) geçişte {hit.normal}");
                        Assert.That(hit.point.y - surface.y, Is.InRange(-0.01f, 0.14f), $"{stair.Name}: ({t:F2}, {s:F2}) geçiş yüksekliği");
                        if (onFillet) filletRays++;
                        continue;
                    }

                    Assert.Less(Vector3.Angle(hit.normal, expected), 0.5f, $"{stair.Name}: ({t:F2}, {s:F2}) eğik yüzey değil: {hit.normal}");
                    Assert.AreEqual(surface.y, hit.point.y, 0.01f, $"{stair.Name}: ({t:F2}, {s:F2}) yüzey yüksekliği");
                }
            }

            Assert.Greater(filletRays, 0, "alçak uçta geçiş kaması");
            TestContext.WriteLine($"{stair.Name}: {rays} ışın, hepsi eğik çarpışma yüzeyinde ({filletRays} tanesi alt geçiş kamasında)");
        }

        // Merdivene (± 4 m) değen parçaların collider ve çizim üçgenleri.
        private void ReportColliderTriangles(in StairLine stair)
        {
            int walls = 0, ground = 0, drawn = 0, split = 0, parts = 0;
            ulong cellId = stair.CellId;
            string name = stair.Name;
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
                        if (!streamer.TryGetPartView(new CellPart(new Chunk3Coord(x, y, z), cellId), out ChunkView3D view)) continue;

                        parts++;
                        if (view.IsSplit) split++;
                        if (view.HasWalls) walls += view.WallCollider.sharedMesh.triangles.Length / 3;
                        if (view.HasPlates) ground += view.PlateCollider.sharedMesh.triangles.Length / 3;
                        drawn += (view.WallMesh.triangles.Length + view.PlateMesh.triangles.Length) / 3;
                    }
                }
            }

            TestContext.WriteLine($"{name}: {parts} parça ({split} ayrışık); collider üçgeni duvar {walls} + Ground {ground}, çizilen {drawn}");
            Assert.Greater(split, 0, "merdivenli parça ayrışmalı");
        }

        // Bir merdiven boşluğunun ilk kolu (üst sahanlıktan aşağı).
        private StairLine FindStairwellFlight()
        {
            foreach (SiteCoord coord in Square(3))
            {
                Site site = streamer.Source.GetSite(Seed, coord);
                foreach (StairwellChain chain in site.Stairwells)
                {
                    Stairwell well = chain.Stairwell;
                    foreach (InteriorPiece piece in well.Pieces)
                    {
                        if (piece.Kind != InteriorPieceKind.Stair) continue;
                        return Line(piece, well.OriginX, well.OriginZ, well.AxisX, well.AxisZ, well.Id, $"{site} merdiven boşluğu {well.Id}");
                    }
                }
            }

            Assert.Fail("Merdiven boşluğu bulunamadı.");
            return default;
        }

        // Orta boy StairMaze şaftında, iki ucu plakaya bağlı en uzun inen merdiven.
        private StairLine FindMazeStair()
        {
            foreach (SiteCoord coord in Square(3))
            {
                Site site = streamer.Source.GetSite(Seed, coord);
                if (site.Shape.Size != ShaftSize.Medium || site.Interior.Layout != InteriorLayout.StairMaze) continue;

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

        // Parça çerçevesinden (1/16 m) dünyaya; +Z, +X'in saat yönü tersine dönmüşüdür (InteriorSolids ile aynı).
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

            // Üst uç her zaman Top olsun.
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
