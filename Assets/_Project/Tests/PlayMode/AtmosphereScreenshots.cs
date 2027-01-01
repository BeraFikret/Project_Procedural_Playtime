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

            yield return GoToSupport();
            PrismRoom leg = supportRoom;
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

        private IEnumerator ShootWater(string name, StructureCell cell)
        {
            WaterView(cell, out Vector3 eye, out Vector3 along);
            yield return Shoot(name, eye, eye + along * 5f + Vector3.down * 1.3f, false);
            yield return Shoot(name + "-fener", eye, eye + along * 5f + Vector3.down * 1.3f, true);
            TestContext.WriteLine($"  {cell}, {Planner().Plan(cell).Waters.Count} su");
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Kit2()
        {
            yield return Begin();
            StructureCell cell = BestCell((info, area) => area == FacilityCatalog.EskiTesis && info.Kind != FacilityPieceKind.DeadEnd, plan => CountFloor(plan) * 3 + plan.Waters.Count);
            PrismRoom r = cell.Rooms[0];
            Vector3 along = AlongOf(r), middle = MiddleOf(r);
            float half = Mathf.Max(r.HalfWidth, r.HalfDepth) / 16f;
            yield return Shoot("kit2-1-eski-tesis", middle - along * (half - 1f) + Vector3.up * 1.6f, middle - along * (half - 8f) + Vector3.up * 1.2f, true);
            yield return Shoot("kit2-1b-eski-tesis-ters", middle + along * (half - 1f) + Vector3.up * 1.6f, middle + along * (half - 8f) + Vector3.up * 1.2f, true);
            yield return ShootPart("kit2-2b-kolon", KitPart.Kolon_Kaide, (_, area) => area == FacilityCatalog.EskiTesis, 2.6f, 1f, true);
            yield return ShootPart("kit2-2-sandalye", KitPart.Sandalye, (_, area) => area == FacilityCatalog.EskiTesis, 2.6f, 0.4f, true);
            yield return ShootPart("kit2-3-projektor", KitPart.Projektor, (info, area) => info.Kind == FacilityPieceKind.Link && area == FacilityCatalog.Lojistik, 5f, 0.5f, false, true);
            yield return ShootPart("kit2-4-galeri-ray", KitPart.Ray_Tampon, (info, _) => info.Kind == FacilityPieceKind.Gallery, 7f, 0.5f, true);
            yield return ShootPart("kit2-5-fan", KitPart.Fan_Govde, null, 4f, 0f, false);
            yield return ShootPart("kit2-5b-fan-golge", KitPart.Fan_Govde, null, 3.5f, -1.8f, false, false, true);
            yield return ShootPart("kit2-6-acil", KitPart.Acil_Lamba, (info, _) => info.Kind != FacilityPieceKind.Stair, 4f, -0.6f, false);
            Assert.IsTrue(streamer.GetComponent<PowerEvent>().Begin(4f));
            for (float end = Time.time + 0.1f; Time.time < end;) yield return null;
            Save("kit2-6b-acil-olayda");
            yield return ShootPart("kit2-7-ampul", KitPart.Ampul_Ciplak, null, 3.5f, -0.9f, false);
            yield return ShootPart("kit2-8-kanal", KitPart.Kanal_Agiz, null, 5f, -0.3f, true);
        }

        // Ampulse yanan bir ampul mü (öbür parçalarda hep evet)?
        private static bool IsLit(KitPlan plan, in KitPlacement p)
        {
            if (p.Part != KitPart.Ampul_Ciplak) return true;
            foreach (KitLamp lamp in plan.Lamps)
            {
                if (lamp.Kind == KitLampKind.Bulb && lamp.State == KitLampState.Lit && System.Math.Abs(lamp.Position.X - p.Position.X) + System.Math.Abs(lamp.Position.Z - p.Position.Z) < 0.01) return true;
            }

            return false;
        }

        private static int CountFloor(KitPlan plan)
        {
            int count = 0;
            foreach (KitPlacement p in plan.Placements) if (p.Part >= KitPart.Moloz_Yigin && p.Part <= KitPart.Yatak) count++;
            return count;
        }

        // Parçanın olduğu hücrede, koridorun ortasından parçaya bakış. behind: projektörün arkasından; away: karşı duvara.
        private IEnumerator ShootPart(string name, KitPart part, System.Func<FacilityPieceInfo, string, bool> match, float back, float lift, bool lit, bool behind = false, bool away = false)
        {
            StructureCell cell = BestCell(match ?? ((_, __) => true), plan =>
            {
                int count = 0;
                foreach (KitPlacement p in plan.Placements) if (p.Part == part && IsLit(plan, p)) count++;
                return count;
            });
            PrismRoom r = cell.Rooms[0];
            KitPlacement found = default;
            KitPlan own = Planner().Plan(cell);
            foreach (KitPlacement p in own.Placements) if (p.Part == part && IsLit(own, p)) { found = p; break; }
            Vector3 along = AlongOf(r), middle = MiddleOf(r), at = ToVector(found.Position);
            float half = Mathf.Max(r.HalfWidth, r.HalfDepth) / 16f, t = Vector3.Dot(at - middle, along);
            if (behind ? Vector3.Dot(ToVector(KitPlacement.AxisZ(found.Turns)), along) > 0f : t < 0f) along = -along;
            t = Vector3.Dot(at - middle, along);
            Vector3 eye = middle + along * Mathf.Max(t - back, -half + 0.6f) + Vector3.up * 1.6f, look = at + Vector3.up * lift;
            if (behind) look = middle + along * (t + 6f) + Vector3.up * 1f;
            if (away) look = middle * 2f + along * (2f * t) - at + Vector3.up * (2f * (at.y - middle.y) + lift);
            yield return Shoot(name, eye, look, lit);
            TestContext.WriteLine($"  {cell}, {found}, {CountFloor(Planner().Plan(cell))} eşya");
        }

        private PrismRoom supportRoom;

        // Planlı ayak ilk sıçramada büyür: parçası oluşana kadar yeniden denenir.
        private IEnumerator GoToSupport()
        {
            // Büyümüş bir ayağın yanından: en yakını planlı (henüz büyümemiş) bir ayak olmasın.
            GrowthPiece grown = Find(p => p.Shape is FacilitySupportShape);
            Core.Geometry.Aabb box = grown.Bounds;
            player.transform.position = ToVector((box.Min + box.Max) * 0.5);
            FacilitySupport support = null;
            for (int i = 0; i < 5 && (support == null || support.PieceIndex < 0); i++)
            {
                Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out support), "ayak yok");
                for (int k = 0; k < 60; k++) yield return null;
            }

            Assert.GreaterOrEqual(support.PieceIndex, 0, "ayak büyümedi");
            supportRoom = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0].Rooms[0];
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
            float until = Time.time + 1f;
            for (int i = 0; i < frames || Time.time < until || i < 3000 && bodycam.IsOn && Mathf.Abs(BodycamView.TargetExposure(Settings.Bodycam, bodycam.Luminance) - bodycam.Exposure) > 0.02f; i++)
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
            yield return GoToSupport();
            PrismRoom leg = supportRoom;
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
