using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Koridor biçimlerinde yürüyüş (DESIGN.md bölüm 25): kavisli dönüşün içinden, ortasından ve dışından, sekizgen ve tonoz
    /// koridorda ortadan ve alt eğime yaslanarak; 5 ve 7.5 m/sn, takılma ve düşme yok.
    /// </summary>
    public sealed class CorridorShapeWalkTests : StructureTestBase
    {
        private const int Openings = 500;
        private const int ArcSteps = 8;

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KavisliDonus_IkiHizda_TakilmadanGecilir()
        {
            yield return CreateWorld();
            var stats = new WalkStats();
            var seen = new Dictionary<int, int>();
            foreach (GrowthPiece piece in new List<GrowthPiece>(streamer.Growth.Ledger.Pieces))
            {
                if (!(piece.Shape is ModuleGrowthShape) || piece.ModulePlacement != null) continue;
                foreach (StructureCell cell in piece.Cells)
                {
                    if (!CorridorTurn.TryGet(cell.Rooms[0], out CorridorTurn turn) || !turn.IsCurved) continue;
                    seen.TryGetValue(turn.RadiusUnits, out int count);
                    if (count >= 2) continue;

                    seen[turn.RadiusUnits] = count + 1;
                    yield return Place(ToVector(turn.Middle(0.1)));
                    TestContext.WriteLine($"{cell}: r {turn.Radius} m, W {turn.Width} m, {ToVector(turn.Middle(0.5))}");
                    foreach (float speed in new[] { 5f, 7.5f })
                    {
                        foreach (double lane in new[] { turn.Radius + 0.75, turn.Radius + turn.Width * 0.5, turn.Radius + turn.Width - 0.75 })
                        {
                            for (int i = 0; i <= ArcSteps; i++) yield return WalkTo(ToVector(CorridorTurn.OnArc(turn.Center, turn.FaceA, turn.FaceB, lane, i / (double)ArcSteps)), speed, stats);
                            for (int i = ArcSteps; i >= 0; i--) yield return WalkTo(ToVector(CorridorTurn.OnArc(turn.Center, turn.FaceA, turn.FaceB, lane, i / (double)ArcSteps)), speed, stats);
                        }
                    }
                }
            }

            Check(stats);
            Assert.Greater(seen.Count, 0, "kavisli dönüş yok");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator SiginakKesiti_IkiHizda_TakilmadanGecilir([Values(CorridorProfile.Octagon, CorridorProfile.Vault)] CorridorProfile profile)
        {
            yield return CreateWorld();
            StructureCell best = null;
            float longest = 0f;
            var planner = new KitPlanner(new KitHistory(Seed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!(piece.Shape is ModuleGrowthShape shape) || shape.Profile != profile) continue;
                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    float size = Mathf.Max(room.HalfWidth, room.HalfDepth) / 8f;
                    if (CorridorTurn.TryGet(room, out _) || size <= longest || HasClutter(planner.Plan(cell))) continue;
                    (best, longest) = (cell, size);
                }
            }

            Assert.IsNotNull(best, $"{profile} koridor yok");
            PrismRoom r = best.Rooms[0];
            bool x = CorridorSolids.IsAlongX(r);
            Vector3 along = x ? Vector3.right : Vector3.forward, across = x ? Vector3.forward : Vector3.right;
            var middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters);
            float side = (x ? r.HalfDepth : r.HalfWidth) / 16f - 0.6f;
            Vector3 from = middle - along * (longest * 0.5f - 1.2f), to = middle + along * (longest * 0.5f - 1.2f);
            yield return Place(from);
            var stats = new WalkStats();
            foreach (float speed in new[] { 5f, 7.5f })
            {
                // Ortadan gidiş dönüş, sonra iki yanda alt eğime yaslanarak (son ikisi nişlerde duvara değer, nişten eğime girer).
                foreach (float lane in new[] { 0f, side, -side, side + 0.15f, -side - 0.15f })
                {
                    yield return WalkTo(from + across * lane, speed, stats);
                    yield return WalkTo(to + across * lane, speed, stats);
                    yield return WalkTo(from + across * lane, speed, stats);
                }
            }

            TestContext.WriteLine($"{best}: {longest:F0} m, {middle}");
            Check(stats);
        }

        // İtilebilir varil, koli vb. yolu keser; eşyalı koridoru KitWalkTests dener.
        private static bool HasClutter(KitPlan plan)
        {
            if (plan.Colliders.Count > 0) return true;
            foreach (KitPlacement p in plan.Placements) if (KitPlan.IsMovable(p.Part) || p.Part >= KitPart.Moloz_Yigin && p.Part <= KitPart.Yatak) return true;
            return false;
        }

        private static void Check(WalkStats stats)
        {
            TestContext.WriteLine($"{stats.Distance:F0} m, {stats.Steps} adım, havada {stats.Airborne}, en yüksek {stats.HighestGap:F2} m");
            Assert.Less(stats.HighestGap, 1.3f, "düşme ya da eğime tırmanma");
            Assert.AreEqual(0, stats.Airborne, "yerden kesildi");
        }

        private IEnumerator CreateWorld()
        {
            CreateStreamer(true, farRange: 512f, definition: WorldDefinition.Facility, modules: KitTestAssets.LoadLibrary(), kit: KitTestAssets.LoadKit());
            body.isKinematic = true;
            yield return WaitUntilIdle();

            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            yield return null;
        }

        private IEnumerator Place(Vector3 foot)
        {
            body.isKinematic = true;
            Vector3 position = foot + Vector3.up * Eye;
            body.position = position;
            streamer.TeleportTarget(position);
            yield return WaitUntilIdle();
            for (int i = 0; !streamer.IsKitIdle && i < 5000; i++) yield return null;
            for (int i = 0; i < 20; i++) yield return null;

            body.isKinematic = false;
            yield return new WaitForFixedUpdate();
            motor.GroundCheck();
        }
    }
}
