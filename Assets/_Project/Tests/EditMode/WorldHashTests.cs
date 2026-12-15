using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WorldHashTests
    {
        // ALTIN DEĞERLER: C# kodundan bağımsız bir Python betiğiyle hesaplandı.
        // Bu test kırılırsa hash formülü değişmiş, yani var olan TÜM DÜNYALAR değişmiş demektir.
        // Beklenen değerleri güncelleme; formülü eski haline getir.
        [TestCase(0, 0, 0, HashChannel.WallNorth, 0x238275BC38FCBE91UL)]
        [TestCase(0, 0, 0, HashChannel.WallEast, 0x2F32A78496C67C60UL)]
        [TestCase(12345, 0, 0, HashChannel.WallNorth, 0xA9FB86AFF8EE1B6DUL)]
        [TestCase(12345, 1, 2, HashChannel.WallNorth, 0x19BAC715DA135327UL)]
        [TestCase(12345, 2, 1, HashChannel.WallNorth, 0x9AA43937332AAA26UL)]
        [TestCase(12345, -1, -1, HashChannel.WallNorth, 0x34887A0EFF761B07UL)]
        [TestCase(12345, -1, -1, HashChannel.WallEast, 0x69E73C61F06932F7UL)]
        [TestCase(12345, -17, 16, HashChannel.WallEast, 0x0A26614A74FD66DFUL)]
        [TestCase(-1, 5, -7, HashChannel.WallNorth, 0x54D44B508AF3C9A5UL)]
        [TestCase(int.MinValue, int.MaxValue, int.MinValue, HashChannel.WallEast, 0xD0076CCB0820D98FUL)]
        public void Hash_AltinDegerler(int seed, int x, int y, HashChannel channel, ulong expected)
        {
            Assert.AreEqual(expected, WorldHash.Hash(seed, x, y, channel));
        }

        [Test]
        public void Mix64_BilinenSplitMix64Ciktisi()
        {
            // SplitMix64'ün seed 0 için yayımlanmış ilk çıktısı.
            Assert.AreEqual(0xE220A8397B1DCDAFUL, WorldHash.Mix64(0x9E3779B97F4A7C15UL));
        }

        [Test]
        public void KanalDegerleri_Sabittir()
        {
            Assert.AreEqual(0, (int)HashChannel.WallNorth);
            Assert.AreEqual(1, (int)HashChannel.WallEast);
        }

        [Test]
        public void Hash_GirdilerinYeriOnemlidir()
        {
            Assert.AreNotEqual(Hash(12345, 3, 8), Hash(12345, 8, 3));
            Assert.AreNotEqual(Hash(12345, -3, 8), Hash(12345, 8, -3));
            Assert.AreNotEqual(Hash(3, 8, 5), Hash(8, 3, 5));
        }

        [Test]
        public void Hash_NegatifVePozitifKoordinatFarklidir()
        {
            Assert.AreNotEqual(Hash(12345, 5, 7), Hash(12345, -5, 7));
            Assert.AreNotEqual(Hash(12345, 5, 7), Hash(12345, 5, -7));
            Assert.AreNotEqual(Hash(12345, 5, 7), Hash(12345, -5, -7));
        }

        [Test]
        public void Hash_KanallarFarklidir()
        {
            Assert.AreNotEqual(
                WorldHash.Hash(12345, 5, 7, HashChannel.WallNorth),
                WorldHash.Hash(12345, 5, 7, HashChannel.WallEast));
        }

        [Test]
        public void Hash_NegatifSeedFarkliDunyaVerir()
        {
            Assert.AreNotEqual(Hash(1, 5, 7), Hash(-1, 5, 7));
            Assert.AreEqual(Hash(-1, 5, 7), Hash(-1, 5, 7));
        }

        [Test]
        public void Hash_Izgarada_HepsiBenzersiz()
        {
            var seen = new HashSet<ulong>();
            for (int y = -256; y < 256; y++)
            {
                for (int x = -256; x < 256; x++)
                {
                    seen.Add(Hash(12345, x, y));
                }
            }

            Assert.AreEqual(512 * 512, seen.Count);
        }

        [Test]
        public void ToUnitDouble_UcDegerler()
        {
            Assert.AreEqual(0.0, WorldHash.ToUnitDouble(0UL));
            Assert.AreEqual(0.5, WorldHash.ToUnitDouble(1UL << 63));
            Assert.Less(WorldHash.ToUnitDouble(ulong.MaxValue), 1.0);
        }

        [Test]
        public void ToUnitDouble_DuzgunDagilir()
        {
            const int sampleCount = 100_000;
            const int expectedPerBucket = sampleCount / 10;
            var buckets = new int[10];
            for (int i = 0; i < sampleCount; i++)
            {
                buckets[(int)(WorldHash.ToUnitDouble(Hash(12345, i, 0)) * 10.0)]++;
            }

            TestContext.WriteLine("Kovalar: " + string.Join(", ", buckets));
            foreach (int count in buckets)
            {
                Assert.That(count, Is.EqualTo(expectedPerBucket).Within(5).Percent);
            }
        }

        private static ulong Hash(int seed, int x, int y) => WorldHash.Hash(seed, x, y, HashChannel.WallNorth);
    }
}
