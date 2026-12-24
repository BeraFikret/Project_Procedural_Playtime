using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Oyuncuyla aynı ölçüde bir kapsül rampadan iner ve geri çıkar. CharacterMovement kullanılmaz;
    /// onun gibi her fizik adımında yalnızca yatay hız verilir.
    /// </summary>
    public class RampPhysicsTests
    {
        private const int Seed = 12345;
        private const float CapsuleHalfHeight = 1f;
        private const float LevelHeight = 3.5f;
        private const float RampRun = 12f;
        private const float MaxSeconds = 5f;

        // Rampalar varsayılan olarak kapalıdır; bu testler onları açar.
        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: true);

        private GameObject player;
        private GameObject streamerObject;
        private PhysicsMaterial noFriction;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(streamerObject);
            Object.Destroy(player);
            Object.Destroy(noFriction);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Kapsul_RampadanInerVeGeriCikar(
            [Values(RampDirection.North, RampDirection.East, RampDirection.South, RampDirection.West)] RampDirection direction,
            [Values(5f, 7.5f)] float speed)
        {
            Ramp ramp = FindRamp(direction);
            Rigidbody body = CreatePlayer();
            var motor = new PlayerMotor(body);
            ChunkStreamer streamer = CreateStreamer();

            var forward = new Vector3(ramp.StepX, 0f, ramp.StepY);
            var entry = new Vector3((ramp.EntryCell.X + 0.5f) * 4f, 1.1f, (ramp.EntryCell.Y + 0.5f) * 4f);
            Vector3 rampTop = entry + forward * 2f; // Giriş hücresinin ortasından rampanın kenarına 2 m.
            streamer.TeleportTarget(entry);

            // İniş: rampanın bitiminden 2 m sonrasına (çıkış hücresinin ortası) kadar yürü.
            var down = new WalkResult();
            yield return Walk(body, motor, rampTop, forward, forward * speed, RampRun + 2f, down);
            Assert.IsTrue(down.Arrived, $"Alt kata ulaşamadı: {body.position}");
            yield return Stand(motor);
            Assert.AreEqual(-LevelHeight, body.position.y - CapsuleHalfHeight, 0.2f);
            Assert.AreEqual(1, streamer.TargetChunk.Level);

            // Çıkış: giriş hücresine dön.
            var up = new WalkResult();
            yield return Walk(body, motor, rampTop, forward, -forward * speed, -2f, up);
            Assert.IsTrue(up.Arrived, $"Üst kata çıkamadı: {body.position}");
            yield return Stand(motor);
            Assert.AreEqual(0f, body.position.y - CapsuleHalfHeight, 0.2f);
            Assert.AreEqual(0, streamer.TargetChunk.Level);

            TestContext.WriteLine(
                $"{direction} {speed} m/s: iniş {down.Seconds:F2} sn, havada en çok {down.MaxGap:F2} m; " +
                $"çıkış {up.Seconds:F2} sn, {up.MaxGap:F2} m; en düşük ilerleme {Mathf.Min(down.MinProgress, up.MinProgress):P0}");

            // Takılma: hiçbir adımda ilerleme hızı yarının altına düşmemeli. Sıçrama: yarım metreyi geçmemeli.
            Assert.Greater(down.MinProgress, 0.5f);
            Assert.Greater(up.MinProgress, 0.5f);
            Assert.Less(Mathf.Max(down.MaxGap, up.MaxGap), 0.5f);
        }

        private sealed class WalkResult
        {
            public bool Arrived;
            public float Seconds;
            public float MaxGap;
            public float MinProgress = 1f;
        }

        // along: rampa kenarından iniş yönünde yatay uzaklık. Hedefe varınca ya da süre dolunca biter.
        private static IEnumerator Walk(
            Rigidbody body, PlayerMotor motor, Vector3 rampTop, Vector3 forward, Vector3 velocity, float targetAlong, WalkResult result)
        {
            float directionSign = Mathf.Sign(Vector3.Dot(velocity, forward));
            float speed = velocity.magnitude;
            var wait = new WaitForFixedUpdate();
            yield return wait;

            while (result.Seconds < MaxSeconds)
            {
                float previous = Vector3.Dot(body.position - rampTop, forward);
                // CharacterMovement'ın kuralı (PlayerMotor); 5 m/sn üstü koşudur.
                motor.Step(velocity / speed, speed, speed > 5f);
                yield return wait;

                float along = Vector3.Dot(body.position - rampTop, forward);
                result.Seconds += Time.fixedDeltaTime;
                result.MinProgress = Mathf.Min(
                    result.MinProgress, (along - previous) * directionSign / (speed * Time.fixedDeltaTime));
                result.MaxGap = Mathf.Max(result.MaxGap, GapAboveSurface(body.position, along));

                if ((along - targetAlong) * directionSign >= 0f)
                {
                    result.Arrived = true;
                    yield break;
                }
            }
        }

        private static IEnumerator Stand(PlayerMotor motor)
        {
            var wait = new WaitForFixedUpdate();
            for (int i = 0; i < 50; i++)
            {
                motor.Step(Vector3.zero, 0f, false);
                yield return wait;
            }
        }

        // Kapsülün altı ile, altındaki yüzey arasındaki dik boşluk (eğimde yuvarlak uç biraz yukarıda durur).
        private static float GapAboveSurface(Vector3 position, float along)
        {
            float surface = -LevelHeight * Mathf.Clamp01(along / RampRun);
            return position.y - CapsuleHalfHeight - surface;
        }

        private static Ramp FindRamp(RampDirection direction)
        {
            for (int radius = 0; radius <= 10; radius++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (ConnectorRules.TryGetDownRamp(
                            Settings, Seed, new LevelChunkCoord(0, x, y), out Ramp ramp) &&
                            ramp.Direction == direction)
                        {
                            return ramp;
                        }
                    }
                }
            }

            Assert.Fail($"{direction} yönünde rampa bulunamadı.");
            return default;
        }

        // Ölçüler ve Rigidbody ayarları sahnedeki Player ile aynıdır.
        private Rigidbody CreatePlayer()
        {
            noFriction = new PhysicsMaterial
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };

            player = new GameObject("Player");
            player.transform.position = new Vector3(2f, 1.1f, 2f);
            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f;
            capsule.height = 2f * CapsuleHalfHeight;
            capsule.sharedMaterial = noFriction;

            var body = player.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            return body;
        }

        private ChunkStreamer CreateStreamer()
        {
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            var streamer = streamerObject.AddComponent<ChunkStreamer>();
            streamer.Configure(player.transform, Seed, 3, 1, 1, 2f, null, null, null, null, 128, Settings);
            streamerObject.SetActive(true);
            return streamer;
        }
    }
}
