using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Ekran görüntüleri (gerçek sahne: materyaller, sis, uzak halka). Yalnızca PPP_SCREENSHOTS ortam
    /// değişkeni varken ve grafikli (-nographics olmadan) çalışır; dosyalar Masaüstü/PPP-Screenshots'a yazılır.
    /// </summary>
    public sealed class ScreenshotCapture
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        private const int Width = 1600;
        private const int Height = 900;

        private ChunkStreamer3D streamer;
        private Camera shot;
        private string folder;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator EkranGoruntuleri()
        {
            if (Environment.GetEnvironmentVariable("PPP_SCREENSHOTS") == null) Assert.Ignore("PPP_SCREENSHOTS yok.");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Grafik yok (-nographics).");

#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            streamer = UnityEngine.Object.FindAnyObjectByType<ChunkStreamer3D>();
            Assert.IsNotNull(streamer, "Structures akışı yok (WorldMode?)");
            GameObject player = GameObject.Find("Player");
            var noclip = player.GetComponent<NoclipController>();
            Camera playerCamera = player.GetComponentInChildren<Camera>();
            noclip.SetActive(true);

            shot = new GameObject("ScreenshotCamera").AddComponent<Camera>();
            shot.CopyFrom(playerCamera);
            shot.enabled = false;
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PPP-Screenshots");
            Directory.CreateDirectory(folder);
            TestContext.WriteLine($"uzak halka {streamer.FarRangeMeters} m, sis {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance} m, kamera {shot.farClipPlane} m");

            int seed = streamer.WorldSeed;
            WorldSettings settings = WorldSettings.Default;

            // PPP_SCREENSHOTS=lab: yalnızca lab görüntüleri.
            bool labOnly = Environment.GetEnvironmentVariable("PPP_SCREENSHOTS") == "lab";

            // Her dolgu tipi: en yakın şaftın en üst sahanlığından ortaya ve biraz aşağı.
            if (!labOnly)
            {
                foreach (InteriorLayout layout in new[] { InteriorLayout.Catwalks, InteriorLayout.StairMaze, InteriorLayout.CentralCore, InteriorLayout.Empty })
                {
                    Site site = Nearest(seed, settings, s => SiteShafts.LayoutOf(seed, s.coord, s.shape) == layout);
                    yield return FromTopLanding(player, site, -25f, $"dolgu-{layout}");
                }

                // İnsan boyu şaft: en dar orta şaft.
                Site narrow = Smallest(seed, settings);
                yield return FromTopLanding(player, narrow, -30f, "insan-boyu-saft");

                // 256 m'lik (dev) şaft: kenardan karşıya ve aşağı; ortasından yukarı ve aşağı.
                Site giant = Nearest(seed, settings, s => s.shape.Size == ShaftSize.Giant);
                yield return FromTopLanding(player, giant, 0f, "dev-saft-kenardan-karsiya");
                yield return FromTopLanding(player, giant, -60f, "dev-saft-kenardan-asagi");
                Vec3 top = giant.Shaft.GetLandingCenter(0);
                var middle = new Vector3((float)giant.Shaft.Room.CenterXMeters, (float)top.Y - 300f, (float)giant.Shaft.Room.CenterZMeters);
                yield return Capture(player, middle, Quaternion.Euler(-85f, 0f, 0f), "dev-saft-ortadan-yukari");
                yield return Capture(player, middle, Quaternion.Euler(85f, 0f, 0f), "dev-saft-ortadan-asagi");
            }

            // M6b lab katları: kök sitede sığ, orta ve derin birer kat; köşe kavşağından koridor boyunca.
            Site root = streamer.Source.GetSite(seed, SiteCoord.Root);
            var shownTiers = new System.Collections.Generic.HashSet<int>();
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++)
                {
                    LabFloor floor = block.GetFloor(f);
                    int tier = LabDepartmentCatalog.TierOf(floor.Department);
                    if (!shownTiers.Add(tier)) continue;

                    PrismRoom junction = floor.AtLocal(LabBlock.JunctionLocal(0, 0)).Rooms[0];
                    var eye = new Vector3((float)junction.CenterXMeters, (float)junction.FloorYMeters + 1.7f, (float)junction.CenterZMeters);
                    string name = $"lab-{(tier == 0 ? "sig" : tier == 1 ? "orta" : "derin")}-{floor.Department}-{block.Skeleton}";
                    yield return Capture(player, eye, Quaternion.LookRotation(Vector3.right), name + "-X-koridoru");
                    yield return Capture(player, eye, Quaternion.LookRotation(Vector3.forward), name + "-Z-koridoru");
                }
            }

            // M6b aşama B: iki katlı oda (kapıdan galeriye doğru), galeriden aşağı, mobilyalı odalar.
            bool tallShown = false;
            var shownKinds = new System.Collections.Generic.HashSet<LabRoomKind>();
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++)
                {
                    LabFloor floor = block.GetFloor(f);
                    foreach (StructureCell cell in floor.Cells)
                    {
                        if (cell.Kind != CellKind.Lab) continue;

                        PrismRoom room = cell.Rooms[0];
                        block.TryDescribe(cell.Id, out _, out LabRoomKind kind);
                        bool northDoor = room.GetEdge(2) == EdgeState.Door;
                        float depth = (float)(room.HalfDepth / 16.0);
                        var center = new Vector3((float)room.CenterXMeters, (float)room.FloorYMeters, (float)room.CenterZMeters);
                        Vector3 toBack = northDoor ? Vector3.back : Vector3.forward;
                        Vector3 nearDoor = center - toBack * (depth - 0.6f) + Vector3.up * 1.7f;
                        int window = -1;
                        for (int p = 0; p < cell.Portals.Count; p++) if (cell.Portals[p].Kind == EdgeState.Window) window = p;
                        if (!tallShown && room.Height == LabBlock.TallRoomHeight && window >= 0 &&
                            streamer.Source.TryGetLinkedCell(seed, cell, window, out StructureCell galleryCell))
                        {
                            tallShown = true;
                            yield return Capture(player, nearDoor, Quaternion.LookRotation(toBack) * Quaternion.Euler(-25f, 0f, 0f),
                                $"lab-iki-katli-{kind}");
                            PrismRoom gallery = galleryCell.Rooms[0];
                            var galleryEye = new Vector3((float)gallery.CenterXMeters, (float)gallery.FloorYMeters + 1.7f,
                                (float)gallery.CenterZMeters);
                            Vector3 toTall = new Vector3((float)(room.CenterXMeters - gallery.CenterXMeters), 0f,
                                (float)(room.CenterZMeters - gallery.CenterZMeters)).normalized;
                            yield return Capture(player, galleryEye, Quaternion.LookRotation(toTall) * Quaternion.Euler(30f, 0f, 0f),
                                "lab-galeriden-asagi");
                        }

                        if (shownKinds.Count < 6 && room.HalfWidth >= 32 && shownKinds.Add(kind))
                        {
                            yield return Capture(player, nearDoor, Quaternion.LookRotation(toBack) * Quaternion.Euler(15f, 0f, 0f),
                                $"lab-oda-{kind}");
                        }
                    }
                }
            }

            UnityEngine.Object.Destroy(shot.gameObject);
            TestContext.WriteLine($"Görüntüler: {folder}");
        }

        private IEnumerator FromTopLanding(GameObject player, Site site, float pitch, string name)
        {
            // Korkuluğun iç kenarında, korkuluktan yüksekte: rampa ve korkuluk görüşü kapatmasın.
            Vec3 landing = site.Shaft.GetLandingCenter(0);
            var foot = new Vector3((float)landing.X, (float)landing.Y, (float)landing.Z);
            var center = new Vector3((float)site.Shaft.Room.CenterXMeters, foot.y, (float)site.Shaft.Room.CenterZMeters);
            Vector3 inward = (center - foot).normalized;
            float ramp = site.Shaft.Spec.RampWidth / 16f;
            Vector3 eye = foot + inward * (ramp * 0.5f + 0.4f) + Vector3.up * 2.2f;
            center.y = eye.y;
            Quaternion look = Quaternion.LookRotation(center - eye) * Quaternion.Euler(-pitch, 0f, 0f);
            yield return Capture(player, eye, look, $"{name}-{site.Shape.Form}-{site.Shape.DescribeSize()}");
        }

        private IEnumerator Capture(GameObject player, Vector3 eye, Quaternion rotation, string name)
        {
            player.transform.position = eye;
            if (player.TryGetComponent(out Rigidbody body)) body.position = eye;
            yield return null;
            int frames = 0;
            while (!streamer.IsIdle && frames++ < 20000) yield return null;
            for (int i = 0; i < 10; i++) yield return null;

            shot.transform.SetPositionAndRotation(eye, rotation);
            var target = new RenderTexture(Width, Height, 24);
            shot.targetTexture = target;
            shot.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            shot.targetTexture = null;
            string path = Path.Combine(folder, name.Replace(' ', '_') + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
            target.Release();
            UnityEngine.Object.Destroy(target);
            TestContext.WriteLine($"{name}: {eye}, yakın {streamer.FilledPartCount} + uzak {streamer.FarFilledPartCount} parça, " +
                                  $"üçgen {streamer.CountDrawnTriangles()} -> {path}");
        }

        private static Site Nearest(int seed, WorldSettings settings, Func<(SiteCoord coord, ShaftShape shape), bool> match)
        {
            for (int ring = 0; ring <= 12; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring) continue;

                        var coord = new SiteCoord(dx, dz);
                        ShaftShape shape = SiteShafts.ShapeOf(seed, settings, coord);
                        if (match((coord, shape))) return SiteGenerator.Generate(seed, settings, coord);
                    }
                }
            }

            throw new InvalidOperationException("Uygun şaft bulunamadı.");
        }

        private static Site Smallest(int seed, WorldSettings settings)
        {
            SiteCoord best = default;
            int bestSize = int.MaxValue;
            for (int z = -6; z <= 6; z++)
            {
                for (int x = -6; x <= 6; x++)
                {
                    var coord = new SiteCoord(x, z);
                    ShaftShape shape = SiteShafts.ShapeOf(seed, settings, coord);
                    int size = shape.Form == ShaftForm.Polygon ? 2 * shape.Radius : 2 * Math.Min(shape.HalfWidth, shape.HalfDepth);
                    if (size >= bestSize) continue;

                    bestSize = size;
                    best = coord;
                }
            }

            return SiteGenerator.Generate(seed, settings, best);
        }
    }
}
