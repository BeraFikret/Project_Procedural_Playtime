using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Gövde kamerası (DESIGN.md bölüm 22): sallanma yalnızca çizim sırasındadır; göz alışması sınırlıdır.</summary>
    public sealed class BodycamTests : SceneShotBase
    {
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Sallanma_YalnizcaCizimde_NisanDegismez()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Grafik yok (-nographics): kamera çizemez.");
            yield return LoadScene("Atmosfer");
            player.GetComponent<NoclipController>().SetActive(false);
            var bodycam = player.GetComponent<BodycamView>();
            Assert.IsTrue(bodycam.IsOn, "varsayılan açık değil");
            Camera camera = bodycam.View;

            // Batchmode'da ekran yoktur: kamera dokuya çizer.
            var target = new RenderTexture(640, 360, 24);
            camera.targetTexture = target;
            var body = player.GetComponent<Rigidbody>();
            float most = 0f;
            Quaternion seen = Quaternion.identity;
            void Look(ScriptableRenderContext context, Camera c)
            {
                if (c == camera) seen = c.transform.localRotation;
            }

            RenderPipelineManager.beginCameraRendering += Look; // BodycamView'dan sonra çağrılır.
            try
            {
                for (float end = Time.time + 1.5f; Time.time < end;)
                {
                    body.linearVelocity = player.transform.forward * 3f;
                    yield return null;
                    Quaternion before = camera.transform.localRotation;
                    Vector3 at = camera.transform.localPosition;
                    camera.Render();
                    Assert.AreEqual(at, camera.transform.localPosition, "kamera yerinde kalmadı");
                    Assert.Less(Quaternion.Angle(before, camera.transform.localRotation), 1e-3f, "bakış değişti");
                    most = Mathf.Max(most, Quaternion.Angle(before, seen));
                }
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Look;
                camera.targetTexture = null;
                target.Release();
                Object.Destroy(target);
            }

            TestContext.WriteLine($"en büyük sallanma {most:F3}°");
            Assert.LessOrEqual(most, 0.8f, "mide bulandıracak kadar çok");
            Assert.Greater(most, 0.05f, "sallanma yok");
        }

        [Test]
        public void GozAlismasi_Sinirli()
        {
            var data = new BodycamData();
            Assert.AreEqual(data.Brighten, BodycamView.TargetExposure(data, 0f), 1e-4f);
            Assert.AreEqual(-data.Darken, BodycamView.TargetExposure(data, 5f), 1e-4f);
            Assert.AreEqual(0f, BodycamView.TargetExposure(data, data.Middle), 1e-4f);
            Assert.AreEqual(0f, BodycamView.TargetExposure(data, -1f), 1e-4f);
            Assert.Less(0.004f * Mathf.Pow(2f, data.Brighten), 0.01f, "ayağın ortamı griye açılıyor");
        }
    }
}
