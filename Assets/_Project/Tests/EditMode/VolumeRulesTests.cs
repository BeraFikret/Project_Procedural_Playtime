using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class VolumeRulesTests
    {
        private const int Seed = 12345;
        private const int Size = 16;
        private const int Radius = 20;
        private const int Levels = 5;

        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: false, enableVolumes: true);
        private static readonly WorldSettings Plain = new WorldSettings(enableRamps: false, enableVolumes: false);
        private static readonly WorldSettings RampsOnly = new WorldSettings(enableRamps: true, enableVolumes: false);
        private static readonly WorldSettings Both = new WorldSettings(enableRamps: true, enableVolumes: true);

        [Test]
        public void Determinizm_SorguSirasindanBagimsiz()
        {
            var first = new Dictionary<LevelChunkCoord, List<VolumeSpec>>();
            foreach (LevelChunkCoord coord in Chunks(5, Levels)) first[coord] = OwnVolumes(Settings, Seed, coord);

            var reversed = new List<LevelChunkCoord>(first.Keys);
            reversed.Reverse();
            var fresh = new WorldSettings(enableRamps: false, enableVolumes: true);
            foreach (LevelChunkCoord coord in reversed)
            {
                CollectionAssert.AreEqual(first[coord], OwnVolumes(fresh, Seed, coord), $"{coord}");
            }
        }

        [Test]
        public void YerlesimKurallari_AyakIziKatSayisiVeYukseklik()
        {
            var spans = new int[4];
            foreach (LevelChunkCoord coord in Chunks(Radius, Levels))
            {
                foreach (VolumeSpec volume in OwnVolumes(Settings, Seed, coord))
                {
                    Assert.AreEqual(coord.Level, volume.FloorLevel);
                    Assert.That(volume.LevelSpan, Is.InRange(1, 3));
                    Assert.GreaterOrEqual(volume.TopLevel, 0);
                    if (coord.Level == 0) Assert.AreEqual(1, volume.LevelSpan);
                    spans[volume.LevelSpan]++;

                    // Ayak izi tek chunk'ta; chunk kenarında en az 1 hücre boşluk var.
                    Assert.That(volume.SizeX, Is.InRange(2, 5));
                    Assert.That(volume.SizeY, Is.InRange(2, 5));
                    Assert.AreEqual(coord.Chunk, WorldMath.CellToChunk(volume.MinCell, Size));
                    Assert.GreaterOrEqual(Mod(volume.MinCell.X), 1);
                    Assert.GreaterOrEqual(Mod(volume.MinCell.Y), 1);
                    Assert.LessOrEqual(Mod(volume.MinCell.X) + volume.SizeX - 1, Size - 2);
                    Assert.LessOrEqual(Mod(volume.MinCell.Y) + volume.SizeY - 1, Size - 2);

                    double height = volume.ClearHeightMeters;
                    Assert.That(height, Is.InRange(2.5, volume.LevelSpan * 3.5 - 0.5));
                    Assert.AreEqual(Math.Round(height * 2.0), height * 2.0, 1e-9);
                }
            }

            TestContext.WriteLine($"Kat sayısına göre hacim: 1={spans[1]}, 2={spans[2]}, 3={spans[3]}");
            Assert.Greater(spans[1], 0);
            Assert.Greater(spans[2], 0);
            Assert.Greater(spans[3], 0);
        }

        // Kapladığı her (kat, hücre) bir kez sayılır; değen (çapraz dahil) başka hacim de olmamalı.
        [Test]
        public void Hacimler_KesismezVeBirbirineDegmez()
        {
            var owners = new Dictionary<(int level, int x, int y), VolumeSpec>();
            foreach (LevelChunkCoord coord in Chunks(Radius, Levels))
            {
                foreach (VolumeSpec volume in OwnVolumes(Settings, Seed, coord))
                {
                    for (int level = volume.TopLevel; level <= volume.FloorLevel; level++)
                    {
                        for (int y = 0; y < volume.SizeY; y++)
                        {
                            for (int x = 0; x < volume.SizeX; x++)
                            {
                                var key = (level, volume.MinCell.X + x, volume.MinCell.Y + y);
                                if (owners.ContainsKey(key)) Assert.Fail($"{volume} / {owners[key]}");
                                owners.Add(key, volume);
                            }
                        }
                    }
                }
            }

            Assert.Greater(owners.Count, 0);
            foreach (KeyValuePair<(int level, int x, int y), VolumeSpec> pair in owners)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var key = (pair.Key.level, pair.Key.x + dx, pair.Key.y + dy);
                        if (owners.TryGetValue(key, out VolumeSpec other) && other != pair.Value)
                        {
                            Assert.Fail($"{pair.Value} / {other}");
                        }
                    }
                }
            }
        }

        // Üç sorgu (hacmin kendisi, chunk listesi, hücre) her katta aynı cevabı vermeli.
        [Test]
        public void UstKatlar_AsagidanGelenHacmiBilir()
        {
            int reaching = 0;
            var collected = new List<VolumeSpec>();
            foreach (LevelChunkCoord coord in Chunks(4, 4))
            {
                var expected = new HashSet<VolumeSpec>();
                for (int floor = coord.Level; floor <= coord.Level + 2; floor++)
                {
                    foreach (VolumeSpec volume in OwnVolumes(Settings, Seed, new LevelChunkCoord(floor, coord.Chunk)))
                    {
                        if (volume.TopLevel > coord.Level) continue;
                        expected.Add(volume);
                        if (floor > coord.Level) reaching++;
                    }
                }

                VolumeRules.CollectVolumes(Settings, Seed, coord, collected);
                CollectionAssert.AreEquivalent(expected, collected, $"{coord}");

                CellCoord origin = WorldMath.ChunkOriginCell(coord.Chunk, Size);
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var cell = new CellCoord(origin.X + x, origin.Y + y);
                        bool found = VolumeRules.TryGetVolumeAt(Settings, Seed, coord.Level, cell, out VolumeSpec volume);
                        bool shouldFind = false;
                        foreach (VolumeSpec item in expected)
                        {
                            if (!item.ContainsCell(cell)) continue;
                            shouldFind = true;
                            Assert.AreEqual(item, volume);
                        }

                        Assert.AreEqual(shouldFind, found, $"{coord} {cell}");
                    }
                }
            }

            Assert.Greater(reaching, 0);
        }

        [Test]
        public void SpawnCevresindeHacimYok()
        {
            for (int seed = 0; seed < 3000; seed++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    for (int x = -2; x <= 2; x++)
                    {
                        bool found = VolumeRules.TryGetVolumeAt(Settings, seed, 0, new CellCoord(x, y), out _);
                        if (found) Assert.Fail($"seed {seed}, hücre ({x}, {y})");
                    }
                }
            }
        }

        [Test]
        public void SeedVeKat_SonucuDegistirir()
        {
            int differentSeed = 0;
            int differentLevel = 0;
            foreach (LevelChunkCoord coord in Chunks(5, 1))
            {
                var level3 = new LevelChunkCoord(3, coord.Chunk);
                var level4 = new LevelChunkCoord(4, coord.Chunk);
                if (!SamePlaces(OwnVolumes(Settings, Seed, level3), OwnVolumes(Settings, Seed + 1, level3))) differentSeed++;
                if (!SamePlaces(OwnVolumes(Settings, Seed, level3), OwnVolumes(Settings, Seed, level4))) differentLevel++;
            }

            // 121 chunk; bir kısmı iki tarafta da boştur.
            Assert.Greater(differentSeed, 60);
            Assert.Greater(differentLevel, 60);
        }

        // Elemeden önce beklenen: 2 yer x 0.5 = chunk başına 1. Eleme bunu azaltır, artıramaz.
        [Test]
        public void HacimOrani_BeklenenAralikta([Values(0, 1, 2, 4)] int level)
        {
            int count = 0;
            int chunks = 0;
            for (int y = -Radius; y <= Radius; y++)
            {
                for (int x = -Radius; x <= Radius; x++)
                {
                    count += OwnVolumes(Settings, Seed, new LevelChunkCoord(level, x, y)).Count;
                    chunks++;
                }
            }

            double ratio = (double)count / chunks;
            TestContext.WriteLine($"Kat {level}: chunk başına {ratio:F2} hacim");
            Assert.That(ratio, Is.InRange(0.5, 1.05));
        }

        [TestCase(0, 1, 2.5, 3.0)]
        [TestCase(0, 1, 3.0, 3.5)]      // Kat 0'ın tavan plakasıyla hizalı.
        [TestCase(1, 1, 3.0, 0.0)]      // Kat 0'ın zeminiyle hizalı.
        [TestCase(1, 2, 6.5, 3.5)]
        [TestCase(2, 2, 4.0, -2.5)]
        [TestCase(2, 2, 6.5, 0.0)]
        [TestCase(5, 3, 10.0, -7.0)]    // Kat 2'nin zeminiyle hizalı.
        [TestCase(5, 3, 7.0, -10.0)]
        public void TavanPlakasi_UstYuzu(int floorLevel, int span, double clearHeight, double expectedY)
        {
            var volume = new VolumeSpec(floorLevel, span, new CellCoord(1, 1), 2, 2, clearHeight);
            Assert.AreEqual(expectedY, volume.CeilingPlateTopY(Settings), 1e-9);
        }

        [TestCase(0, 2)]
        [TestCase(1, 3)]
        [TestCase(5, 4)]
        [TestCase(5, 0)]
        public void GecersizKatSayisi_HataVerir(int floorLevel, int span)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new VolumeSpec(floorLevel, span, new CellCoord(1, 1), 2, 2, 3.0));
        }

        [Test]
        public void DuvarKurali_IciAcik_SiniriRastgele_AlcakUstuKapali()
        {
            int interior = 0;
            int closed = 0;
            int openBorder = 0;
            int wallBorder = 0;
            foreach (LevelChunkCoord coord in Chunks(5, 4))
            {
                foreach (VolumeSpec volume in OwnVolumes(Settings, Seed, coord))
                {
                    for (int level = volume.TopLevel; level <= volume.FloorLevel; level++)
                    {
                        double opening = volume.ClearHeightMeters - (volume.FloorLevel - level) * 3.5;
                        foreach ((CellCoord cell, WallAxis axis, bool isInside) in EdgesOf(volume))
                        {
                            bool wall = WallRules.HasWall(Settings, Seed, level, cell, axis);
                            if (isInside)
                            {
                                Assert.IsFalse(wall, $"{volume} kat {level} {cell}");
                                interior++;
                            }
                            else if (opening < 2.5)
                            {
                                Assert.IsTrue(wall, $"{volume} kat {level} {cell}");
                                closed++;
                            }
                            else
                            {
                                // Hacimler yokken çıkan rastgele duvarın aynısı.
                                Assert.AreEqual(WallRules.HasWall(Plain, Seed, level, cell, axis), wall);
                                if (wall) wallBorder++;
                                else openBorder++;
                            }
                        }
                    }
                }
            }

            Assert.Greater(interior, 0);
            Assert.Greater(closed, 0);
            Assert.AreEqual(0.35, (double)wallBorder / (wallBorder + openBorder), 0.05);
        }

        [Test]
        public void HacmeDegmeyenKenarlar_HacimsizDunyaylaAyni()
        {
            foreach (LevelChunkCoord coord in Chunks(3, 3))
            {
                ChunkData with = LevelChunkGenerator.Generate(Settings, Seed, coord);
                ChunkData without = LevelChunkGenerator.Generate(Plain, Seed, coord);
                CellCoord origin = WorldMath.ChunkOriginCell(coord.Chunk, Size);
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var cell = new CellCoord(origin.X + x, origin.Y + y);

                        // Toplu üretim ile tek kenar sorgusu aynı cevabı vermeli.
                        Assert.AreEqual(
                            WallRules.HasWall(Settings, Seed, coord.Level, cell, WallAxis.North), with.HasNorthWall(x, y));
                        Assert.AreEqual(
                            WallRules.HasWall(Settings, Seed, coord.Level, cell, WallAxis.East), with.HasEastWall(x, y));

                        if (IsVolume(coord.Level, cell)) continue;
                        if (!IsVolume(coord.Level, new CellCoord(cell.X, cell.Y + 1)))
                        {
                            Assert.AreEqual(without.HasNorthWall(x, y), with.HasNorthWall(x, y));
                        }

                        if (!IsVolume(coord.Level, new CellCoord(cell.X + 1, cell.Y)))
                        {
                            Assert.AreEqual(without.HasEastWall(x, y), with.HasEastWall(x, y));
                        }
                    }
                }
            }
        }

        [Test]
        public void HacimVeRampaKapali_KatSifirTekKatliDunyaylaAyni()
        {
            foreach (LevelChunkCoord coord in Chunks(5, 1))
            {
                ChunkData old = ChunkGenerator.Generate(Plain, Seed, coord.Chunk);
                ChunkData level0 = LevelChunkGenerator.Generate(Plain, Seed, coord);
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        Assert.AreEqual(old.HasNorthWall(x, y), level0.HasNorthWall(x, y));
                        Assert.AreEqual(old.HasEastWall(x, y), level0.HasEastWall(x, y));
                    }
                }
            }
        }

        [Test]
        public void RampaKapaliyken_HicRampaYok()
        {
            Assert.IsFalse(WorldSettings.Default.EnableRamps);
            foreach (LevelChunkCoord coord in Chunks(Radius, 3))
            {
                ChunkConnectors connectors = ConnectorRules.GetConnectors(Settings, Seed, coord);
                Assert.IsFalse(connectors.Down.HasValue || connectors.FromAbove.HasValue, $"{coord}");
            }

            Assert.IsFalse(ConnectorRules.TryFindNearestDownRamp(Settings, Seed, 0, new CellCoord(0, 0), 8, out _));
        }

        [Test]
        public void RampaVeHacimCakisirsa_HacimKazanir()
        {
            int kept = 0;
            int cancelled = 0;
            foreach (LevelChunkCoord coord in Chunks(8, 3))
            {
                // Rampalar hacimleri değiştirmemeli.
                CollectionAssert.AreEqual(OwnVolumes(Settings, Seed, coord), OwnVolumes(Both, Seed, coord));

                if (!ConnectorRules.TryGetDownRamp(Both, Seed, coord, out Ramp ramp))
                {
                    if (ConnectorRules.TryGetDownRamp(RampsOnly, Seed, coord, out _)) cancelled++;
                    continue;
                }

                // Kalan rampanın girişi, şeridi ve inişi iki katta da hacimlerin dışındadır.
                kept++;
                for (int along = -1; along <= Ramp.LengthInCells; along++)
                {
                    CellCoord cell = ramp.CellAlong(along);
                    for (int level = coord.Level; level <= coord.Level + 1; level++)
                    {
                        bool found = VolumeRules.TryGetVolumeAt(Both, Seed, level, cell, out VolumeSpec volume);
                        Assert.IsFalse(found, $"{ramp} / {volume}");
                    }
                }
            }

            TestContext.WriteLine($"Kalan rampa {kept}, hacim yüzünden iptal {cancelled}");
            Assert.Greater(kept, 0);
            Assert.Greater(cancelled, 0);
        }

        [Test]
        public void EnYakinHacim_KabaKuvvetleAynidir()
        {
            var from = new CellCoord(5, -7);
            for (int level = 0; level <= 2; level++)
            {
                int best = int.MaxValue;
                foreach (LevelChunkCoord coord in Chunks(6, level + 3))
                {
                    foreach (VolumeSpec volume in OwnVolumes(Settings, Seed, coord))
                    {
                        if (volume.LevelSpan < 2 || !volume.OccupiesLevel(level)) continue;
                        int distance = volume.DistanceToCell(from);
                        if (distance > 0) best = Math.Min(best, distance);
                    }
                }

                Assert.IsTrue(VolumeRules.TryFindNearest(Settings, Seed, level, from, 2, 6, out VolumeSpec nearest));
                Assert.AreEqual(best, nearest.DistanceToCell(from));
                Assert.GreaterOrEqual(nearest.LevelSpan, 2);
                Assert.IsTrue(nearest.OccupiesLevel(level));
            }
        }

        [Test]
        public void AyarSinirlari_HataVerir()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(volumeProbability: 1.01));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(maxVolumesPerChunk: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(maxVolumeLevelSpan: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(maxVolumeLevelSpan: 4));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WorldSettings(minVolumeSizeCells: 3, maxVolumeSizeCells: 2));
        }

        private static IEnumerable<LevelChunkCoord> Chunks(int radius, int levels)
        {
            for (int level = 0; level < levels; level++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++) yield return new LevelChunkCoord(level, x, y);
                }
            }
        }

        // Zemini bu kat-chunk'ta olan hacimler.
        private static List<VolumeSpec> OwnVolumes(WorldSettings settings, int seed, LevelChunkCoord coord)
        {
            var volumes = new List<VolumeSpec>();
            for (int slot = 0; slot < settings.MaxVolumesPerChunk; slot++)
            {
                if (VolumeRules.TryGetVolume(settings, seed, coord, slot, out VolumeSpec volume)) volumes.Add(volume);
            }

            return volumes;
        }

        // Ayak izine değen bütün kenarlar; isInside: iki yanı da hacmin içinde.
        private static IEnumerable<(CellCoord cell, WallAxis axis, bool isInside)> EdgesOf(VolumeSpec volume)
        {
            for (int y = -1; y < volume.SizeY; y++)
            {
                for (int x = -1; x < volume.SizeX; x++)
                {
                    var cell = new CellCoord(volume.MinCell.X + x, volume.MinCell.Y + y);
                    bool inside = volume.ContainsCell(cell);
                    bool northInside = volume.ContainsCell(new CellCoord(cell.X, cell.Y + 1));
                    bool eastInside = volume.ContainsCell(new CellCoord(cell.X + 1, cell.Y));
                    if (inside || northInside) yield return (cell, WallAxis.North, inside && northInside);
                    if (inside || eastInside) yield return (cell, WallAxis.East, inside && eastInside);
                }
            }
        }

        // Kat numarası hariç: yer ve boyut aynı mı?
        private static bool SamePlaces(List<VolumeSpec> a, List<VolumeSpec> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].MinCell != b[i].MinCell || a[i].SizeX != b[i].SizeX || a[i].SizeY != b[i].SizeY) return false;
            }

            return true;
        }

        private static bool IsVolume(int level, CellCoord cell) =>
            VolumeRules.TryGetVolumeAt(Settings, Seed, level, cell, out _);

        private static int Mod(int value) => ((value % Size) + Size) % Size;
    }
}
