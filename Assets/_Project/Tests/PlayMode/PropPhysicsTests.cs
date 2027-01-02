using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Oynar eşya (DESIGN.md bölüm 23): yaklaşınca fizik, 5 sn içinde uyku, düşen eşya yok, son duruşun hatırlanması,
    /// geçilemeyen yıkıntı, "az önce biri geçti" olayı.
    /// </summary>
    public sealed class PropPhysicsTests : StructureTestBase
    {
        private const float PhysicsLimitMs = 1.5f;

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Yaklasinca_KipirdarVeUyur_DusmezVeHatirlanir([Values(Seed, 2024, 99)] int seed)
        {
            yield return CreateWorld(seed);
            StructureCell cell = Most(plan => Movables(plan));
            PrismRoom room = cell.Rooms[0];
            Vector3 middle = Middle(room), along = Along(room);
            float half = Mathf.Max(room.HalfWidth, room.HalfDepth) / 16f;
            using (ProfilerRecorder physics = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate", 1))
            {
                yield return Place(middle + Vector3.up * Eye);
                int most = 0, frames = 0;
                float worst = 0f, sum = 0f, asleepAt = -1f, start = Time.time;
                while (Time.time - start < 7f)
                {
                    yield return null;
                    most = Mathf.Max(most, streamer.AwakePropCount);
                    float ms = physics.LastValue / 1e6f + streamer.LastPropMs;
                    if (streamer.AwakePropCount > 0)
                    {
                        sum += ms;
                        frames++;
                        worst = Mathf.Max(worst, ms);
                    }

                    if (most > 0 && streamer.AwakePropCount == 0 && asleepAt < 0f) asleepAt = Time.time - start;
                    if (streamer.AwakePropCount > 0) asleepAt = -1f;
                    Assert.LessOrEqual(streamer.AwakePropCount, KitPropSet.MaxAwake);
                }

                TestContext.WriteLine($"{cell}: {streamer.Props.BodyCount} gövde, en çok {most} uyanık, {asleepAt:F1} sn'de uyudu; fizik + eşya ortalama {sum / Mathf.Max(1, frames):F2} ms, en uzun {worst:F2} ms");
                Assert.Greater(most, 0, "hiçbir eşya kıpırdamadı");
                Assert.That(asleepAt, Is.InRange(0f, 5.6f), "5 sn içinde uyumalı");
                Assert.LessOrEqual(sum / Mathf.Max(1, frames), PhysicsLimitMs, "fizik uyanıkken ana iş parçacığı");
            }

            // Hiçbiri zeminden ya da duvardan çıkmadı.
            var poses = new Dictionary<ulong, Vector3>();
            foreach (KitPropBody body in streamer.Props.Bodies)
            {
                Vector3 at = body.Prop.Position;
                if (body.Prop.CellId != cell.Id) continue;
                Vector3 off = at - middle;
                Assert.Greater(off.y, -0.15f, $"{body.Prop.Part} zeminden düştü");
                Assert.Less(Mathf.Abs(Vector3.Dot(off, along)), half + 0.5f, $"{body.Prop.Part} duvardan çıktı");
                Assert.Less((off - along * Vector3.Dot(off, along)).magnitude, Mathf.Min(room.HalfWidth, room.HalfDepth) / 16f + 1f, $"{body.Prop.Part} duvardan çıktı");
                poses[body.Prop.Id] = at;
            }

            // Uzaklaşıp dönünce aynı yerde.
            yield return Place(ChunkStreamer3D.SpawnPosition);
            Assert.AreEqual(0, CountIn(cell.Id));
            yield return Place(middle + Vector3.up * Eye);
            for (float until = Time.time + 1f; Time.time < until;) yield return null;
            int same = 0;
            foreach (KitPropBody body in streamer.Props.Bodies)
            {
                if (!poses.TryGetValue(body.Prop.Id, out Vector3 old)) continue;
                Assert.Less(Vector3.Distance(old, body.Prop.Position), 0.05f, $"{body.Prop.Part} yerinde değil");
                same++;
            }

            Assert.Greater(same, 0);
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Yikinti_Gecilemez()
        {
            yield return CreateWorld(Seed, 2000);
            StructureCell cell = Most(plan =>
            {
                foreach (KitPlacement p in plan.Placements) if (p.Part >= KitPart.Cokme_3x3 && p.Part <= KitPart.Cokme_5x4) return 1;
                return 0;
            });
            Vector3 along = Along(cell.Rooms[0]), middle = Middle(cell.Rooms[0]), pile = Vector3.zero;
            foreach (KitPlacement p in Planner().Plan(cell).Placements) if (p.Part >= KitPart.Cokme_3x3 && p.Part <= KitPart.Cokme_5x4) pile = ToVector(p.Position);
            if (Vector3.Dot(middle - pile, along) < 0f) along = -along;
            Vector3 across = Vector3.Cross(Vector3.up, along);
            for (int lane = -1; lane <= 1; lane++)
            {
                yield return Place(pile + along * 4.5f + across * lane + Vector3.up * Eye);
                body.isKinematic = false;
                for (int i = 0; i < 300; i++)
                {
                    // Oyuncu yığına koşar ve zıplar.
                    Vector3 v = -along * 7.5f;
                    v.y = i % 50 == 0 ? 6f : body.linearVelocity.y;
                    body.linearVelocity = v;
                    yield return new WaitForFixedUpdate();
                }

                Assert.Greater(Vector3.Dot(body.position - pile, along), 1.5f, $"yığın geçildi (şerit {lane})");
                body.isKinematic = true;
            }
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Merdivende_BirEsyaDuser_BirKez()
        {
            yield return CreateWorld(Seed);
            streamer.Props.Events.IsForced = true;
            GrowthPiece piece = null;
            foreach (GrowthPiece p in streamer.Growth.Ledger.Pieces) if (p.Shape is StairwellGrowthShape s && s.Flights >= 4 && s.Width != s.Length) piece = p;
            Assert.IsNotNull(piece, "merdiven yok");
            Stairwell well = piece.CreateStairwell();
            int level = well.Flights - 1;
            yield return Place(new Vector3((float)(well.OriginX + (20 * well.AxisX - 16 * well.AxisZ) / 16.0), well.LandingY(level) / 16f + Eye, (float)(well.OriginZ + (20 * well.AxisZ + 16 * well.AxisX) / 16.0)));
            for (float until = Time.time + 20f; Time.time < until && streamer.Props.Events.Count == 0;) yield return null;
            Assert.AreEqual(1, streamer.Props.Events.Count, "olay olmadı");
            KitProp prop = streamer.Props.Events.Last;
            float from = prop.Position.y;
            for (float until = Time.time + 6f; Time.time < until;) yield return null;
            TestContext.WriteLine($"{prop.Part}: {from:F1} m -> {prop.Position.y:F1} m");
            Assert.Less(prop.Position.y, from - 0.4f, "düşmedi");
            Assert.Greater(prop.Position.y, well.LandingY(well.Flights) / 16f - 0.5f, "merdivenin altından çıktı");
            Assert.AreEqual(1, streamer.Props.Events.Count, "aynı yerde ikinci kez");
        }

        // Küçük moloz ve beton parçası oyuncuyu durdurmaz ve kaldırmaz; aynı gövde sonra koli olunca yine çarpar.
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator MolozVeBeton_OyuncuyuDurdurmaz_KoliCarpar()
        {
            yield return CreateWorld(Seed);
            StructureCell cell = Most(plan => plan.Placements.Count == 0 ? 0 : System.Math.Max(0, CleanPile(plan, out _) ? 1 : 0));
            CleanPile(Planner().Plan(cell), out KitPlacement pile);
            PrismRoom room = cell.Rooms[0];
            Vector3 along = Along(room), middle = Middle(room), across = Vector3.Cross(Vector3.up, along), at = ToVector(pile.Position);
            float half = Mathf.Min(room.HalfWidth, room.HalfDepth) / 16f, lane = Mathf.Clamp(Vector3.Dot(at - middle, across), 0.8f - half, half - 0.8f);
            Vector3 over = middle + along * Vector3.Dot(at - middle, along) + across * lane;
            yield return Cross(over, along, "moloz yığını");

            // Koridorun aynı yerinde, oyuncunun yolunda bir beton parçası.
            CapsuleCollider capsule = targetObject.GetComponent<CapsuleCollider>();
            var root = new GameObject("Deneme");
            try
            {
                var pooled = new KitPropBody(root.transform);
                Bounds beton = KitTestAssets.LoadKit().SolidBoundsOf(KitPart.Beton_Parca), box = KitTestAssets.LoadKit().SolidBoundsOf(KitPart.Koli);
                var players = new Collider[] { capsule };
                pooled.Begin(new KitProp(1UL, KitPart.Beton_Parca, cell.Id, Matrix4x4.Translate(over)), beton, null, 20f, players);
                Physics.SyncTransforms();
                yield return Cross(over, along, "beton parçası");
                Assert.Less(Vector3.Distance(pooled.Position, over), 0.05f, "oyuncu betonu itti");

                // Noclip çarpışmayı kapatıp açar; ayar kalmalı.
                body.detectCollisions = false;
                yield return new WaitForFixedUpdate();
                body.detectCollisions = true;
                yield return Cross(over, along, "beton parçası (noclip sonrası)");

                // Beton zemine çarpar: 0.5 m'den bırakılınca zeminde durur.
                pooled.End();
                pooled.Begin(new KitProp(2UL, KitPart.Beton_Parca, cell.Id, Matrix4x4.Translate(over + Vector3.up * 0.5f)), beton, null, 20f, players);
                pooled.Push(Vector3.down * 0.1f, Vector3.zero);
                for (float until = Time.time + 2f; Time.time < until;) yield return null;
                Assert.That(pooled.Position.y, Is.EqualTo(over.y).Within(0.05f), "beton zeminde durmadı");

                pooled.End();
                // Kısa kenarı oyuncuya: uzun kenarından itilen koli devrilir, koridorun yönü sonucu değiştirmesin.
                pooled.Begin(new KitProp(3UL, KitPart.Koli, cell.Id, Matrix4x4.TRS(over, Quaternion.LookRotation(along), Vector3.one)), box, null, 4f, players);
                Physics.SyncTransforms();
                body.position = over - along * 1.3f + Vector3.up * Eye;
                body.isKinematic = false;
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < 25; i++)
                {
                    motor.Step(along, 5f, false);
                    yield return new WaitForFixedUpdate();
                }

                Assert.Greater(Vector3.Dot(pooled.Position - over, along), 0.3f, "koli itilmedi: oyuncuyla çarpışma geri açılmadı");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        // Yığının üstünden iki yöne düz yürür; takılma WalkTo'da yakalanır, yükseklik burada.
        private IEnumerator Cross(Vector3 over, Vector3 along, string what)
        {
            body.isKinematic = true;
            yield return Place(over - along * 1.4f + Vector3.up * Eye);
            body.isKinematic = false;
            for (int i = 0; i < 10; i++)
            {
                motor.Step(Vector3.zero, 0f, false);
                yield return new WaitForFixedUpdate();
            }

            float from = body.position.y, most = 0f;
            var stats = new WalkStats { OnStep = () => most = Mathf.Max(most, Mathf.Abs(body.position.y - from)) };
            yield return WalkTo(over + along * 1.4f, 5f, stats);
            yield return WalkTo(over - along * 1.4f, 5f, stats);
            TestContext.WriteLine($"{what}: {stats.Steps} adım, yükseklik farkı en çok {most * 100f:F2} cm");
            Assert.Less(most, 0.02f, $"{what} oyuncuyu kaldırdı");
            Assert.AreEqual(0, stats.Airborne);
        }

        // Çevresinde başka eşya ve kutu olmayan moloz yığını.
        private static bool CleanPile(KitPlan plan, out KitPlacement pile)
        {
            pile = default;
            foreach (KitPlacement p in plan.Placements)
            {
                if (p.Part != KitPart.Moloz_Yigin) continue;

                bool isClean = true;
                Vector3 at = ToVector(p.Position);
                foreach (KitPlacement o in plan.Placements)
                {
                    bool isItem = KitPlan.IsMovable(o.Part) || o.Part == KitPart.Masa || o.Part == KitPart.Masa_Yigin || o.Part == KitPart.Yatak || o.Part >= KitPart.Cokme_3x3 && o.Part <= KitPart.Cokme_5x4 || o.Part == KitPart.Ray_Duz;
                    if (isItem && Vector3.Distance(ToVector(o.Position), at) < 3.5f) isClean = false;
                }

                if (!isClean) continue;
                pile = p;
                return true;
            }

            return false;
        }

        // Projektörün kutusu kablosuzdur: dört duruşta da zeminde başlar, uyanınca düşmez ve sıçramaz.
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Projektor_DortDurustaYerindeDurur([Values(KitMount.Upright, KitMount.Back, KitMount.Side, KitMount.Flipped)] KitMount mount)
        {
            yield return CreateWorld(Seed);
            Bounds solid = KitTestAssets.LoadKit().SolidBoundsOf(KitPart.Projektor);
            var local = new Core.Geometry.Aabb(new Core.Geometry.Vec3(solid.min.x, solid.min.y, solid.min.z), new Core.Geometry.Vec3(solid.max.x, solid.max.y, solid.max.z));
            StructureCell cell = Most(plan => Movables(plan) == 0 && plan.Lamps.Count > 2 ? plan.Lamps.Count : 0);
            Vector3 floor = Middle(cell.Rooms[0]);
            yield return Place(floor + Along(cell.Rooms[0]) * 3f + Vector3.up * Eye);

            // Plandaki yükseklik KitDecorTests'te denetlenir; burada kutu zemine 1 cm kala başlar.
            var placement = new KitPlacement(KitPart.Projektor, default, 1, mount: mount);
            Vector3 at = floor + Vector3.up * (0.01f - (float)placement.BoundsOf(local).Min.Y);
            Matrix4x4 pose = Matrix4x4.Translate(at) * KitViewSet.MatrixOf(placement);
            var root = new GameObject("Deneme");
            try
            {
                var pooled = new KitPropBody(root.transform);
                pooled.Begin(new KitProp(1UL, KitPart.Projektor, cell.Id, pose), solid, null, 7f, new Collider[] { targetObject.GetComponent<CapsuleCollider>() });
                Physics.SyncTransforms();
                pooled.Push(Vector3.zero, Vector3.zero);
                float low = at.y, high = at.y;
                for (float until = Time.time + 2f; Time.time < until;)
                {
                    yield return new WaitForFixedUpdate();
                    low = Mathf.Min(low, pooled.Position.y);
                    high = Mathf.Max(high, pooled.Position.y);
                }

                TestContext.WriteLine($"{mount}: {(low - at.y) * 100f:F1} .. {(high - at.y) * 100f:F1} cm");
                Assert.Greater(low - at.y, -0.1f, "düştü");
                Assert.Less(high - at.y, 0.1f, "sıçradı");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        private int CountIn(ulong cellId)
        {
            int count = 0;
            foreach (KitPropBody body in streamer.Props.Bodies) if (body.Prop.CellId == cellId) count++;
            return count;
        }

        private static int Movables(KitPlan plan)
        {
            int count = 0;
            foreach (KitPlacement p in plan.Placements) if (KitPlan.IsMovable(p.Part)) count++;
            return count;
        }

        private KitPlanner Planner() => new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));

        private StructureCell Most(System.Func<KitPlan, int> score)
        {
            KitPlanner planner = Planner();
            StructureCell best = null;
            int most = 0;
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!(piece.Shape is ModuleGrowthShape) || piece.ModulePlacement != null) continue;
                foreach (StructureCell cell in piece.Cells)
                {
                    int here = score(planner.Plan(cell));
                    if (here > most) (best, most) = (cell, here);
                }
            }

            Assert.IsNotNull(best, "uygun hücre yok");
            return best;
        }

        private static Vector3 Along(in PrismRoom r) => r.HalfWidth >= r.HalfDepth ? Vector3.right : Vector3.forward;
        private static Vector3 Middle(in PrismRoom r) => new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters);

        private IEnumerator CreateWorld(int seed, int openings = 400)
        {
            CreateStreamer(true, definition: WorldDefinition.Facility, seed: seed, modules: KitTestAssets.LoadLibrary(), kit: KitTestAssets.LoadKit());
            body.isKinematic = true;
            yield return WaitUntilIdle();
            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            yield return null;
        }

        private IEnumerator Place(Vector3 position)
        {
            body.position = position;
            targetObject.transform.position = position;
            streamer.TeleportTarget(position);
            yield return WaitUntilIdle();
            int frames = 0;
            while (!streamer.IsKitIdle && frames++ < 5000) yield return null;
        }
    }
}
