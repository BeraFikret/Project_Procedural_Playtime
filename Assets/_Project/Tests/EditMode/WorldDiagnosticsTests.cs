using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Asıl amacı sayıları ve haritayı test çıktısına yazmak olan gevşek kontroller.</summary>
    public class WorldDiagnosticsTests
    {
        [Test]
        public void OrijindenErisilebilenOran(
            [Values(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12345)] int seed)
        {
            // radius 64 → 129x129 hücre.
            double ratio = ReachabilityAnalyzer.ReachableRatio(WorldSettings.Default, seed, 64);
            TestContext.WriteLine($"Seed {seed}: erişilebilir oran = {ratio:F4}");
            Assert.Greater(ratio, 0.20);
        }

        [Test]
        public void AsciiHarita_Seed12345()
        {
            // 41x21 hücre.
            string map = AsciiMapRenderer.Render(WorldSettings.Default, 12345, 20, 10);
            TestContext.WriteLine("Seed 12345, kuzey üstte, @@ = orijin hücresi");
            TestContext.WriteLine(map);

            string[] lines = map.Split('\n');
            Assert.AreEqual(21 * 2 + 1 + 1, lines.Length); // Son satır sonundan sonraki boş parça dahil.
            Assert.AreEqual(41 * 3 + 1, lines[0].Length);
            StringAssert.Contains("@@", map);
        }
    }
}
