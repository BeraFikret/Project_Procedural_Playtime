using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Rampanın yeri, iptal kuralı ve duvarlara etkisi.</summary>
    public class ConnectorRulesTests
    {
        private const int Seed = 12345;
        private const int Size = 16;
        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: true, enableVolumes: false);

        [Test]
        public void AyniGirdi_AyniRampa_FarkliSeedYaDaKat_FarkliRampalar()
        {
            List<Ramp> first = AllRamps(Seed, 0);
            CollectionAssert.AreEqual(first, AllRamps(Seed, 0));

            AssertMostlyDifferent(first, AllRamps(Seed + 1, 0));
            AssertMostlyDifferent(first, AllRamps(Seed, 1));
        }

        [Test]
        public void Serit_ChunkKenarHucrelerineTasmaz_InisAlaniChunkIcindedir([Values(0, 1, 4)] int level)
        {
            var directions = new HashSet<RampDirection>();
            foreach (ChunkCoord chunk in Chunks())
            {
                if (!ConnectorRules.TryGetDownRamp(Settings, Seed, new LevelChunkCoord(level, chunk), out Ramp ramp)) continue;

                directions.Add(ramp.Direction);
                Assert.AreEqual(level, ramp.UpperLevel);
                foreach (CellCoord cell in StripCells(ramp))
                {
                    Assert.That(cell.X - chunk.X * Size, Is.InRange(1, 14), $"{ramp}");
                    Assert.That(cell.Y - chunk.Y * Size, Is.InRange(1, 14), $"{ramp}");
                }

                foreach (CellCoord cell in LandingCells(ramp))
                {
                    Assert.That(cell.X - chunk.X * Size, Is.InRange(0, 15), $"{ramp}");
                    Assert.That(cell.Y - chunk.Y * Size, Is.InRange(0, 15), $"{ramp}");
                }
            }

            Assert.AreEqual(4, directions.Count, "Dört yönün hepsi görülmeli.");
        }

        [Test]
        public void RampaOrani_OlasiligaYakindir()
        {
            // 41x41 = 1681 chunk; 0.5 olasılıkta standart sapma ~0.012.
            int candidates = 0;
            for (int level = 0; level < 5; level++)
            {
                int levelCandidates = 0;
                int ramps = 0;
                foreach (ChunkCoord chunk in Chunks())
                {
                    var coord = new LevelChunkCoord(level, chunk);
                    if (ConnectorRules.TryGetCandidate(Settings, Seed, coord, out _)) levelCandidates++;
                    if (ConnectorRules.TryGetDownRamp(Settings, Seed, coord, out _)) ramps++;
                }

                double candidateRatio = levelCandidates / 1681.0;
                double ratio = ramps / 1681.0;
                TestContext.WriteLine($"Kat {level}: aday {candidateRatio:F3}, iptalden sonra {ratio:F3}");
                Assert.That(candidateRatio, Is.EqualTo(0.5).Within(0.05));
                Assert.That(ratio, Is.InRange(0.35, 0.55));
                candidates += levelCandidates;
            }

            Assert.That(candidates / (5 * 1681.0), Is.EqualTo(0.5).Within(0.02));
        }

        [TestCase(0.0, 0)]
        [TestCase(1.0, 1680)] // Yalnızca spawn chunk'ı iptal olabilir.
        public void Olasilik_UcDegerler(double probability, int minimum)
        {
            var settings = new WorldSettings(rampProbability: probability, enableRamps: true, enableVolumes: false);
            int count = 0;
            foreach (ChunkCoord chunk in Chunks())
            {
                if (ConnectorRules.TryGetDownRamp(settings, Seed, new LevelChunkCoord(0, chunk), out _)) count++;
            }

            Assert.That(count, Is.InRange(minimum, probability > 0.0 ? 1681 : 0));
        }

        // İptal kuralı burada bağımsız yazıldı: kat 0'dan aşağı, hücre kümeleriyle.
        [Test]
        public void IptalKurali_UsttenAltaKaba_KuvvetleAynidir()
        {
            int cancelled = 0;
            int restoredByCancelledParent = 0;
            foreach (ChunkCoord chunk in Chunks())
            {
                var reserved = new HashSet<CellCoord>();
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++) reserved.Add(new CellCoord(x, y));
                }

                bool parentCancelled = false;
                Ramp parentCandidate = default;
                for (int level = 0; level < 8; level++)
                {
                    var coord = new LevelChunkCoord(level, chunk);
                    bool hasCandidate = ConnectorRules.TryGetCandidate(Settings, Seed, coord, out Ramp candidate);
                    bool expected = hasCandidate && !Touches(candidate, reserved);
                    Assert.AreEqual(expected, ConnectorRules.TryGetDownRamp(Settings, Seed, coord, out Ramp actual), $"{coord}");
                    if (hasCandidate && !expected) cancelled++;
                    if (expected && parentCancelled && Touches(candidate, ReservedBy(parentCandidate))) restoredByCancelledParent++;

                    reserved.Clear();
                    if (expected)
                    {
                        Assert.AreEqual(candidate, actual);
                        reserved = ReservedBy(actual);
                    }

                    parentCancelled = hasCandidate && !expected;
                    parentCandidate = candidate;
                }
            }

            // Üstteki de iptalse alttaki yaşar: zincirin iki dalı da gerçekten denenmiş olmalı.
            Assert.Greater(cancelled, 0);
            Assert.Greater(restoredByCancelledParent, 0);
            TestContext.WriteLine($"iptal={cancelled}, üstü iptal olduğu için kalan={restoredByCancelledParent}");
        }

        [Test]
        public void SpawnBlogu_KatSifirdaKorunur()
        {
            // Çok sayıda seed: spawn chunk'ındaki rampa hiçbir zaman bloğun kenarlarına duvar koymamalı.
            for (int seed = 0; seed < 300; seed++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        var cell = new CellCoord(x, y);
                        foreach (CellCoord neighbor in Neighbors(cell))
                        {
                            Assert.IsFalse(WallRules.HasWallBetween(Settings, seed, 0, cell, neighbor), $"{seed} {cell}");
                        }
                    }
                }
            }
        }

        [Test]
        public void KorkulukVeInisAlani_IkiKattaDaDogru([Values(0, 1, 3)] int level)
        {
            int checkedRamps = 0;
            foreach (ChunkCoord chunk in Chunks())
            {
                if (!ConnectorRules.TryGetDownRamp(Settings, Seed, new LevelChunkCoord(level, chunk), out Ramp ramp)) continue;

                checkedRamps++;
                List<CellCoord> strip = StripCells(ramp);
                List<CellCoord> landing = LandingCells(ramp);
                foreach (CellCoord cell in strip)
                {
                    foreach (CellCoord neighbor in Neighbors(cell))
                    {
                        bool inside = strip.Contains(neighbor);
                        bool upperOpen = inside || neighbor == ramp.EntryCell;
                        bool lowerOpen = inside || neighbor == landing[1];
                        Assert.AreEqual(!upperOpen, WallRules.HasWallBetween(Settings, Seed, level, cell, neighbor), $"üst {ramp}");
                        Assert.AreEqual(!lowerOpen, WallRules.HasWallBetween(Settings, Seed, level + 1, cell, neighbor), $"alt {ramp}");
                    }
                }

                foreach (CellCoord cell in landing)
                {
                    foreach (CellCoord neighbor in Neighbors(cell))
                    {
                        Assert.IsFalse(WallRules.HasWallBetween(Settings, Seed, level + 1, cell, neighbor), $"iniş {ramp}");
                    }
                }
            }

            Assert.Greater(checkedRamps, 500);
        }

        [Test]
        public void KatSifir_RampayaDegmeyenHerKenar_EskisiyleAynidir()
        {
            var touched = new HashSet<CellCoord>();
            foreach (ChunkCoord chunk in Chunks())
            {
                if (ConnectorRules.TryGetDownRamp(Settings, Seed, new LevelChunkCoord(0, chunk), out Ramp ramp))
                {
                    touched.UnionWith(StripCells(ramp));
                }
            }

            int same = 0;
            for (int y = -150; y <= 150; y++)
            {
                for (int x = -150; x <= 150; x++)
                {
                    var cell = new CellCoord(x, y);
                    foreach (WallAxis axis in new[] { WallAxis.North, WallAxis.East })
                    {
                        CellCoord neighbor = axis == WallAxis.North ? new CellCoord(x, y + 1) : new CellCoord(x + 1, y);
                        if (touched.Contains(cell) || touched.Contains(neighbor)) continue;

                        Assert.AreEqual(
                            WallRules.HasWall(Settings, Seed, cell, axis),
                            WallRules.HasWall(Settings, Seed, 0, cell, axis), $"{cell} {axis}");
                        same++;
                    }
                }
            }

            Assert.Greater(same, 150_000);
        }

        [Test]
        public void RampasizDunya_KatSifirChunklari_EskisiyleBirebirAynidir()
        {
            var settings = new WorldSettings(rampProbability: 0.0, enableRamps: true, enableVolumes: false);
            for (int y = -4; y <= 4; y++)
            {
                for (int x = -4; x <= 4; x++)
                {
                    ChunkData old = ChunkGenerator.Generate(settings, Seed, new ChunkCoord(x, y));
                    Assert.IsTrue(old.ContentEquals(
                        LevelChunkGenerator.Generate(settings, Seed, new LevelChunkCoord(0, x, y))));
                    Assert.IsFalse(old.ContentEquals(
                        LevelChunkGenerator.Generate(settings, Seed, new LevelChunkCoord(1, x, y))));
                }
            }
        }

        // Sınır kenarları dahil: chunk'ın içeriği tek tek sorulan duvar kuralıyla aynı olmalı.
        [Test]
        public void LevelChunk_DuvarKuraliylaAyni([Values(0, 1, 2)] int level)
        {
            for (int chunkY = -6; chunkY <= 6; chunkY++)
            {
                for (int chunkX = -6; chunkX <= 6; chunkX++)
                {
                    var coord = new LevelChunkCoord(level, chunkX, chunkY);
                    ChunkData chunk = LevelChunkGenerator.Generate(Settings, Seed, coord);
                    Assert.IsTrue(chunk.ContentEquals(LevelChunkGenerator.Generate(Settings, Seed, coord)));
                    for (int y = 0; y < Size; y++)
                    {
                        for (int x = 0; x < Size; x++)
                        {
                            var cell = new CellCoord(chunkX * Size + x, chunkY * Size + y);
                            Assert.AreEqual(WallRules.HasWall(Settings, Seed, level, cell, WallAxis.North), chunk.HasNorthWall(x, y));
                            Assert.AreEqual(WallRules.HasWall(Settings, Seed, level, cell, WallAxis.East), chunk.HasEastWall(x, y));
                        }
                    }
                }
            }
        }

        [TestCase(0, 0, 0)]
        [TestCase(0, 100, -75)]
        [TestCase(2, -31, 15)]
        public void EnYakinRampa_KabaKuvvetleAynidir(int level, int x, int y)
        {
            var from = new CellCoord(x, y);
            double best = double.MaxValue;
            foreach (Ramp ramp in AllRamps(Seed, level))
            {
                best = Math.Min(best, SquaredDistance(from, ramp.TopCell));
            }

            Assert.IsTrue(ConnectorRules.TryFindNearestDownRamp(Settings, Seed, level, from, 8, out Ramp nearest));
            Assert.AreEqual(best, SquaredDistance(from, nearest.TopCell));
        }

        [Test]
        public void EnYakinRampa_HicYoksaFalse()
        {
            var settings = new WorldSettings(rampProbability: 0.0, enableRamps: true, enableVolumes: false);
            Assert.IsFalse(ConnectorRules.TryFindNearestDownRamp(settings, Seed, 0, new CellCoord(0, 0), 3, out _));
        }

        [TestCase(-0.01)]
        [TestCase(1.01)]
        [TestCase(double.NaN)]
        public void GecersizOlasilik_IstisnaFirlatir(double probability)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(rampProbability: probability));
            Assert.AreEqual(0.5, WorldSettings.Default.RampProbability);
        }

        private static bool Touches(Ramp ramp, HashSet<CellCoord> reserved)
        {
            foreach (CellCoord cell in StripCells(ramp))
            {
                if (reserved.Contains(cell)) return true;
                foreach (CellCoord neighbor in Neighbors(cell))
                {
                    if (reserved.Contains(neighbor)) return true;
                }
            }

            return false;
        }

        private static HashSet<CellCoord> ReservedBy(Ramp ramp)
        {
            var cells = new HashSet<CellCoord>(StripCells(ramp));
            cells.UnionWith(LandingCells(ramp));
            return cells;
        }

        private static void AssertMostlyDifferent(List<Ramp> a, List<Ramp> b)
        {
            var cells = new HashSet<CellCoord>();
            foreach (Ramp ramp in a) cells.Add(ramp.TopCell);

            int shared = 0;
            foreach (Ramp ramp in b)
            {
                if (cells.Contains(ramp.TopCell)) shared++;
            }

            Assert.Less(shared, b.Count / 10);
        }

        private static List<Ramp> AllRamps(int seed, int level)
        {
            var ramps = new List<Ramp>();
            foreach (ChunkCoord chunk in Chunks())
            {
                if (ConnectorRules.TryGetDownRamp(Settings, seed, new LevelChunkCoord(level, chunk), out Ramp ramp)) ramps.Add(ramp);
            }

            return ramps;
        }

        private static IEnumerable<ChunkCoord> Chunks()
        {
            for (int y = -20; y <= 20; y++)
            {
                for (int x = -20; x <= 20; x++) yield return new ChunkCoord(x, y);
            }
        }

        // Şerit ve iniş alanı üretim kodundan bağımsız, yön tablosuyla hesaplanır.
        private static List<CellCoord> StripCells(Ramp ramp)
        {
            GetStep(ramp.Direction, out int stepX, out int stepY);
            var cells = new List<CellCoord>();
            for (int i = 0; i < 3; i++) cells.Add(new CellCoord(ramp.TopCell.X + stepX * i, ramp.TopCell.Y + stepY * i));
            return cells;
        }

        // Ortadaki (indeks 1) çıkış hücresidir.
        private static List<CellCoord> LandingCells(Ramp ramp)
        {
            GetStep(ramp.Direction, out int stepX, out int stepY);
            var cells = new List<CellCoord>();
            for (int side = -1; side <= 1; side++)
            {
                cells.Add(new CellCoord(
                    ramp.TopCell.X + stepX * 3 + stepY * side, ramp.TopCell.Y + stepY * 3 + stepX * side));
            }

            return cells;
        }

        private static void GetStep(RampDirection direction, out int stepX, out int stepY)
        {
            stepX = direction == RampDirection.East ? 1 : direction == RampDirection.West ? -1 : 0;
            stepY = direction == RampDirection.North ? 1 : direction == RampDirection.South ? -1 : 0;
        }

        private static CellCoord[] Neighbors(CellCoord cell) => new[]
        {
            new CellCoord(cell.X + 1, cell.Y),
            new CellCoord(cell.X - 1, cell.Y),
            new CellCoord(cell.X, cell.Y + 1),
            new CellCoord(cell.X, cell.Y - 1),
        };

        private static double SquaredDistance(CellCoord a, CellCoord b)
        {
            double dx = a.X - b.X;
            double dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }
    }
}
