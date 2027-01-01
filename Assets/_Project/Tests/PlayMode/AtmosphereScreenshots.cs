using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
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

        private IEnumerator Begin()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Atmosfer");
            flashlight = player.GetComponent<Flashlight>();
            Assert.IsNotNull(flashlight, "sahnede fener yok (Atmosfer Kur)");
            flashlight.View = shot.transform;
        }

        private IEnumerator Shoot(string name, Vector3 eye, Vector3 look, bool lit)
        {
            yield return LookFrom(eye, look);
            flashlight.SetOn(lit);
            flashlight.Snap();
            for (int i = 0; i < 40; i++) yield return null;
            if (lit) flashlight.Tick(0f, Time.time); // Toz bu karede çizilsin.
            Save(name);
        }
    }
}
