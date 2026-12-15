using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    public class WorldAtmosphereTests
    {
        private GameObject root;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SisVeIsik_YuklemeYaricapindanHesaplanir()
        {
            root = new GameObject("Root");
            root.SetActive(false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);

            var streamer = root.AddComponent<ChunkStreamer>();
            streamer.Configure(root.transform, 12345, 3, 1, 2f, null, null, null, 3000, 128);
            root.AddComponent<WorldAtmosphere>().Configure(streamer, sun, camera);
            root.SetActive(true);
            yield return null;

            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual(144f, RenderSettings.fogEndDistance, 0.001f); // 0.75 * 3 * 64
            Assert.AreEqual(43.2f, RenderSettings.fogStartDistance, 0.001f);
            Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
            Assert.IsFalse(sun.enabled);
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.AreEqual(RenderSettings.fogColor, camera.backgroundColor);
        }
    }
}
