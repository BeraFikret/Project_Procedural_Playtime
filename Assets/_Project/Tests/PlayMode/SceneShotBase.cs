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
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Gerçek sahnede (kit, malzemeler, sis) görüntü ve kare süresi alan testlerin ortak yardımcıları.</summary>
    public abstract class SceneShotBase
    {
        protected const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        protected const int Width = 1600;
        protected const int Height = 900;
        protected const int Batch = 250;
        protected const int MaxOpenings = 12000;

        protected const float SettleSeconds = 3f;

        protected ChunkStreamer3D streamer;
        protected GameObject player;
        protected Camera shot;
        protected string folder;

        protected static void IgnoreUnless(string variable)
        {
            if (Environment.GetEnvironmentVariable(variable) == null) Assert.Ignore($"{variable} yok.");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Grafik yok (-nographics).");
        }

        // Sahneyi açar, noclip'i açar ve kameranın kopyasını hazırlar; görüntüler Masaüstü/PPP-Screenshots/<klasör>'e gider.
        protected IEnumerator LoadScene(string subfolder)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            servicePlanner = null;
            streamer = UnityEngine.Object.FindAnyObjectByType<ChunkStreamer3D>();
            Assert.IsNotNull(streamer, "Structures akışı yok (WorldMode?)");
            Assert.IsTrue(streamer.HasKit, "sahnede kit bağlı değil");
            player = GameObject.Find("Player");
            player.GetComponent<NoclipController>().SetActive(true);
            streamer.ShowAllCells = false; // Oyundaki gibi: yalnızca portallardan görünen hücreler.
            shot = new GameObject("ScreenshotCamera").AddComponent<Camera>();
            shot.CopyFrom(player.GetComponentInChildren<Camera>());
            shot.enabled = false;
            shot.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PPP-Screenshots", subfolder);
            Directory.CreateDirectory(folder);
        }

        // Açılan sahne sonraki testlere kalmasın (ışıkları ve akışı onlarınkine karışır).
        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) yield break;

            SceneManager.SetActiveScene(SceneManager.CreateScene("Bos" + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        protected IEnumerator Corridor(string name, FacilityPieceKind kind, string area, float eye)
        {
            FindCorridor(kind, area, eye, 0, out Vector3 from, out Vector3 look, out StructureCell best);
            yield return Capture(from, look, name);
            TestContext.WriteLine($"  {best}, yıpranma {(streamer.TryGetKitState(out string id, out int wear) ? id + " " + wear : "?")}");
        }

        // width: istenen koridor eni (metre); 0 ise fark etmez.
        protected void FindCorridor(FacilityPieceKind kind, string area, float eye, int width, out Vector3 from, out Vector3 look, out StructureCell found)
        {
            // Tavası da borusu da olan ilk uzun koridor; yoksa en uzunu.
            StructureCell best = null;
            int bestScore = -1, scanned = 0;
            Find(piece =>
            {
                if (bestScore >= 2160 || piece.Index < scanned) return bestScore >= 2160;
                scanned = piece.Index + 1;
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != kind) return false;
                if (area != null && (!Facility.TryGetSector(info.Sector, out FacilitySector sector) || sector.Area.Id != area)) return false;

                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    int length = 2 * Mathf.Max(room.HalfWidth, room.HalfDepth);
                    if (width > 0 && 2 * Mathf.Min(room.HalfWidth, room.HalfDepth) != 16 * width) continue;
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
            from = middle - along * (half - 0.6f) + across * 0.3f;
            look = from + along * 6f - across * 0.3f + Vector3.up * 0.15f;
            found = best;
        }

        protected static Vector3 ToVector(Core.Geometry.Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        protected FacilityState Facility => streamer.Growth.Ledger.Facility;

        protected KitPlanner Planner() => new KitPlanner(new KitHistory(streamer.WorldSeed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));

        protected static Vector3 AlongOf(in PrismRoom r) => r.HalfWidth >= r.HalfDepth ? Vector3.right : Vector3.forward;

        protected static Vector3 MiddleOf(in PrismRoom r) => new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters);

        // Planı en yüksek puanı alan hücre (puan 0: uygun değil). match: parçanın türü ve alanı.
        protected StructureCell BestCell(Func<FacilityPieceInfo, string, bool> match, Func<KitPlan, int> score)
        {
            StructureCell best = null;
            int most = 0;
            KitPlanner planner = Planner();
            int scanned = 0;
            Find(piece =>
            {
                if (piece.Index < scanned) return false;
                scanned = piece.Index + 1;
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || !Facility.TryGetSector(info.Sector, out FacilitySector sector) || !match(info, sector.Area.Id)) return false;
                if (piece.Shape is FacilitySupportShape) return false;
                foreach (StructureCell cell in piece.Cells)
                {
                    int here = score(planner.Plan(cell));
                    if (here <= most) continue;
                    most = here;
                    best = cell;
                }

                return false;
            }, () => best != null, 3000);
            return best;
        }

        // En çok birikintisi olan koridor.
        protected StructureCell WetCell(string area) => BestCell(
            (info, id) => id == area && (info.Kind == FacilityPieceKind.SideCorridor || info.Kind == FacilityPieceKind.MainCorridor),
            plan => plan.Waters.Count);

        // Suya birkaç metreden, koridor boyunca bakış.
        protected void WaterView(StructureCell cell, out Vector3 eye, out Vector3 along)
        {
            PrismRoom r = cell.Rooms[0];
            KitWater water = Planner().Plan(cell).Waters[0];
            along = AlongOf(r);
            Vector3 middle = MiddleOf(r), at = ToVector(water.Center);
            if (Vector3.Dot(middle - at, along) < 0f) along = -along;
            // Suyun koridorun ortasına bakan yanında durulur (öbür yan duvarın dışı olabilir).
            eye = middle + along * (Vector3.Dot(at - middle, along) + 2.5f) + Vector3.up * 1.6f;
            along = -along;
        }

        // Yansıma önceki kareyi kullanır: kamera önce birkaç kez çizer.
        protected IEnumerator Warm(int frames)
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
            UnityEngine.Object.Destroy(target);
        }

        protected IEnumerator Shoot(string name, Vector3 eye, Vector3 look)
        {
            yield return LookFrom(eye, look);
            yield return Warm(20);
            Save(name);
        }

        protected static bool Has(KitPlan plan, KitPart part) => TryFind(plan, part, out _);

        protected static bool TryFind(KitPlan plan, KitPart part, out KitPlacement found)
        {
            foreach (KitPlacement p in plan.Placements)
            {
                if (p.Part != part) continue;
                found = p;
                return true;
            }

            found = default;
            return false;
        }

        private KitPlanner servicePlanner;

        protected int Services(StructureCell cell)
        {
            KitPlanner planner = servicePlanner ?? (servicePlanner = Planner()); // Kayıt yalnızca uzar: geçmiş kaldığı yerden sürer.
            int tray = 0, pipe = 0;
            foreach (KitPlacement p in planner.Plan(cell).Placements)
            {
                if (p.Part == KitPart.Kablo_Tava) tray = 1;
                if (p.Part == KitPart.Boru_Duz) pipe = 1;
            }

            return tray + pipe;
        }

        // İstenen parça bulunana kadar kayıtta kapı açar. enough: aranan bulunamasa da yeterli olan var mı?
        protected GrowthPiece Find(Predicate<GrowthPiece> match, Func<bool> enough = null, int least = 1000)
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

        // Türü tutan, en az bu kadar uzun ilk hücre; yoksa en uzunu (en az bu uzunluğun onda dokuzu).
        protected StructureCell LongCell(Predicate<FacilityPieceInfo> match, float atLeast)
        {
            StructureCell best = null;
            float length = 0f;
            Find(piece =>
            {
                if (!Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || !match(info)) return false;
                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    float here = Mathf.Max(room.HalfWidth, room.HalfDepth) / 8f;
                    if (here > length) (best, length) = (cell, here);
                }

                return length >= atLeast;
            }, () => length >= 0.9f * atLeast, MaxOpenings);
            return best;
        }

        protected static Vector3 In(Stairwell well, float a, float b, float y) => new Vector3(
            (float)(well.OriginX + (a * well.AxisX - b * well.AxisZ) / 16.0), y / 16f, (float)(well.OriginZ + (a * well.AxisZ + b * well.AxisX) / 16.0));

        // Oyuncuyu göze taşır, akış bitene ve ışıklar yerine oturana kadar bekler.
        protected IEnumerator LookFrom(Vector3 eye, Vector3 look)
        {
            player.transform.position = eye;
            if (player.TryGetComponent(out Rigidbody body)) body.position = eye;
            yield return null;
            int frames = 0;
            while ((!streamer.IsIdle || !streamer.IsKitIdle) && frames++ < 20000) yield return null;
            float until = Time.time + SettleSeconds;
            for (int i = 0; i < 10 || Time.time < until; i++) yield return null;
            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            shot.backgroundColor = RenderSettings.fogColor;
        }

        protected IEnumerator Capture(Vector3 eye, Vector3 look, string name)
        {
            yield return LookFrom(eye, look);
            Save(name);
        }

        // Çekim kamerasının şu anki görüntüsünü dosyaya yazar.
        protected void Save(string name)
        {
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
