using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Bina kuralları ve zemin, su, alarm, sensör, fan çekimleri (PPP-Screenshots/Bina); yalnızca PPP_SCREENSHOTS varken.</summary>
    public sealed class BuildingScreenshots : SceneShotBase
    {
        private static readonly string[] Areas =
        {
            FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.UstDuzey, FacilityCatalog.Gizli, FacilityCatalog.EskiTesis,
        };

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Zeminler()
        {
            yield return Begin();
            for (int i = 0; i < Areas.Length; i++)
            {
                FindCorridor(FacilityPieceKind.SideCorridor, Areas[i], 1.6f, 0, out Vector3 eye, out Vector3 look, out _);
                yield return Shoot($"zemin-{i + 1}-{Areas[i]}", eye, look + Vector3.down * 1f);
            }

            StructureCell wet = WetCell(FacilityCatalog.EskiTesis);
            WaterView(wet, out Vector3 from, out Vector3 along);
            yield return Shoot("su-1-ilk", from, from + along * 3f + Vector3.down * 1.5f);
            StructureCell threshold = Threshold(out Vector3 at, out Vector3 way);
            yield return LookFrom(at - way * 2.2f + Vector3.up * 1.6f, at);
            foreach (CellPortal portal in threshold.Portals) if (streamer.TryGetDoor(portal.DoorId, out DoorView door) && door.State == DoorState.Closed) streamer.TryToggleDoor(door);
            for (float until = Time.time + 2f; Time.time < until;) yield return null;
            yield return Warm(5);
            Save("esik");
            TestContext.WriteLine($"  eşik {threshold}");
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator GaleriVeSensor()
        {
            yield return Begin();
            for (int k = 0; k < 2; k++)
            {
                bool sensored = k == 1;
                StructureCell cell = BestCell((info, id) => info.Kind == FacilityPieceKind.Gallery || info.Kind == FacilityPieceKind.Link,
                    plan => plan.HasSensor == sensored && Has(plan, KitPart.Ray_Duz) ? plan.Lamps.Count : 0);
                PrismRoom r = cell.Rooms[0];
                Vector3 along = AlongOf(r), middle = MiddleOf(r) + Vector3.up * 1.8f;
                float half = Mathf.Max(r.HalfWidth, r.HalfDepth) / 16f;
                Vector3 start = middle - along * (half - 1.5f);
                if (!sensored)
                {
                    yield return Shoot("galeri-1-uctan", start, middle);
                    yield return Shoot("galeri-2-obur-uctan", middle + along * (half - 1.5f), middle);
                    continue;
                }

                yield return Shoot("sensor-1", start, middle);
                for (int shotIndex = 2; shotIndex <= 3; shotIndex++)
                {
                    Vector3 at = start + along * (12f * (shotIndex - 1));
                    player.transform.position = at;
                    for (float until = Time.time + 1.5f; Time.time < until;) yield return null;
                    shot.transform.position = at;
                    Save($"sensor-{shotIndex}");
                }
            }
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator AlarmVeFan()
        {
            yield return Begin();
            StructureCell cell = BestCell((info, id) => (id == FacilityCatalog.Gizli || id == FacilityCatalog.EskiTesis) && info.Kind != FacilityPieceKind.Room && info.Kind != FacilityPieceKind.Support, plan => Has(plan, KitPart.Alarm_Govde) && Has(plan, KitPart.Kolon_Govde) ? 1 + plan.Placements.Count : 0);
            KitPlan own = Planner().Plan(cell);
            Vector3 alarm = Vector3.zero;
            foreach (KitLamp lamp in own.Lamps) if (lamp.Kind == KitLampKind.Alarm) alarm = ToVector(lamp.Position);
            Vector3 along = AlongOf(cell.Rooms[0]), middle = MiddleOf(cell.Rooms[0]);
            if (Vector3.Dot(middle - alarm, along) < 0f) along = -along;
            Vector3 eye = alarm + along * 4.5f;
            eye.y = middle.y + 1.6f;
            yield return LookFrom(eye, alarm + Vector3.down * 0.6f);
            Assert.IsTrue(streamer.GetComponent<PowerEvent>().Begin(20f));
            for (float until = Time.time + 2f; Time.time < until;) yield return null;
            for (int i = 1; i <= 3; i++)
            {
                for (float until = Time.time + 0.45f; Time.time < until;) yield return null;
                yield return Warm(1);
                Save($"alarm-{i}");
            }

            streamer.GetComponent<PowerEvent>().End();
            while (streamer.ActiveAlarmCount > 0) yield return null;
            cell = BestCell((info, id) => true, plan => Has(plan, KitPart.Fan_Govde) ? 1 + plan.Lamps.Count : 0);
            Vector3 fan = Vector3.zero;
            foreach (KitPlacement p in Planner().Plan(cell).Placements) if (p.Part == KitPart.Fan_Govde) fan = ToVector(p.Position);
            middle = MiddleOf(cell.Rooms[0]);
            along = AlongOf(cell.Rooms[0]);
            if (Vector3.Dot(middle - fan, along) < 0f) along = -along;
            Vector3 center = middle + along * Vector3.Dot(fan - middle, along);
            yield return Shoot("fan-1-koridordan", center + along * 3.5f + Vector3.up * 1.6f, fan);
            yield return Shoot("fan-2-golge", center + along * 3.5f + Vector3.up * 1.6f, 2f * center - fan + Vector3.up * 1f);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KatKoridoru()
        {
            yield return Begin();
            StructureCell floor = null;
            CellPortal door = default;
            Find(piece =>
            {
                if (floor != null || !Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != FacilityPieceKind.FloorCorridor) return floor != null;
                foreach (StructureCell cell in piece.Cells)
                {
                    foreach (CellPortal portal in cell.Portals)
                    {
                        if (!portal.HasLink || !streamer.Growth.Ledger.TryGetPiece(portal.LinkedCellId, out GrowthPiece other) || !(other.Shape is StairwellGrowthShape)) continue;
                        (floor, door) = (cell, portal);
                        return true;
                    }
                }

                return false;
            });
            DoorPlacement.Get(floor, door, out Core.Geometry.Vec3 origin, out Core.Geometry.Vec3 forward, out _, out _, out _);
            Vector3 at = ToVector(origin), way = ToVector(forward);
            if (Vector3.Dot(MiddleOf(floor.Rooms[0]) - at, way) < 0f) way = -way;
            yield return Shoot("kat-koridoru-1-kapidan", at + way * 1f + Vector3.up * 1.6f, at + way * 6f + Vector3.up * 1.3f);
            Vector3 middle = MiddleOf(floor.Rooms[0]), along = AlongOf(floor.Rooms[0]);
            float half = Mathf.Max(floor.Rooms[0].HalfWidth, floor.Rooms[0].HalfDepth) / 16f;
            yield return Shoot("kat-koridoru-2-uctan", middle - along * (half - 0.7f) + Vector3.up * 1.6f, middle + Vector3.up * 1.3f);
        }

        private IEnumerator Begin()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Bina");
        }

        // Yansıma önceki kareyi kullanır: kamera önce birkaç kez çizer.
        private IEnumerator Warm(int frames)
        {
            var target = new RenderTexture(Width, Height, 24);
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                shot.targetTexture = target;
                shot.Render();
            }

            shot.targetTexture = null;
            target.Release();
            Object.Destroy(target);
        }

        private IEnumerator Shoot(string name, Vector3 eye, Vector3 look)
        {
            yield return LookFrom(eye, look);
            yield return Warm(20);
            Save(name);
        }

        private static bool Has(KitPlan plan, KitPart part)
        {
            foreach (KitPlacement p in plan.Placements) if (p.Part == part) return true;
            return false;
        }

        // İki alanın birleştiği ilk kapı.
        private StructureCell Threshold(out Vector3 at, out Vector3 way)
        {
            StructureCell found = null;
            CellPortal door = default;
            KitPlanner planner = Planner();
            Find(piece =>
            {
                if (piece.Shape is FacilitySupportShape) return false;
                foreach (StructureCell cell in piece.Cells)
                {
                    foreach (CellPortal portal in cell.Portals)
                    {
                        if (!portal.HasLink || !streamer.Growth.Ledger.TryGetPiece(portal.LinkedCellId, out GrowthPiece other) || other.Shape is FacilitySupportShape) continue;
                        string a = planner.History.Get(piece.Index).AreaId, b = planner.History.Get(other.Index).AreaId;
                        if (a == null || b == null || a == b) continue;
                        (found, door) = (cell, portal);
                        return true;
                    }
                }

                return false;
            });
            DoorPlacement.Get(found, door, out Core.Geometry.Vec3 origin, out Core.Geometry.Vec3 forward, out _, out _, out _);
            at = ToVector(origin);
            way = ToVector(forward);
            if (Vector3.Dot(MiddleOf(found.Rooms[0]) - at, way) > 0f) way = -way;
            return found;
        }
    }
}
