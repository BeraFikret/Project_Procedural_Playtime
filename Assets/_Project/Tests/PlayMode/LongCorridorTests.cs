using System.Collections;
using System.Collections.Generic;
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
    /// Uzun raylı koridor (DESIGN.md bölüm 21): yan kapılar açıkken de koridorun lambaları görünen sonuna kadar kesilmez;
    /// sensörlü koridorun dilimleri oyuncunun önünde yanar, arkasında söner.
    /// </summary>
    public sealed class LongCorridorTests : SceneShotBase
    {
        private readonly List<StructureCell> rendered = new List<StructureCell>();

        [TearDown]
        public void Restore()
        {
            LampLightSet.IsCorridorFirst = true;
            LampFlicker.IsOn = true;
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator RayliGaleri_KapilarAcikken_IsiklarSonunaKadar()
        {
            yield return LoadScene("Bina");
            LampFlicker.IsOn = false;
            StructureCell cell = Wide();
            PrismRoom r = cell.Rooms[0];
            Vector3 along = AlongOf(r), middle = MiddleOf(r) + Vector3.up * 2.2f;
            float half = Mathf.Max(r.HalfWidth, r.HalfDepth) / 16f;
            int opened = 0;
            foreach (float s in new[] { 1f, 0.5f, 0f, -0.5f, -1f })
            {
                yield return LookFrom(middle + along * (s * (half - 2f)), middle);
                foreach (CellPortal portal in cell.Portals)
                {
                    if (streamer.TryGetDoor(portal.DoorId, out DoorView door) && door.State == DoorState.Closed && streamer.TryToggleDoor(door)) opened++;
                }

                for (int i = 0; i < 400; i++) yield return null;
            }

            streamer.GetRenderedCells(rendered);
            TestContext.WriteLine($"{cell}: {2f * half:F0} m, {cell.Portals.Count} kapı, {opened} açıldı, {rendered.Count} görünen hücre");
            var far = new float[2];
            for (int run = 0; run < 4; run++)
            {
                // Son iki ölçüm en kalabalık durum: bütün hücreler görünür (B), lamba sınırları dolar.
                int mode = run % 2;
                if (run == 2)
                {
                    streamer.ShowAllCells = true;
                    for (int i = 0; i < 20000 && (i < 30 || !streamer.IsIdle || !streamer.IsKitIdle); i++) yield return null;
                    TestContext.WriteLine("bütün hücreler görünür:");
                }

                LampLightSet.IsCorridorFirst = mode == 1;
                for (int i = 0; i < 60; i++) yield return null;
                Vector4 ends = streamer.LampEnds;
                far[mode] = FarthestLight(cell, along);
                if (mode == 1) Assert.That(far[1], Is.GreaterThan(FarthestLamp(cell, along) - 10f), "koridorun sonu karanlık");
                TestContext.WriteLine($"{(mode == 0 ? "ESKİ" : "YENİ")}: gölgeli {ends.x:F0} m, gölgesiz koridor {ends.y:F0} m / öteki {ends.z:F0} m, tavan parlaması {ends.w:F0} m; koridorda en uzak yanan ışık {far[mode]:F0} m, toplam {streamer.LampLightCount} ışık");
                TestContext.WriteLine("  zemin: " + FloorTones(player.transform.position, Vector3.Dot(middle - player.transform.position, along) > 0f ? along : -along, 2f * half - 3f));
                Assert.That(streamer.LampLightCount, Is.LessThanOrEqualTo(200));
            }

            float wanted = FarthestLamp(cell, along);
            TestContext.WriteLine($"koridorun en uzak yanan lambası {wanted:F0} m");
            Assert.That(far[1], Is.GreaterThan(wanted - 10f), "koridorun sonu karanlık");
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator SensorluKoridor_OndeYanar_ArkadaSoner()
        {
            yield return LoadScene("Bina");
            LampFlicker.IsOn = false;
            StructureCell cell = Gallery(true);
            PrismRoom r = cell.Rooms[0];
            Vector3 along = AlongOf(r), middle = MiddleOf(r) + Vector3.up * 1.6f;
            float half = Mathf.Max(r.HalfWidth, r.HalfDepth) / 16f;
            var sensor = new LampSensor(new Bounds(ToVector(cell.Bounds.Min) * 0.5f + ToVector(cell.Bounds.Max) * 0.5f, ToVector(cell.Bounds.Max) - ToVector(cell.Bounds.Min)));
            float time = 0f;
            Vector3 start = middle - along * (half - 1f);
            int last = sensor.SliceOf(middle + along * (half - 1f));
            for (float s = 0f; s < 2f * half - 30f; s += 5f / 60f, time += 1f / 60f)
            {
                Vector3 at = start + along * s;
                sensor.Tick(at, time);
                int here = sensor.SliceOf(at);
                Assert.IsTrue(sensor.IsLit(here, time), $"{s:F1} m: bulunulan dilim yanmıyor");
                Assert.IsTrue(sensor.IsLit(sensor.SliceOf(at + along * 13.5f), time), $"{s:F1} m: 14 m önü yanmıyor");
                Assert.IsFalse(sensor.IsLit(Mathf.Clamp(here + 4, 0, last), time) && here + 4 <= last, $"{s:F1} m: uzaktaki dilim erken yandı");
                int behind = sensor.SliceOf(at - along * 60f);
                if (s > 62f) Assert.IsFalse(sensor.IsLit(behind, time), $"{s:F1} m: geride kalan 8 sn'de sönmedi");
            }

            // Sahnede: yakın dilim tam, uzak dilim kısık.
            yield return LookFrom(start, middle);
            for (int i = 0; i < 120; i++) yield return null;
            float near = 0f, away = 0f;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (!light.enabled || !light.name.StartsWith("LampLight") || light.type != LightType.Spot || light.spotAngle < 120f || !IsIn(cell, light.transform.position)) continue; // Projektör ve fan sensöre bağlı değildir.
                float d = Vector3.Dot(light.transform.position - start, along);
                if (d < 14f) near = Mathf.Max(near, light.intensity);
                else if (d > 30f) away = Mathf.Max(away, light.intensity);
            }

            TestContext.WriteLine($"{cell}: yakın {near:F1}, uzak {away:F2}");
            Assert.Greater(near, 1f);
            Assert.Less(away, 0.5f * near, "uzaktaki dilim kısık değil");
        }

        // Alarm yalnızca olayda yanar, iki zıt koni döner, olay bitince 1-2 sn'de söner.
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Alarm_YalnizcaOlayda_IkiZitKoni()
        {
            yield return LoadScene("Bina");
            StructureCell cell = BestCell((info, id) => id == FacilityCatalog.Gizli, plan => Count(plan));
            Vector3 eye = MiddleOf(cell.Rooms[0]) + Vector3.up * 1.6f;
            yield return LookFrom(eye, eye + AlongOf(cell.Rooms[0]));
            Assert.AreEqual(0, streamer.ActiveAlarmCount, "olay yokken alarm çalışıyor");
            var power = streamer.GetComponent<PowerEvent>();
            Assert.IsTrue(power.Begin(3f));
            for (float until = Time.time + 1f; Time.time < until;) yield return null;
            Assert.Greater(streamer.ActiveAlarmCount, 0, "alarm çalışmadı");
            var cones = new List<Light>();
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (light.enabled && light.name == "AlarmLight") cones.Add(light);
            Assert.AreEqual(2 * streamer.ActiveAlarmCount, cones.Count);
            int shadowed = 0;
            foreach (Light cone in cones)
            {
                if (cone.shadows != LightShadows.None) shadowed++;
                bool hasOpposite = false;
                Vector3 axis = AxisOf(cone, cones), way = Vector3.ProjectOnPlane(cone.transform.forward, axis).normalized;
                foreach (Light other in cones) hasOpposite |= other != cone && other.transform.position == cone.transform.position && Vector3.Dot(way, Vector3.ProjectOnPlane(other.transform.forward, axis).normalized) < -0.999f;
                Assert.IsTrue(hasOpposite, "zıt koni yok");
            }

            Assert.LessOrEqual(shadowed, 4);
            Vector3 turnAxis = AxisOf(cones[0], cones), before = Vector3.ProjectOnPlane(cones[0].transform.forward, turnAxis);
            float from = Time.time;
            yield return null;
            yield return null;
            float rate = Vector3.SignedAngle(before, Vector3.ProjectOnPlane(cones[0].transform.forward, turnAxis), turnAxis) / (Time.time - from);
            if (Time.time - from < 0.3f) Assert.That(rate, Is.EqualTo(360f / LampOutage.AlarmTurnSeconds).Within(25f), "dönüş hızı");
            Assert.That(streamer.ShadowAtlasUnits, Is.LessThanOrEqualTo(256));
            power.End();
            while (power.IsRunning) yield return null;
            for (float until = Time.time + 2.1f; Time.time < until;) yield return null;
            Assert.AreEqual(0, streamer.ActiveAlarmCount, "alarm olaydan sonra sönmedi");
        }

        // Alarmın dönme ekseni: iki zıt koni yüzeyden uzağa eşit eğiktir, toplamları eksenin tersidir.
        private static Vector3 AxisOf(Light cone, List<Light> cones)
        {
            foreach (Light other in cones) if (other != cone && other.transform.position == cone.transform.position) return -(cone.transform.forward + other.transform.forward).normalized;
            return Vector3.up;
        }

        // Su ilk görüldüğünde %35; büyür, dönünce küçülmez.
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Su_Buyur_DonunceKuculmez()
        {
            var view = new WaterView(12345UL, null, Vector4.zero);
            Assert.That(view.Seconds, Is.InRange(60f, 180f));
            Assert.That(view.Growth(0f), Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(view.Growth(view.Seconds), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(view.Growth(1e6f), Is.EqualTo(1f));
            Assert.Greater(view.Growth(10f) - view.Growth(0f), view.Growth(view.Seconds) - view.Growth(view.Seconds - 10f), "yavaşlamıyor");

            yield return LoadScene("Bina");
            StructureCell cell = WetCell(FacilityCatalog.Gizli);
            WaterView(cell, out Vector3 eye, out Vector3 along);
            yield return LookFrom(eye, eye + along);
            float first = streamer.KitViews.WaterGrowthOf(cell.Id, 0);
            Assert.That(first, Is.InRange(0.35f, 0.5f));
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.HalkaAcik, 1.6f, 0, out Vector3 away, out Vector3 look, out _);
            yield return LookFrom(away, look);
            yield return LookFrom(eye, eye + along);
            float back = streamer.KitViews.WaterGrowthOf(cell.Id, 0);
            TestContext.WriteLine($"su boyu {first:F3} -> {back:F3}");
            Assert.Greater(back, first, "dönünce küçüldü");
        }

        private static bool IsIn(StructureCell cell, Vector3 p)
        {
            Vector3 min = ToVector(cell.Bounds.Min), max = ToVector(cell.Bounds.Max);
            return p.x >= min.x && p.y >= min.y && p.z >= min.z && p.x <= max.x && p.y <= max.y && p.z <= max.z;
        }

        private static int Count(KitPlan plan)
        {
            int count = 0;
            foreach (KitPlacement p in plan.Placements) if (p.Part == KitPart.Alarm_Govde) count++;
            return count;
        }

        // İç genişliği 10 m olan en uzun galeri (raylı, sensörsüz; yoksa raysız).
        private StructureCell Wide() => BestCell((info, id) => info.Kind == FacilityPieceKind.Gallery,
            plan => plan.HasSensor ? 0 : plan.Lamps.Count + (HasTrack(plan) ? 1000 : 0));

        // Zeminin parlaklığı, koridor boyunca 8 m'de bir (0-255; çekim kamerasının görüntüsünden).
        private string FloorTones(Vector3 eye, Vector3 along, float length)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return "grafik yok";

            var target = new RenderTexture(Width, Height, 24);
            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(along + Vector3.down * 0.05f));
            shot.targetTexture = target;
            for (int i = 0; i < 3; i++) shot.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            var text = new System.Text.StringBuilder();
            for (float d = 4f; d < length; d += 8f)
            {
                Vector3 p = shot.WorldToScreenPoint(eye + along * d + Vector3.down * 2.15f);
                float sum = 0f;
                for (int x = -40; x <= 40; x += 4) sum += image.GetPixel((int)p.x + x, (int)p.y).grayscale * 255f / 21f;
                text.Append($"{d:F0} m: {sum:F0}  ");
            }

            shot.targetTexture = null;
            RenderTexture.active = null;
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);
            return text.ToString();
        }

        // Yeterince uzun raylı koridor; sensörlü ya da sensörsüz. Önce iç genişliği 10 m olan galeri.
        protected StructureCell Gallery(bool sensored) => BestCell(
            (info, id) => info.Kind == FacilityPieceKind.Gallery || info.Kind == FacilityPieceKind.Link,
            plan => plan.HasSensor == sensored && HasTrack(plan) ? plan.Lamps.Count : 0);

        private static bool HasTrack(KitPlan plan)
        {
            foreach (KitPlacement p in plan.Placements) if (p.Part == KitPart.Ray_Duz) return true;
            return false;
        }

        private float FarthestLight(StructureCell cell, Vector3 along)
        {
            float far = 0f;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                Vector3 p = light.transform.position;
                if (!light.enabled || light.intensity < 0.01f || !light.name.StartsWith("LampLight") || light.type != LightType.Spot || !IsIn(cell, p)) continue;
                far = Mathf.Max(far, Mathf.Abs(Vector3.Dot(p - player.transform.position, along)));
            }

            return far;
        }

        private float FarthestLamp(StructureCell cell, Vector3 along)
        {
            float far = 0f;
            Assert.IsTrue(streamer.TryGetKitPlan(cell.Id, out KitPlan plan));
            foreach (KitLamp lamp in plan.Lamps) if (lamp.IsGlowing && lamp.Kind < KitLampKind.Projector) far = Mathf.Max(far, Mathf.Abs(Vector3.Dot(ToVector(lamp.Position) - player.transform.position, along)));
            return far;
        }
    }
}
