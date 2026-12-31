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
    public sealed class KitScreenshots
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        private const int Width = 1600;
        private const int Height = 900;
        private const int Batch = 250;
        private const int MaxOpenings = 4000;

        private ChunkStreamer3D streamer;
        private GameObject player;
        private Camera shot;
        private string folder;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KitGoruntuleri()
        {
            if (Environment.GetEnvironmentVariable("PPP_SCREENSHOTS") == null) Assert.Ignore("PPP_SCREENSHOTS yok.");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Grafik yok (-nographics).");

#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            streamer = UnityEngine.Object.FindAnyObjectByType<ChunkStreamer3D>();
            Assert.IsNotNull(streamer, "Structures akışı yok (WorldMode?)");
            Assert.IsTrue(streamer.HasKit, "sahnede kit bağlı değil");
            player = GameObject.Find("Player");
            player.GetComponent<NoclipController>().SetActive(true);
            shot = new GameObject("ScreenshotCamera").AddComponent<Camera>();
            shot.CopyFrom(player.GetComponentInChildren<Camera>());
            shot.enabled = false;
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PPP-Screenshots", "Kit");
            Directory.CreateDirectory(folder);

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

        private IEnumerator Corridor(string name, FacilityPieceKind kind, string area, float eye)
        {
            // Tavası da borusu da olan ilk uzun koridor; yoksa en uzunu.
            StructureCell best = null;
            int bestScore = -1;
            Find(piece =>
            {
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != kind) return false;
                if (area != null && (!Facility.TryGetSector(info.Sector, out FacilitySector sector) || sector.Area.Id != area)) return false;

                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    int length = 2 * Mathf.Max(room.HalfWidth, room.HalfDepth);
                    int score = Mathf.Min(length, 640) + 1000 * Services(cell);
                    if (length < 160 || score <= bestScore) continue;

                    best = cell;
                    bestScore = score;
                }

                return bestScore >= 2160;
            }, () => best != null, area == FacilityCatalog.EskiTesis ? MaxOpenings : 1000);
            PrismRoom r = best.Rooms[0];
            bool x = r.HalfWidth >= r.HalfDepth;
            Vector3 along = x ? Vector3.right : Vector3.forward, across = x ? Vector3.forward : Vector3.right;
            float half = (x ? r.HalfWidth : r.HalfDepth) / 16f;
            var middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters + eye, (float)r.CenterZMeters);
            Vector3 from = middle - along * (half - 0.6f) + across * 0.3f;
            yield return Capture(from, from + along * 6f - across * 0.3f + Vector3.up * 0.15f, name);
            TestContext.WriteLine($"  {best}, yıpranma {(streamer.TryGetKitState(out string id, out int wear) ? id + " " + wear : "?")}");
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

        private static Vector3 ToVector(Core.Geometry.Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        private FacilityState Facility => streamer.Growth.Ledger.Facility;

        private int Services(StructureCell cell)
        {
            var planner = new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            int tray = 0, pipe = 0;
            foreach (KitPlacement p in planner.Plan(cell).Placements)
            {
                if (p.Part == KitPart.Kablo_Tava) tray = 1;
                if (p.Part == KitPart.Boru_Duz) pipe = 1;
            }

            return tray + pipe;
        }

        // İstenen parça bulunana kadar kayıtta kapı açar. enough: aranan bulunamasa da yeterli olan var mı?
        private GrowthPiece Find(Predicate<GrowthPiece> match, Func<bool> enough = null, int least = 1000)
        {
            WorldLedger ledger = streamer.Growth.Ledger;
            bool defer = ledger.DeferUnreadyCells;
            ledger.DeferUnreadyCells = false;
            var explorer = new FacilityExplorer(streamer.Growth);
            try
            {
                for (int opened = 0; opened <= MaxOpenings; opened += Batch)
                {
                    foreach (GrowthPiece piece in ledger.Pieces) if (match(piece)) return piece;
                    if (opened >= least && enough != null && enough()) return null;
                    explorer.Open(Batch, false);
                }
            }
            finally
            {
                ledger.DeferUnreadyCells = defer;
            }

            throw new AssertionException("Aranan parça bulunamadı.");
        }

        private static Vector3 In(Stairwell well, float a, float b, float y) => new Vector3(
            (float)(well.OriginX + (a * well.AxisX - b * well.AxisZ) / 16.0), y / 16f, (float)(well.OriginZ + (a * well.AxisZ + b * well.AxisX) / 16.0));

        private IEnumerator Capture(Vector3 eye, Vector3 look, string name)
        {
            player.transform.position = eye;
            if (player.TryGetComponent(out Rigidbody body)) body.position = eye;
            yield return null;
            int frames = 0;
            while ((!streamer.IsIdle || !streamer.IsKitIdle) && frames++ < 20000) yield return null;
            for (int i = 0; i < 10; i++) yield return null;

            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var target = new RenderTexture(Width, Height, 24);
            shot.targetTexture = target;
            shot.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            shot.targetTexture = null;
            string path = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
            target.Release();
            UnityEngine.Object.Destroy(target);
            TestContext.WriteLine($"{name}: {streamer.KitInstanceCount} örnek, {streamer.KitDrawCallCount} çağrı -> {path}");
        }
    }
}
