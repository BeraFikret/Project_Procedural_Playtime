using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Lamba ışığının görüntüleri (DESIGN.md bölüm 21), gerçek sahnede. Yalnızca PPP_SCREENSHOTS varken ve grafikli;
    /// Masaüstü/PPP-Screenshots/Isik'e yazar.
    /// </summary>
    public sealed class LightingScreenshots : SceneShotBase
    {
        private const float DarkRadius = 9f;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator IsikGoruntuleri()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Isik");

            yield return Corridor("1-halka-acik", FacilityPieceKind.SideCorridor, FacilityCatalog.HalkaAcik, 1.6f);
            yield return Corridor("2-ust-duzey", FacilityPieceKind.SideCorridor, FacilityCatalog.UstDuzey, 1.6f);
            yield return Corridor("3-personel", FacilityPieceKind.SideCorridor, FacilityCatalog.Personel, 1.6f);
            yield return Corridor("4-lojistik", FacilityPieceKind.SideCorridor, FacilityCatalog.Lojistik, 1.6f);
            yield return Corridor("5-gizli", FacilityPieceKind.SideCorridor, FacilityCatalog.Gizli, 1.6f);
            yield return Corridor("6-eski-tesis", FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f);
            yield return Corridor("7-ana-koridor", FacilityPieceKind.MainCorridor, null, 1.6f);
            yield return LightThroughDoor("8-kapi-araligi");

            Stairwell stairs = Find(p => p.Shape is StairwellGrowthShape s && s.Width < s.Length).CreateStairwell();
            yield return Capture(In(stairs, stairs.Length - 12, 80, stairs.TopY - stairs.Rise + 28), In(stairs, 60, 16, stairs.TopY - 10), "9-merdiven-ici");
            Stairwell shaft = Find(p => p.Shape is StairwellGrowthShape s && s.Width == s.Length).CreateStairwell();
            yield return Capture(In(shaft, 36, 170, shaft.TopY + 30), In(shaft, 110, 70, shaft.TopY - 3 * shaft.Rise), "10-kare-saft-yukaridan");

            Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            PrismRoom leg = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0].Rooms[0];
            Vector3 at = player.transform.position + Vector3.up;
            yield return Capture(at, new Vector3((float)leg.CenterXMeters, at.y - 25f, (float)leg.CenterZMeters), "11-ayak");
            TestContext.WriteLine($"Görüntüler: {folder}");
        }

        // Yanan lambası olan odanın kapısı, çevresi karanlık bir koridora açılır; koridordan bakılır.
        private IEnumerator LightThroughDoor(string name)
        {
            var planner = new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            WorldLedger ledger = streamer.Growth.Ledger;
            var candidates = new List<(StructureCell Cell, int Portal)>();
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != FacilityPieceKind.SideCorridor) continue;

                foreach (StructureCell cell in piece.Cells)
                {
                    for (int i = 0; i < cell.Portals.Count; i++)
                    {
                        if (!ledger.TryGetEntry(cell.Portals[i].DoorId, out LedgerEntry entry)) continue;
                        ulong behind = ledger.CellBehind(entry, cell.Id);
                        if (!ledger.TryGetPiece(behind, out GrowthPiece room) || room.Index == piece.Index) continue;
                        foreach (StructureCell c in room.Cells)
                        {
                            if (c.Id == behind && c.Kind != CellKind.Stairwell && Glowing(planner.Plan(c), Vector3.zero, float.MaxValue)) candidates.Add((cell, i));
                        }
                    }
                }
            }

            foreach ((StructureCell cell, int index) in candidates)
            {
                PrismRoom r = cell.Rooms[0];
                if (Glowing(planner.Plan(cell), Vector3.zero, float.MaxValue) && 2 * Mathf.Max(r.HalfWidth, r.HalfDepth) < 16 * 14) continue;

                var middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters + 1.6f, (float)r.CenterZMeters);
                player.transform.position = middle;
                if (player.TryGetComponent(out Rigidbody body)) body.position = middle;
                yield return null;
                for (int k = 0; k < 5000 && (!streamer.IsIdle || !streamer.IsKitIdle); k++) yield return null;
                if (!streamer.TryGetDoor(cell.Portals[index].DoorId, out DoorView door) || Glowing(planner.Plan(cell), door.Center, DarkRadius)) continue;

                bool x = r.HalfWidth >= r.HalfDepth;
                Vector3 along = x ? Vector3.right : Vector3.forward;
                float side = Vector3.Dot(middle - door.Center, along) >= 0f ? 1f : -1f;
                Vector3 onAxis = middle + along * Vector3.Dot(door.Center - middle, along);
                if (Vector3.Distance(new Vector3(onAxis.x, 0f, onAxis.z), new Vector3(door.Center.x, 0f, door.Center.z)) > 4f) continue; // Uç kapısı değil, yan kapı.

                Vector3 eye = onAxis + along * side * 5f;
                yield return LookFrom(eye, onAxis);
                if (door.State == DoorState.Closed && !streamer.TryToggleDoor(door)) continue;
                for (int k = 0; k < 2000 && door.State != DoorState.Open; k++) yield return null;
                if (door.State != DoorState.Open) continue;

                yield return Capture(eye, onAxis + Vector3.down * 0.4f, name);
                TestContext.WriteLine($"  {cell}, kapı {door.Center}");
                yield break;
            }

            TestContext.WriteLine($"{name}: uygun kapı bulunamadı ({candidates.Count} aday)");
        }

        private static bool Glowing(KitPlan plan, Vector3 near, float range)
        {
            foreach (KitLamp lamp in plan.Lamps)
            {
                if (lamp.IsGlowing && (ToVector(lamp.Position) - near).magnitude <= range) return true;
            }

            return false;
        }
    }
}
