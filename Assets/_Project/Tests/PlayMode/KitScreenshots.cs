using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Kitin ekran görüntüleri, gerçek sahnede. ScreenshotCapture gibi yalnızca PPP_SCREENSHOTS varken ve grafikli
    /// çalışır; dosyalar Masaüstü/PPP-Screenshots/Kit'e yazılır.
    /// </summary>
    public sealed class KitScreenshots : SceneShotBase
    {
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KitGoruntuleri()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Kit");

            yield return Corridor("1-personel-yan", FacilityPieceKind.SideCorridor, FacilityCatalog.Personel, 1.6f);
            yield return Corridor("2-lojistik-yan", FacilityPieceKind.SideCorridor, FacilityCatalog.Lojistik, 1.6f);
            yield return Corridor("3-eski-tesis-yan", FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f);
            yield return Corridor("4-ana-koridor", FacilityPieceKind.MainCorridor, null, 1.6f);
            yield return Corridor("5-galeri", FacilityPieceKind.Gallery, null, 2.2f);

            // Merdiven: üst sahanlıktan kola bakış, kolun ortasından yukarı; kare şaft yukarıdan.
            Stairwell stairs = Find(p => p.Shape is StairwellGrowthShape s && s.Width < s.Length).CreateStairwell();
            yield return Capture(In(stairs, 10, 80, stairs.TopY + 28), In(stairs, stairs.Length * 0.6f, 16, stairs.TopY - stairs.Rise * 0.5f), "6-merdiven-ustten");
            yield return Capture(In(stairs, stairs.Length - 12, 80, stairs.TopY - stairs.Rise + 28), In(stairs, 60, 16, stairs.TopY - 10), "7-merdiven-ici");
            yield return Capture(In(stairs, 30, 20, stairs.TopY + 24), In(stairs, 56, 38, stairs.TopY + 6), "8-korkuluk-kosesi");
            Stairwell shaft = Find(p => p.Shape is StairwellGrowthShape s && s.Width == s.Length).CreateStairwell();
            yield return Capture(In(shaft, 36, 170, shaft.TopY + 30), In(shaft, 110, 70, shaft.TopY - 3 * shaft.Rise), "9-kare-saft-yukaridan");

            yield return Closeup("10-bozuk-lamba", KitPart.Lamba_Tavan_Bozuk, 1.6f, -1.3f);
            yield return Closeup("14-bozuk-lamba-koridor", KitPart.Lamba_Tavan_Bozuk, 5f, -1.4f);
            yield return Closeup("11-kirik-kolon", KitPart.Kolon_Govde_Kirik, 1.8f, 0.9f);
            yield return Closeup("12-vana", KitPart.Boru_Vana, 1.4f, -0.6f);
            yield return Closeup("13-kablo-C", KitPart.Kablo_Sarkan_C, 2f, -1.2f);

            UnityEngine.Object.Destroy(shot.gameObject);
            TestContext.WriteLine($"Görüntüler: {folder}");
        }

        // Bir parçanın yakın çekimi: koridor ekseni boyunca side uzaktan, parçaya göre height yükseklikten.
        private IEnumerator Closeup(string name, KitPart part, float side, float height)
        {
            var planner = new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            Vector3 at = Vector3.zero, along = Vector3.right, inward = Vector3.zero;
            Find(piece =>
            {
                foreach (StructureCell cell in piece.Cells)
                {
                    if (cell.Kind == CellKind.Stairwell) continue;
                    foreach (KitPlacement p in planner.Plan(cell).Placements)
                    {
                        if (p.Part != part) continue;
                        at = new Vector3((float)p.Position.X, (float)p.Position.Y, (float)p.Position.Z);
                        along = ToVector(KitPlacement.AxisX(p.Turns));
                        inward = p.Mount == KitMount.Ceiling ? ToVector(KitPlacement.AxisZ(p.Turns)) * 0.4f : -ToVector(KitPlacement.AxisZ(p.Turns)) * 1.4f;
                        return true;
                    }
                }

                return false;
            });
            Vector3 look = part == KitPart.Kolon_Govde_Kirik ? at + Vector3.up * 0.5f : at;
            yield return Capture(at + along * side + inward + Vector3.up * height, look, name);
        }

    }
}
