using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class VolumeGeometryTests
    {
        private const int Seed = 12345;
        private const double Cell = 4.0;
        private const double Side = 64.0;
        private const double Epsilon = 1e-3;

        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: false, enableVolumes: true);

        // Katlar arası çakışmalar da (duvarın iki kez üretilmesi dahil) yakalansın diye 5 kat birlikte.
        // Açıklık 0: hacmin tavanı, kapladığı en üst katın zeminiyle aynı yüksekliktedir.
        [TestCase(0.0)]
        [TestCase(2.5)]
        [TestCase(3.0)]
        public void AyniDuzlemdeCakisanYuzYok(double topOpening)
        {
            VolumeSpec sample = FindVolume(volume => volume.LevelSpan > 1 && volume.TopOpeningMeters(Settings) == topOpening);
            var probe = new GeometryProbe(Settings, Seed);
            probe.AddAround(WorldMath.CellToChunk(sample.MinCell, Settings.ChunkSizeInCells), 0, 4);
            var planes = new Dictionary<(int axis, long plane), List<Quad>>();
            foreach (Quad quad in probe.Quads)
            {
                int axis = Math.Abs(quad.NormalX) > 0.5 ? 0 : Math.Abs(quad.NormalY) > 0.5 ? 1 : 2;
                double plane = axis == 0 ? quad.MinX : axis == 1 ? quad.MinY : quad.MinZ;
                var key = (axis, (long)Math.Round(plane * 1000.0));
                if (!planes.TryGetValue(key, out List<Quad> list)) planes.Add(key, list = new List<Quad>());
                list.Add(quad);
            }

            foreach (KeyValuePair<(int axis, long plane), List<Quad>> pair in planes)
            {
                List<Quad> quads = pair.Value;
                for (int i = 0; i < quads.Count; i++)
                {
                    for (int j = i + 1; j < quads.Count; j++)
                    {
                        if (Overlaps(quads[i], quads[j], pair.Key.axis)) Assert.Fail($"{pair.Key}: {quads[i]} / {quads[j]}");
                    }
                }
            }

            Assert.Greater(probe.Quads.Count, 10_000);
        }

        // Hacimlerin içinden ve çevresinden her yöne bakılır: görülen ilk yüz bize dönük olmalı (ters ya da
        // eksik yüz yok) ve çarpışma kutusu tam o noktada başlamalı (collider = görünen yüzey).
        [Test]
        public void HacimdenBakinca_DelikYok_VeColliderYuzeyleAyni()
        {
            int rays = 0;
            int volumeCount = 0;
            var spans = new HashSet<int>();
            for (int level = 0; level <= 4; level++)
            {
                for (int chunkX = -2; chunkX <= 2; chunkX++)
                {
                    var chunk = new ChunkCoord(chunkX, 1);
                    List<VolumeSpec> volumes = OwnVolumes(new LevelChunkCoord(level, chunk));
                    if (volumes.Count == 0) continue;

                    var probe = new GeometryProbe(Settings, Seed);
                    probe.AddAround(chunk, level - 3, level + 2);
                    foreach (VolumeSpec volume in volumes)
                    {
                        volumeCount++;
                        spans.Add(volume.LevelSpan);
                        rays += CastRays(probe, volume, 200);
                    }
                }
            }

            TestContext.WriteLine($"{volumeCount} hacim, {rays} ışın");
            Assert.AreEqual(3, spans.Count);
            Assert.Greater(rays, 1000);
        }

        [Test]
        public void KaplananUstKatta_PlakaYok_ZeminKatindaVar()
        {
            int holes = 0;
            var probe = new GeometryProbe(Settings, Seed);
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkGeometry geometry = probe.Build(coord);
                double holeArea = 0.0;
                foreach (VolumeSpec volume in VolumesOf(coord))
                {
                    bool isFloor = volume.FloorLevel == coord.Level;

                    // Plaka, deliğin her yanında duvarın yarı kalınlığı (0.1 m) kadar içeri taşar.
                    if (!isFloor) holeArea += (volume.SizeX * Cell - 0.2) * (volume.SizeY * Cell - 0.2);
                    for (int y = 0; y < volume.SizeY; y++)
                    {
                        for (int x = 0; x < volume.SizeX; x++)
                        {
                            double centerX = (volume.MinCell.X + x + 0.5) * Cell - coord.Chunk.X * Side;
                            double centerZ = (volume.MinCell.Y + y + 0.5) * Cell - coord.Chunk.Y * Side;
                            Assert.AreEqual(
                                isFloor ? 1 : 0, CountBoxesAt(geometry.PlateBoxes, centerX, centerZ), $"{coord} {volume}");
                            if (!isFloor) holes++;
                        }
                    }
                }

                // Kutular birbirine binmeden zeminin tamamını kaplar.
                double boxArea = 0.0;
                foreach (SurfaceBox box in geometry.PlateBoxes) boxArea += box.SizeX * box.SizeZ;
                Assert.AreEqual(Side * Side - holeArea, boxArea, 1e-6, $"{coord}");
            }

            Assert.Greater(holes, 0);
        }

        [Test]
        public void HacimTavani_DogruYukseklikteVeDogruBolumde()
        {
            var probe = new GeometryProbe(Settings, Seed);
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkGeometry geometry = probe.Build(coord);
                double floorY = LevelMath.FloorYOfLevel(Settings, coord.Level);
                List<VolumeSpec> own = OwnVolumes(coord);
                Assert.AreEqual(own.Count, geometry.VolumeCeilingBoxes.Count);
                for (int i = 0; i < own.Count; i++)
                {
                    SurfaceBox box = geometry.VolumeCeilingBoxes[i];
                    Assert.AreEqual(own[i].CeilingPlateTopY(Settings), floorY + box.CenterY + box.SizeY * 0.5, 1e-9);
                    Assert.AreEqual(own[i].ClearHeightMeters, box.CenterY - box.SizeY * 0.5, 1e-9);
                    Assert.AreEqual(own[i].SizeX * Cell * own[i].SizeY * Cell, box.SizeX * box.SizeZ, 1e-9);
                }

                // Işımayan bölüm: kat 0'ın tavanı ve aşağıdaki chunk'larda kat 0'a uzanan hacimlerin tavanı.
                double expectedTop = coord.Level == 0 ? Side * Side : 0.0;
                foreach (VolumeSpec volume in VolumesOf(coord))
                {
                    double area = volume.SizeX * volume.SizeY * Cell * Cell;
                    if (coord.Level == 0 && volume.FloorLevel > 0) expectedTop -= area;
                    if (coord.Level > 0 && volume.FloorLevel == coord.Level && volume.TopLevel == 0) expectedTop += area;
                }

                double top = 0.0;
                for (int i = geometry.PlateTopCeilingIndexStart / 6 * 4; i < geometry.Plates.VertexCount; i += 4)
                {
                    var quad = new Quad(geometry.Plates.Vertices, i, 0.0, 0.0, 0.0);
                    Assert.Less(quad.NormalY, -0.5);
                    top += quad.Area;
                }

                Assert.AreEqual(expectedTop, top, 0.05, $"{coord}");
            }
        }

        [Test]
        public void HacimliChunk_YenidenKurulumdaBellekAyirmaz()
        {
            VolumeSpec volume = FindVolume(item => item.LevelSpan == 3);
            var chunk = WorldMath.CellToChunk(volume.MinCell, Settings.ChunkSizeInCells);
            var builder = new ChunkGeometryBuilder(Settings, Seed);
            var geometry = new ChunkGeometry();
            var data = new ChunkData[3];
            for (int i = 0; i < 3; i++)
            {
                data[i] = LevelChunkGenerator.Generate(Settings, Seed, new LevelChunkCoord(volume.TopLevel + i, chunk));
            }

            TestDelegate rebuild = () =>
            {
                for (int i = 0; i < 3; i++) builder.Build(data[i], volume.TopLevel + i, default, geometry);
            };
            rebuild(); // Isınma: JIT ve tamponların büyümesi.
            Assert.That(rebuild, Is.Not.AllocatingGCMemory());
        }

        // Hacimlerin yan kesiti, gerçek veriden; rapor ve hata ayıklama için.
        [TestCase(2)]
        [TestCase(3)]
        public void AsciiYanKesit(int span)
        {
            VolumeSpec volume = FindVolume(
                item => item.LevelSpan == span && item.TopLevel > 0 &&
                    item.TopOpeningMeters(Settings) >= VolumeRules.MinOpeningMeters);
            ChunkCoord chunk = WorldMath.CellToChunk(volume.MinCell, Settings.ChunkSizeInCells);
            var probe = new GeometryProbe(Settings, Seed);
            for (int level = volume.TopLevel - 1; level <= volume.FloorLevel; level++)
            {
                probe.Add(new LevelChunkCoord(level, chunk));
            }

            string map = Section(probe, volume);
            TestContext.WriteLine($"{volume}, tavan plakası üst y = {volume.CeilingPlateTopY(Settings):F1}\n{map}");
            StringAssert.Contains("#", map);
        }

        private static int CastRays(GeometryProbe probe, VolumeSpec volume, int count)
        {
            int rays = 0;
            for (int i = 0; i < count; i++)
            {
                // Ayak izinin bir hücre dışındaki noktalar balkonları ve tavan kenarlarını da dener.
                int cellX = volume.MinCell.X - 1 + (int)(Random(i, 1) * (volume.SizeX + 2));
                int cellY = volume.MinCell.Y - 1 + (int)(Random(i, 4) * (volume.SizeY + 2));
                int level = volume.TopLevel + (int)(Random(i, 0) * volume.LevelSpan);
                var origin = new[]
                {
                    (cellX + 0.2 + 0.6 * Random(i, 2)) * Cell,
                    LevelMath.FloorYOfLevel(Settings, level) + 0.1 + 2.3 * Random(i, 3),
                    (cellY + 0.2 + 0.6 * Random(i, 5)) * Cell,
                };

                // Hacim tavanının içi ve üstündeki kapalı boşluk oyuncuya görünmez.
                bool isInside = volume.ContainsCell(new CellCoord(cellX, cellY));
                if (isInside && origin[1] > volume.CeilingPlateTopY(Settings) - 0.6) continue;

                double yaw = Random(i, 6) * Math.PI * 2.0;
                double y = Random(i, 7) * 2.0 - 1.0;
                double flat = Math.Sqrt(1.0 - y * y);
                var direction = new[] { Math.Cos(yaw) * flat, y, Math.Sin(yaw) * flat };
                if (i % 2 == 0) AimAtCeilingEdge(volume, origin, direction, i);

                Quad quad = probe.FirstQuad(origin, direction, out double distance);
                if (quad == null || distance > 50.0) continue; // Kurulan alanın dışına çıkan ışın.

                rays++;
                string message = $"{volume} ({origin[0]:F2} {origin[1]:F2} {origin[2]:F2}) -> {quad}";
                double facing = quad.NormalX * direction[0] + quad.NormalY * direction[1] + quad.NormalZ * direction[2];
                Assert.Less(facing, 0.0, message);
                Assert.AreEqual(distance, probe.FirstBox(origin, direction), 0.01, message);
            }

            return rays;
        }

        // Işını ayak izinin çevresinde, hacmin tavan yüksekliğine yakın bir noktaya yöneltir.
        private static void AimAtCeilingEdge(VolumeSpec volume, double[] origin, double[] direction, int i)
        {
            double along = Random(i, 8);
            bool far = Random(i, 9) < 0.5;
            bool alongX = Random(i, 10) < 0.5;
            double x = (volume.MinCell.X + volume.SizeX * (alongX ? along : far ? 1.0 : 0.0)) * Cell;
            double z = (volume.MinCell.Y + volume.SizeY * (alongX ? far ? 1.0 : 0.0 : along)) * Cell;
            double y = volume.CeilingPlateTopY(Settings) - 0.7 + 0.7 * Random(i, 11);
            double dx = x - origin[0];
            double dy = y - origin[1];
            double dz = z - origin[2];
            double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            direction[0] = dx / length;
            direction[1] = dy / length;
            direction[2] = dz / length;
        }

        private static IEnumerable<LevelChunkCoord> SampleChunks()
        {
            for (int level = 0; level <= 4; level++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    for (int x = -2; x <= 2; x++) yield return new LevelChunkCoord(level, x, y);
                }
            }
        }

        // Bu kat-chunk'ta yer kaplayan hacimler.
        private static List<VolumeSpec> VolumesOf(LevelChunkCoord coord)
        {
            var volumes = new List<VolumeSpec>();
            VolumeRules.CollectVolumes(Settings, Seed, coord, volumes);
            return volumes;
        }

        // Bunlardan zemini bu katta olanlar.
        private static List<VolumeSpec> OwnVolumes(LevelChunkCoord coord) =>
            VolumesOf(coord).FindAll(volume => volume.FloorLevel == coord.Level);

        private static VolumeSpec FindVolume(Predicate<VolumeSpec> match)
        {
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                foreach (VolumeSpec volume in OwnVolumes(coord))
                {
                    if (match(volume)) return volume;
                }
            }

            Assert.Fail("Aranan hacim bulunamadı.");
            return default;
        }

        // Satır 0.5 m, sütun 1 m; kesit hacmin ilk hücre sırasının ortasından geçer. # plaka, | duvar.
        private static string Section(GeometryProbe probe, VolumeSpec volume)
        {
            double z = (volume.MinCell.Y + 0.5) * Cell;
            double top = LevelMath.FloorYOfLevel(Settings, volume.TopLevel) + 3.5;
            double bottom = LevelMath.FloorYOfLevel(Settings, volume.FloorLevel) - 0.5;
            double left = (volume.MinCell.X - 1) * Cell;
            double right = (volume.MinCell.X + volume.SizeX + 1) * Cell;
            var map = new StringBuilder();
            for (double y = top; y > bottom; y -= 0.5)
            {
                map.Append($"{y,6:F1} ");
                for (double x = left; x <= right; x += 1.0)
                {
                    char symbol = ' ';
                    foreach (SurfaceBox box in probe.Boxes)
                    {
                        if (Math.Abs(box.CenterX - x) >= box.SizeX * 0.5 || Math.Abs(box.CenterZ - z) >= box.SizeZ * 0.5 ||
                            Math.Abs(box.CenterY - (y - 0.25)) >= box.SizeY * 0.5)
                        {
                            continue;
                        }

                        symbol = box.SizeY > 1.0 ? '|' : '#';
                        if (symbol == '#') break;
                    }

                    map.Append(symbol);
                }

                map.Append('\n');
            }

            return map.ToString();
        }

        private static int CountBoxesAt(IReadOnlyList<SurfaceBox> boxes, double x, double z)
        {
            int count = 0;
            foreach (SurfaceBox box in boxes)
            {
                if (Math.Abs(box.CenterX - x) < box.SizeX * 0.5 && Math.Abs(box.CenterZ - z) < box.SizeZ * 0.5) count++;
            }

            return count;
        }

        // Testin rastgeleliği de deterministik olsun diye kendi hash'imiz kullanılır.
        private static double Random(int index, int purpose) =>
            WorldHash.ToUnitDouble(WorldHash.Hash(987, index, purpose, HashChannel.WallNorth));

        private static bool Overlaps(Quad a, Quad b, int axis)
        {
            bool x = axis == 0 || Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX) > Epsilon;
            bool y = axis == 1 || Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY) > Epsilon;
            bool z = axis == 2 || Math.Min(a.MaxZ, b.MaxZ) - Math.Max(a.MinZ, b.MinZ) > Epsilon;
            return x && y && z;
        }
    }
}
