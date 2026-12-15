using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Sahnenin maliyetini ölçüp test çıktısına yazar; sürümleri karşılaştırmak içindir.
    /// Süreler makineye bağlı olduğu için onlara eşik konmaz.
    /// </summary>
    public class StreamingMeasurementTests
    {
        private GameObject targetObject;
        private GameObject streamerObject;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(streamerObject);
            Object.Destroy(targetObject);
            yield return null;
        }

        // İlk tur JIT derlemesini de içerir; karşılaştırmada sonraki turlar kullanılmalı.
        [UnityTest]
        public IEnumerator Olcum_VarsayilanAyarlar([Values(1, 2, 3)] int round)
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = new Vector3(2f, 1.1f, 2f);
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            var streamer = streamerObject.AddComponent<ChunkStreamer>();
            streamer.Configure(targetObject.transform, 12345, 3, 1, 1, 2f, null, null, null, null, 128);

            var watch = Stopwatch.StartNew();
            streamerObject.SetActive(true);
            double initialMs = watch.Elapsed.TotalMilliseconds;

            double workMs = initialMs;
            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                workMs += streamer.LastBuildMs;
                Assert.Less(++frames, 20000);
            }

            int enabledColliders = 0;
            foreach (Collider item in streamerObject.GetComponentsInChildren<Collider>())
            {
                if (item.enabled) enabledColliders++;
            }

            int activeRenderers = 0;
            foreach (MeshRenderer item in streamerObject.GetComponentsInChildren<MeshRenderer>())
            {
                if (item.enabled) activeRenderers++;
            }

            TestContext.WriteLine(
                $"OLCUM tur={round} chunk={streamer.LoadedChunkCount} " +
                $"gameObject={streamerObject.GetComponentsInChildren<Transform>(true).Length} " +
                $"collider={enabledColliders} renderer={activeRenderers} " +
                $"ilk3x3Ms={initialMs:F2} toplamIsMs={workMs:F2} kare={frames}");
            Assert.Greater(enabledColliders, 0);
        }
    }
}
