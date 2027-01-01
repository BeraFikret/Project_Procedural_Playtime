using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Atmosfer görüntüleri (DESIGN.md bölüm 22): Masaüstü/PPP-Screenshots/Atmosfer. Yalnızca PPP_SCREENSHOTS varken ve
    /// grafikli çalışır.
    /// </summary>
    public sealed class AtmosphereScreenshots : SceneShotBase
    {
        private Flashlight flashlight;
        private BodycamView bodycam;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Fener()
        {
            yield return Begin();
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f, 0, out Vector3 eye, out Vector3 look, out _);
            yield return Shoot("fener-1-eski-tesis", eye, look, true);
            yield return Shoot("fener-1b-kapali", eye, look, false);
            Vector3 along = look - eye;
            along.y = 0f;
            along.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, along);
            yield return Shoot("fener-2-yandan-kolon", eye + along * 2f, eye + along * 5f + side * 2f, true);

            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.Gizli, 1.6f, 0, out eye, out look, out StructureCell cell);
            PrismRoom room = cell.Rooms[0];
            float half = Mathf.Min(room.HalfWidth, room.HalfDepth) / 16f;
            along = look - eye;
            along.y = 0f;
            along.Normalize();
            side = Vector3.Cross(Vector3.up, along);
            Vector3 middle = eye + along * 6f;
            yield return Shoot("fener-3-duvar-yakin", middle + side * (half - 1.1f), middle + side * half, true);
            yield return Shoot("fener-4-duvar-oda", middle - side * (half - 0.7f), middle + side * half + along * 1.5f, true);

            Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            PrismRoom leg = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0].Rooms[0];
            Vector3 at = player.transform.position + Vector3.up * 0.6f;
            yield return Shoot("fener-5-ayak", at, new Vector3((float)leg.CenterXMeters, at.y - 8f, (float)leg.CenterZMeters), true);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Olay()
        {
            yield return Begin();
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f, 0, out Vector3 eye, out Vector3 look, out _);
            yield return Shoot("olay-0-once", eye, look, false);
            var power = streamer.GetComponent<PowerEvent>();
            Assert.IsTrue(power.Begin(4f));
            float start = Time.time;
            for (int shotIndex = 1; shotIndex <= 4; shotIndex++)
            {
                while (Time.time < start + 0.02f + shotIndex * 0.45f) yield return null;
                Save($"olay-{shotIndex}");
            }
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Su()
        {
            yield return Begin();
            foreach (string area in new[] { FacilityCatalog.EskiTesis, FacilityCatalog.Gizli })
            {
                StructureCell cell = WetCell(area, false);
                yield return ShootWater($"su-{area}", cell);
            }

            yield return ShootWater("su-film", WetCell(FacilityCatalog.EskiTesis, true));
        }

        // En çok (ya da filmli) suyu olan uzun koridor.
        private StructureCell WetCell(string area, bool film)
        {
            StructureCell best = null;
            int most = 0;
            var planner = new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            Find(piece =>
            {
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || !Facility.TryGetSector(info.Sector, out FacilitySector sector) || sector.Area.Id != area) return false;
                if (info.Kind != FacilityPieceKind.SideCorridor && info.Kind != FacilityPieceKind.MainCorridor) return false;
                foreach (StructureCell cell in piece.Cells)
                {
                    KitPlan plan = planner.Plan(cell);
                    bool isFilm = plan.Waters.Count > 0 && plan.Waters[0].IsFilm;
                    if (isFilm != film || plan.Waters.Count <= most) continue;
                    most = plan.Waters.Count;
                    best = cell;
                }

                return false;
            }, () => best != null, 3000);
            return best;
        }

        private IEnumerator ShootWater(string name, StructureCell cell)
        {
            PrismRoom r = cell.Rooms[0];
            var planner = new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            KitWater water = planner.Plan(cell).Waters[0];
            Vector3 along = r.HalfWidth >= r.HalfDepth ? Vector3.right : Vector3.forward;
            var middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters);
            Vector3 at = ToVector(water.Center);
            if (water.IsFilm) at = middle;
            if (Vector3.Dot(middle - at, along) < 0f) along = -along;
            Vector3 eye = middle + along * (Vector3.Dot(at - middle, along) - (water.IsFilm ? 3f : 2.5f)) + Vector3.up * 1.6f;
            yield return Shoot(name, eye, eye + along * 5f + Vector3.down * 1.3f, false);
            yield return Shoot(name + "-fener", eye, eye + along * 5f + Vector3.down * 1.3f, true);
            TestContext.WriteLine($"  {cell}, {planner.Plan(cell).Waters.Count} su");
        }

        private IEnumerator Begin()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Atmosfer");
            flashlight = player.GetComponent<Flashlight>();
            Assert.IsNotNull(flashlight, "sahnede fener yok (Atmosfer Kur)");
            flashlight.View = shot.transform;
            bodycam = player.GetComponent<BodycamView>();
            Assert.IsNotNull(bodycam, "sahnede gövde kamerası yok (Atmosfer Kur)");
            bodycam.View = shot;
        }

        // Yansıma önceki kareyi, göz alışması birkaç saniyelik ölçümü kullanır: kamera önce birkaç kez çizer.
        private IEnumerator Warm(int frames)
        {
            var target = new RenderTexture(Width, Height, 24);
            for (int i = 0; i < frames || i < 400 && bodycam.IsOn && Mathf.Abs(BodycamView.TargetExposure(Settings.Bodycam, bodycam.Luminance) - bodycam.Exposure) > 0.02f; i++)
            {
                yield return null;
                if (flashlight.IsOn) flashlight.Tick(0f, Time.time); // Toz bu karede çizilsin.
                shot.targetTexture = target;
                shot.Render();
            }

            yield return null;
            if (flashlight.IsOn) flashlight.Tick(0f, Time.time);
            shot.targetTexture = null;
            target.Release();
            Object.Destroy(target);
        }

        private static AtmosphereSettings Settings => UnityEditor.AssetDatabase.LoadAssetAtPath<AtmosphereSettings>("Assets/_Project/Settings/Atmosfer.asset");

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Bodycam()
        {
            yield return Begin();
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f, 0, out Vector3 eye, out Vector3 look, out _);
            yield return Shoot("bodycam-1-acik", eye, look, true);
            TestContext.WriteLine($"  parlaklık {bodycam.Luminance:F4}, pozlama {bodycam.Exposure:F2} EV");
            bodycam.SetOn(false);
            yield return Shoot("bodycam-2-kapali", eye, look, true);
            bodycam.SetOn(true);
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.HalkaAcik, 1.6f, 0, out eye, out look, out _);
            yield return Shoot("bodycam-3-halka-acik", eye, look, false);
            TestContext.WriteLine($"  parlaklık {bodycam.Luminance:F4}, pozlama {bodycam.Exposure:F2} EV");
            Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            PrismRoom leg = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0].Rooms[0];
            Vector3 at = player.transform.position + Vector3.up * 0.6f;
            yield return Shoot("bodycam-4-ayak", at, new Vector3((float)leg.CenterXMeters, at.y - 8f, (float)leg.CenterZMeters), false);
            TestContext.WriteLine($"  parlaklık {bodycam.Luminance:F4}, pozlama {bodycam.Exposure:F2} EV");
        }

        private IEnumerator Shoot(string name, Vector3 eye, Vector3 look, bool lit)
        {
            yield return LookFrom(eye, look);
            flashlight.SetOn(lit);
            flashlight.Snap();
            for (int i = 0; i < 40; i++) yield return null;
            yield return Warm(40);
            Save(name);
        }
    }
}
