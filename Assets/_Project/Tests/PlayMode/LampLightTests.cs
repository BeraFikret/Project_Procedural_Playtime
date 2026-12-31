using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Lamba ışıkları (DESIGN.md bölüm 21): gölge bütçesi, süre, bellek ve kapalı kapının arkası.</summary>
    public sealed class LampLightTests : StructureTestBase
    {
        private const int Openings = 400;
        private const float LimitMs = 0.3f;
        private const int MeasureRuns = 3;

        private readonly List<ulong> lit = new List<ulong>();
        private readonly List<float> samples = new List<float>();
        private Light[] lights;
        private int mostShadowed;

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Isiklar_GolgeliOnAltiyiGecmez_SureVeBellek()
        {
            yield return CreateWorld(true);
            StructureCell cell = LongestCorridor(5, 4);
            yield return Enter(cell);
            lights = streamer.GetComponentsInChildren<Light>(true);
            Assert.Greater(streamer.ShadowedLampCount, 0, "gölgeli ışık yok");
            CorridorLine(cell, out Vector3 start, out Vector3 along, out _, out float length);
            var stats = new WalkStats { OnStep = Sample };
            var worst = new List<float>();
            yield return WalkTo(start + along * (length - 2f), 7.5f, stats);
            yield return WalkTo(start + along * 2f, 7.5f, stats);
            for (int run = 0; run < MeasureRuns; run++)
            {
                samples.Clear();
                yield return WalkTo(start + along * (length - 2f), 7.5f, stats);
                yield return WalkTo(start + along * 2f, 7.5f, stats);
                if (run == 0)
                {
                    for (int i = 0; i < cell.Portals.Count; i++)
                    {
                        cell = streamer.CurrentCell(cell);
                        if (!streamer.TryGetDoor(cell.Portals[i].DoorId, out DoorView door) || !streamer.TryToggleDoor(door)) continue;
                        for (int k = 0; k < 60; k++)
                        {
                            yield return null;
                            Sample();
                        }
                    }
                }

                samples.Sort();
                worst.Add(samples[samples.Count - 1]);
                TestContext.WriteLine($"{run + 1}. ölçüm: {samples.Count} kare, ortanca {samples[samples.Count / 2]:F3} ms, p99 {samples[samples.Count * 99 / 100]:F3} ms, en uzun {worst[run]:F3} ms; " +
                    $"en çok {mostShadowed} gölgeli, şimdi {streamer.ShadowedLampCount} + {streamer.UnshadowedLampCount}");
            }

            // Uzak yerlere ışınlanırken de sınır aşılmaz.
            var random = new System.Random(5);
            IReadOnlyList<GrowthPiece> pieces = streamer.Growth.Ledger.Pieces;
            for (int i = 0; i < 25; i++)
            {
                PrismRoom room = pieces[random.Next(pieces.Count)].Cells[0].Rooms[0];
                streamer.TeleportTarget(new Vector3((float)room.CenterXMeters, (float)room.FloorYMeters + 1.6f, (float)room.CenterZMeters));
                for (int k = 0; k < 40; k++)
                {
                    yield return null;
                    Sample();
                }
            }

            yield return Place(start + along * 2f);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(() => streamer.TickLamps(0.016f), Is.Not.AllocatingGCMemory());
            Assert.LessOrEqual(mostShadowed, 16);
            worst.Sort();
            Assert.LessOrEqual(worst[MeasureRuns / 2], LimitMs, "ışık yöneticisinin en uzun karesi (üç ölçümün ortancası)");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KapaliKapininArkasindakiLamba_IsikVermez_AcilincaVerir()
        {
            yield return CreateWorld(false);
            StructureCell cell = LongestCorridor(5, 4);
            yield return Enter(cell);
            int checkedDoors = 0;
            for (int i = 0; i < cell.Portals.Count && checkedDoors < 3; i++)
            {
                cell = streamer.CurrentCell(cell);
                CellPortal portal = cell.Portals[i];
                if (!streamer.TryGetDoor(portal.DoorId, out DoorView door) || door.State != DoorState.Closed) continue;

                yield return Place(new Vector3(door.Center.x, (float)cell.Rooms[0].FloorYMeters, door.Center.z) + Inward(cell, door) * 1.5f);
                if (!streamer.TryToggleDoor(door)) continue;
                int frames = 0;
                while (door.State == DoorState.Closed && frames++ < 2000) yield return null;
                if (door.State == DoorState.Closed || !streamer.Growth.Ledger.TryGetEntry(portal.DoorId, out LedgerEntry entry)) continue;

                ulong behind = streamer.Growth.Ledger.CellBehind(entry, cell.Id);
                if (!streamer.TryGetKitPlan(behind, out KitPlan plan) || !HasGlowing(plan)) continue;

                yield return Settle();
                CollectLit();
                Assert.Contains(behind, lit, "açık kapının arkasındaki lamba ışık vermiyor");
                Assert.IsTrue(streamer.TryToggleDoor(door), "kapı kapanmadı");
                frames = 0;
                while (door.State != DoorState.Closed && frames++ < 2000) yield return null;
                yield return Settle();
                CollectLit();
                foreach (ulong id in lit) Assert.AreEqual(CellTier.Rendered, streamer.GetTier(id), "görünmeyen hücrenin lambası yanıyor");
                Assert.IsFalse(lit.Contains(behind), "kapalı kapının arkasındaki lamba ışık veriyor");
                Assert.IsTrue(lit.Contains(cell.Id), "koridorun kendi lambası yanmıyor");
                checkedDoors++;
            }

            Assert.Greater(checkedDoors, 0, "denenen kapı yok");
            streamer.IsLampLit = false;
            yield return Settle();
            Assert.AreEqual(0, streamer.ShadowedLampCount + streamer.UnshadowedLampCount, "L kapatınca ışık kalmamalı");
        }

        private void Sample()
        {
            samples.Add(streamer.LastLampMs);
            int count = 0;
            foreach (Light light in lights) if (light.isActiveAndEnabled && light.shadows != LightShadows.None) count++;
            mostShadowed = Mathf.Max(mostShadowed, count);
        }

        private void CollectLit()
        {
            lit.Clear();
            streamer.CollectLitLampCells(lit);
        }

        private static IEnumerator Settle()
        {
            float until = Time.time + 1.5f;
            while (Time.time < until) yield return null;
        }

        private static bool HasGlowing(KitPlan plan)
        {
            foreach (KitLamp lamp in plan.Lamps) if (lamp.IsGlowing) return true;
            return false;
        }

        private static Vector3 Inward(StructureCell cell, DoorView door)
        {
            PrismRoom room = cell.Rooms[0];
            Vector3 d = new Vector3((float)room.CenterXMeters, 0f, (float)room.CenterZMeters) - new Vector3(door.Center.x, 0f, door.Center.z);
            // Kapının durduğu duvar: merkeze uzaklığı yarı ene eşit olan eksen.
            bool onX = Mathf.Abs(Mathf.Abs(d.x) - room.HalfWidth / 16f) < Mathf.Abs(Mathf.Abs(d.z) - room.HalfDepth / 16f);
            return onX ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
        }

        private IEnumerator CreateWorld(bool withBody)
        {
            CreateStreamer(withBody, farRange: 512f, definition: WorldDefinition.Facility, modules: KitTestAssets.LoadLibrary(), kit: KitTestAssets.LoadKit());
            if (withBody) body.isKinematic = true;
            yield return WaitUntilIdle();

            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            yield return null;
        }

        private IEnumerator WaitUntilKitIdle()
        {
            int frames = 0;
            while (!streamer.IsKitIdle)
            {
                yield return null;
                Assert.Less(++frames, 5000, "Kit bitmiyor.");
            }

            yield return null;
        }

        private IEnumerator Enter(StructureCell cell)
        {
            CorridorLine(cell, out Vector3 start, out Vector3 along, out _, out _);
            yield return Place(start + along * 1.5f);
        }

        private IEnumerator Place(Vector3 foot)
        {
            Vector3 position = foot + Vector3.up * Eye;
            if (body != null) body.position = position;
            streamer.TeleportTarget(position);
            yield return WaitUntilIdle();
            yield return WaitUntilKitIdle();
            for (int i = 0; i < 20; i++) yield return null;
            if (body == null) yield break;

            body.isKinematic = false;
            yield return new WaitForFixedUpdate();
            motor.GroundCheck();
        }

        private StructureCell LongestCorridor(int width, int height)
        {
            StructureCell best = null;
            int bestLength = 0;
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!(piece.Shape is ModuleGrowthShape) || piece.ModulePlacement != null) continue;
                if (!streamer.Growth.Ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info)) continue;
                if (info.Kind != FacilityPieceKind.MainCorridor && info.Kind != FacilityPieceKind.SideCorridor) continue;

                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    int across = Mathf.Min(room.HalfWidth, room.HalfDepth) * 2, length = Mathf.Max(room.HalfWidth, room.HalfDepth) * 2;
                    if (across != width * 16 || room.Height != height * 16 || length <= bestLength) continue;

                    best = cell;
                    bestLength = length;
                }
            }

            Assert.IsNotNull(best, $"{width} x {height} m koridor yok");
            return best;
        }

        // Koridorun orta çizgisi: uç duvardan başlar.
        private static void CorridorLine(StructureCell cell, out Vector3 start, out Vector3 along, out Vector3 across, out float length)
        {
            PrismRoom room = cell.Rooms[0];
            bool x = room.HalfWidth >= room.HalfDepth;
            along = x ? Vector3.right : Vector3.forward;
            across = x ? Vector3.forward : Vector3.right;
            length = (x ? room.HalfWidth : room.HalfDepth) / 8f;
            start = new Vector3((float)room.CenterXMeters, (float)room.FloorYMeters, (float)room.CenterZMeters) - along * (length * 0.5f);
        }
    }
}
