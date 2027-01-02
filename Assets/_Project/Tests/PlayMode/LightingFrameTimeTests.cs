using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// Işığın kare süresi (DESIGN.md bölüm 21), gerçek sahnede, 1600x900. Yalnızca PPP_MEASURE varken ve grafikli çalışır.
    /// CPU: kameranın ana iş parçacığındaki çizimi. Kare: art arda çizim ve sonunda GPU'nun bitmesi (ikisinden yavaş olanı).
    /// </summary>
    public sealed class LightingFrameTimeTests : SceneShotBase
    {
        private const int Frames = 200;
        private Flashlight flashlight;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KareSuresi_BesSahne()
        {
            IgnoreUnless("PPP_MEASURE");
            yield return LoadScene("Olcum");

            // Bölüm 22: fener, gövde kamerası ve (su görünürken) yansıma da ölçülür.
            flashlight = player.GetComponent<Flashlight>();
            flashlight.View = shot.transform;
            var bodycam = player.GetComponent<BodycamView>();
            bodycam.View = shot;
            Assert.IsTrue(bodycam.IsOn);
            WaterView(WetCell(FacilityCatalog.Gizli), out Vector3 wetEye, out Vector3 wetAlong);
            yield return Measure("sulu koridor", wetEye, wetEye + wetAlong * 5f + Vector3.down * 1.3f);

            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.Personel, 1.6f, 3, out Vector3 eye, out Vector3 look, out _);
            yield return Measure("3x3 koridor", eye, look);
            FindCorridor(FacilityPieceKind.MainCorridor, null, 1.6f, 5, out eye, out look, out _);
            yield return Measure("5x4 koridor", eye, look);
            FindCorridor(FacilityPieceKind.Gallery, null, 2.2f, 0, out eye, out look, out _);
            yield return Measure("galeri", eye, look);
            Stairwell shaft = Find(p => p.Shape is StairwellGrowthShape s && s.Width == s.Length).CreateStairwell();
            yield return Measure("kare şaft", In(shaft, 36, 170, shaft.TopY + 30), In(shaft, 110, 70, shaft.TopY - 3 * shaft.Rise));
            StructureCell surgery = BestCell((info, id) => info.Kind == FacilityPieceKind.Room, plan => Has(plan, KitPart.Ameliyat_Masasi) ? plan.Placements.Count : 0);
            TryFind(Planner().Plan(surgery), KitPart.Ameliyat_Masasi, out KitPlacement table);
            yield return Measure("ameliyathane", ToVector(table.Position) + new Vector3(1.6f, 1.6f, 1.6f), ToVector(table.Position) + Vector3.up * 0.9f);
            Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            Vector3 at = player.transform.position;
            yield return Measure("ayak", at, at + new Vector3(3f, -2f, 1f));

            // En ağır bakış: sahanlıktan ayağın ortasına ve aşağıya (bütün kapı ışıkları, haleler, toz).
            Core.Structures.PrismRoom leg = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0].Rooms[0];
            yield return Measure("ayak (ortaya)", at, new Vector3((float)leg.CenterXMeters, at.y - 30f, (float)leg.CenterZMeters));
            TestContext.WriteLine($"ayakta {streamer.SupportLightCount} ışık, {streamer.SupportShadowedCount} gölgeli; yönetici {streamer.LastSupportLightMs:F3} ms");
        }

        private IEnumerator Measure(string name, Vector3 eye, Vector3 look)
        {
            yield return LookFrom(eye, look);
            flashlight.SetOn(true);
            flashlight.Snap();
            if (!streamer.Outage.IsLive) streamer.GetComponent<PowerEvent>().Begin(60f);
            for (int i = 0; i < 20; i++) yield return null;
            var target = new RenderTexture(Width, Height, 24);
            shot.targetTexture = target;
            var cpu = new List<double>();
            for (int i = 0; i < 30; i++) shot.Render();
            Flush(target);
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < Frames; i++)
            {
                long from = Stopwatch.GetTimestamp();
                shot.Render();
                cpu.Add((Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
            }

            Flush(target);
            double frame = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / Frames;
            cpu.Sort();
            shot.targetTexture = null;
            target.Release();
            Object.Destroy(target);
            TestContext.WriteLine($"OLCUM {name}: CPU ortanca {cpu[Frames / 2]:F2} ms, kare (CPU+GPU bitişi) {frame:F2} ms, {streamer.KitInstanceCount} örnek, {streamer.KitDrawCallCount} çağrı, {streamer.VisibleWaterCount} sulu hücre, atlas {streamer.ShadowAtlasUnits}");
        }

        // GPU'nun bütün işi bitirmesini bekler (bir piksel okur).
        private static void Flush(RenderTexture target)
        {
            RenderTexture.active = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = null;
            Object.Destroy(pixel);
        }
    }
}
