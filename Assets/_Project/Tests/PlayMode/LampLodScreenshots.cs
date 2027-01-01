using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Uzun koridor ışığının ve tepeden süren düşüşün görüntüleri (DESIGN.md bölüm 19 ve 21), gerçek sahnede. Yalnızca
    /// PPP_SCREENSHOTS varken ve grafikli; Masaüstü/PPP-Screenshots/IsikLOD'a yazar.
    /// </summary>
    public sealed class LampLodScreenshots : SceneShotBase
    {
        private const float Eye = 1.6f;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator UzunKoridorGoruntuleri()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("IsikLOD");
            streamer.IsFlickerOn = false;
            yield return Ends("1-galeri", info => info.Kind == FacilityPieceKind.Gallery, 110f, 0);
            yield return Ends("2-lojistik-kanali", info => info.Kind == FacilityPieceKind.Link, 90f, 0);
            yield return Ends("3-personel-ana", info => info.Kind == FacilityPieceKind.MainCorridor && AreaOf(info) == FacilityCatalog.Personel, 24f, 0);
            yield return Ends("4-eski-tesis", info => info.Kind != FacilityPieceKind.Room && AreaOf(info) == FacilityCatalog.EskiTesis, 24f, 0);

            // Aynı galeride 10 m arayla 5 kare: kademeler görünüyor mu?
            yield return Ends("5-gecis", info => info.Kind == FacilityPieceKind.Gallery, 110f, 5);
            streamer.IsFlickerOn = true;
        }

        /// <summary>Gerçek sahnede düşüş: tepeye taşınma karesinden önceki ve sonraki görüntü aynı; sonrası kapıların yanından.</summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator TepedenDususGoruntuleri()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("IsikLOD");
            var noclip = player.GetComponent<NoclipController>();
            Assert.IsTrue(noclip.JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            streamer.IsFlickerOn = false;
            StructureCell leg = streamer.Growth.Ledger.Pieces[support.PieceIndex].Cells[0];
            float x = (float)(leg.Bounds.Min.X + leg.Bounds.Max.X) * 0.5f + 40f, z = (float)(leg.Bounds.Min.Z + leg.Bounds.Max.Z) * 0.5f + 20f;
            float lowest = support.Layout.LowestDoorY / 16f, top = support.Layout.DoorY(0) / 16f, baseY = (float)leg.Bounds.Min.Y - support.Layout.FloorY / 16f;
            var body = player.GetComponent<Rigidbody>();
            var fall = player.GetComponent<EndlessFall>();
            yield return LookFrom(new Vector3(x, baseY + lowest - 50f, z), new Vector3(x, 0f, z + 1f));
            noclip.SetActive(false);
            body.linearVelocity = Vector3.down * 30f;
            int captured = Time.captureFramerate;
            Time.captureFramerate = 50;
            Color[] up = null, down = null, side = null;
            float previousY = 0f, worst = 0f, usual = 0f;
            int seen = 0, next = 0;
            float[] heights = { 250f, 60f, 5f, -40f };
            try
            {
                float start = Time.time;
                while (Time.time - start < 60f && next < heights.Length)
                {
                    yield return null;
                    Vector3 eye = body.position + Vector3.up * 0.6f;
                    shot.backgroundColor = RenderSettings.fogColor;
                    bool looped = fall.LoopCount != seen;
                    if (looped || fall.WrapsSinceSafe >= fall.WrapRepeats)
                    {
                        // Yukarı, aşağı ve yana: önceki kareyle piksel farkı (taşınmada, olağan düşüş karesindekiyle karşılaştırılır).
                        Color[] u = Look(eye, Vector3.up, Vector3.forward), d = Look(eye, Vector3.down, Vector3.forward), s = Look(eye, Vector3.forward, Vector3.up);
                        if (up != null)
                        {
                            float difference = Mathf.Max(Difference(up, u), Mathf.Max(Difference(down, d), Difference(side, s)));
                            if (looped) worst = Mathf.Max(worst, difference);
                            else usual = Mathf.Max(usual, difference);
                        }

                        (up, down, side) = (u, d, s);
                        if (looped)
                        {
                            TestContext.WriteLine($"tepeye taşınma: y {previousY:F1} -> {body.position.y:F1}, en büyük piksel farkı {worst:F4} (olağan düşüş karesinde {usual:F4})");
                            Save("6-tepe-0-varis-asagi", eye, Vector3.down, Vector3.forward);
                            seen = fall.LoopCount;
                        }
                    }

                    if (seen > 0 && body.position.y < baseY + top + heights[next])
                    {
                        Save($"6-tepe-{next + 1}-kapidan-{heights[next]:F0}m", eye, new Vector3(-0.5f, -0.7f, -0.3f), Vector3.up);
                        next++;
                    }

                    previousY = body.position.y;
                }

                TestContext.WriteLine($"{fall.LoopCount} tur, {Time.time - start:F1} s, y {body.position.y:F0} (en üst kapı {baseY + top:F0})");
                Assert.That(seen, Is.EqualTo(1), "tepeye taşınmadı");
                Assert.That(worst, Is.LessThan(0.01f + usual), "tepeye taşınma görünüyor");
            }
            finally
            {
                Time.captureFramerate = captured;
                streamer.IsFlickerOn = true;
            }
        }

        private string AreaOf(FacilityPieceInfo info) => Facility.TryGetSector(info.Sector, out FacilitySector sector) ? sector.Area.Id : null;

        // Uzun hücrenin iki ucundan (ya da 10 m arayla steps kez) boydan boya bakış.
        private IEnumerator Ends(string name, Predicate<FacilityPieceInfo> match, float atLeast, int steps)
        {
            StructureCell cell = LongCell(match, atLeast);
            PrismRoom r = cell.Rooms[0];
            bool isX = r.HalfWidth >= r.HalfDepth;
            Vector3 along = isX ? Vector3.right : Vector3.forward;
            float half = (isX ? r.HalfWidth : r.HalfDepth) / 16f;
            Vector3 middle = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters + Eye, (float)r.CenterZMeters);
            Vector3 a = middle - along * (half - 1.5f), b = middle + along * (half - 1.5f);
            TestContext.WriteLine($"{name}: {2f * half:F0} m");
            if (steps == 0)
            {
                yield return Capture(a, b, name + "-a");
                yield return Capture(b, a, name + "-b");
            }

            for (int i = 0; i < steps; i++) yield return Capture(a + along * (10f * i), b, $"{name}-{10 * i}m");
        }

        private Color[] Look(Vector3 eye, Vector3 forward, Vector3 up)
        {
            Texture2D image = Render(160, 90, eye, forward, up);
            Color[] result = image.GetPixels();
            UnityEngine.Object.Destroy(image);
            return result;
        }

        private void Save(string name, Vector3 eye, Vector3 forward, Vector3 up)
        {
            Texture2D image = Render(Width, Height, eye, forward, up);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
        }

        private Texture2D Render(int width, int height, Vector3 eye, Vector3 forward, Vector3 up)
        {
            shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(forward, up));
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
            shot.targetTexture = target;
            shot.Render();
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            shot.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            return image;
        }

        // En çok değişen pikselin farkı (0-1).
        private static float Difference(Color[] a, Color[] b)
        {
            float worst = 0f;
            for (int i = 0; i < a.Length; i++) worst = Mathf.Max(worst, Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b));
            return worst / 3f;
        }
    }
}
