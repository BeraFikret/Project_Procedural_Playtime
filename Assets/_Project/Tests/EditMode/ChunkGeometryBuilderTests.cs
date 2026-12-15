using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class ChunkGeometryBuilderTests
    {
        private const int Seed = 12345;
        private const int Size = 16;
        private const double Cell = 4.0;
        private const double Half = 0.1;          // Yarım duvar kalınlığı.
        private const double Side = Size * Cell;
        private const double Epsilon = 1e-4;      // Mesh float olduğu için.
        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: true, enableVolumes: false);

        private readonly ChunkGeometryBuilder builder = new ChunkGeometryBuilder(Settings, Seed);

        // Rampalı, rampasız, negatif koordinatlı ve spawn chunk'larını içerir.
        private static IEnumerable<LevelChunkCoord> SampleChunks()
        {
            for (int level = 0; level <= 2; level++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    for (int x = -2; x <= 2; x++) yield return new LevelChunkCoord(level, x, y);
                }
            }
        }

        [Test]
        public void DuvarUzunlugu_ChunkDataKenarlarinaEsittir_RunSayisiKenardanAzdir()
        {
            int runs = 0;
            int edges = 0;
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkGeometry geometry = Build(coord);
                int wallCount = LevelChunkGenerator.Generate(Settings, Seed, coord).WallCount;

                // Her kutu, kenarlarından tam bir kalınlık (iki yarım uç) daha uzundur.
                double length = 0.0;
                foreach (SurfaceBox box in geometry.WallBoxes) length += Math.Max(box.SizeX, box.SizeZ) - 2 * Half;

                Assert.AreEqual(wallCount * Cell, length, 1e-9, $"{coord}");
                Assert.LessOrEqual(geometry.WallBoxes.Count, wallCount);
                runs += geometry.WallBoxes.Count;
                edges += wallCount;
            }

            Assert.Less(runs, edges); // Gerçekten birleşen duvar var.
            TestContext.WriteLine($"75 chunk: {edges} kenar -> {runs} kutu");
        }

        [Test]
        public void DuvarKutulari_TekTekDuvarlarlaAyniAlaniKaplar()
        {
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkData data = LevelChunkGenerator.Generate(Settings, Seed, coord);
                var expected = new WallRaster(-1.0, -1.0, Side + 2.0);
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        if (data.HasNorthWall(x, y)) expected.Fill(WallGeometry.ForEdge(Settings, new CellCoord(x, y), WallAxis.North));
                        if (data.HasEastWall(x, y)) expected.Fill(WallGeometry.ForEdge(Settings, new CellCoord(x, y), WallAxis.East));
                    }
                }

                var actual = new WallRaster(-1.0, -1.0, Side + 2.0);
                foreach (SurfaceBox box in Build(coord).WallBoxes)
                {
                    Assert.AreEqual(1.5, box.CenterY);
                    Assert.AreEqual(3.0, box.SizeY);
                    actual.Fill(box.CenterX, box.CenterZ, box.SizeX, box.SizeZ);
                }

                Assert.IsTrue(expected.SameAs(actual), $"{coord}");
            }
        }

        // Komşu chunk'larla birlikte bakılır: duvar yüzleri, bütün duvarların birleşiminin dış hattıyla
        // birebir aynıysa ne eksik ne fazla (iki kez üretilmiş) yüz vardır.
        [TestCase(0, 0, 0)]
        [TestCase(0, 3, -2)]
        [TestCase(1, 0, 0)]
        [TestCase(2, -1, 1)]
        public void DuvarYuzleri_BirlesiminDisHattidir(int level, int chunkX, int chunkY)
        {
            // Pencere dört chunk'ın birleştiği köşeyi ve sınırlarını içerir.
            double minX = chunkX * Side - 34.0;
            double minZ = chunkY * Side - 34.0;
            const double windowSize = 64.0;
            var solid = new WallRaster(minX, minZ, windowSize);
            for (int y = chunkY * Size - 11; y <= chunkY * Size + 10; y++)
            {
                for (int x = chunkX * Size - 11; x <= chunkX * Size + 10; x++)
                {
                    var cell = new CellCoord(x, y);
                    foreach (WallAxis axis in new[] { WallAxis.North, WallAxis.East })
                    {
                        if (WallRules.HasWall(Settings, Seed, level, cell, axis)) solid.Fill(WallGeometry.ForEdge(Settings, cell, axis));
                    }
                }
            }

            double faceLength = 0.0;
            for (int dy = -1; dy <= 0; dy++)
            {
                for (int dx = -1; dx <= 0; dx++)
                {
                    foreach (Quad quad in WallQuads(new LevelChunkCoord(level, chunkX + dx, chunkY + dy)))
                    {
                        bool facesZ = Math.Abs(quad.NormalZ) > 0.5;
                        double from = facesZ ? quad.MinX : quad.MinZ;
                        double to = facesZ ? quad.MaxX : quad.MaxZ;
                        double plane = facesZ ? quad.MinZ : quad.MinX;
                        double windowAlong = facesZ ? minX : minZ;
                        double windowAcross = facesZ ? minZ : minX;
                        if (plane < windowAcross || plane > windowAcross + windowSize) continue;

                        double clippedFrom = Math.Max(from, windowAlong);
                        double clippedTo = Math.Min(to, windowAlong + windowSize);
                        if (clippedTo > clippedFrom) faceLength += clippedTo - clippedFrom;

                        // Yüzün önü boş, arkası dolu olmalı: normal dışa bakıyor.
                        for (double t = clippedFrom + 0.05; t < clippedTo; t += 0.1)
                        {
                            double normal = facesZ ? quad.NormalZ : quad.NormalX;
                            AssertSolid(solid, facesZ, t, plane + normal * 0.05, false);
                            AssertSolid(solid, facesZ, t, plane - normal * 0.05, true);
                        }
                    }
                }
            }

            Assert.Greater(faceLength, 0.0);
            Assert.AreEqual(solid.OutlineLength(), faceLength, 0.01);
        }

        [Test]
        public void AyniDuzlemdeCakisanYuzYok()
        {
            // Üç kat ve 3x3 chunk birlikte: katlar arası ve chunk sınırı çakışmaları da yakalanır.
            var planes = new Dictionary<(int axis, long plane), List<Quad>>();
            int quadCount = 0;
            for (int level = 0; level <= 2; level++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        var coord = new LevelChunkCoord(level, x, y);
                        var quads = new List<Quad>(WallQuads(coord));
                        quads.AddRange(PlateQuads(coord));
                        foreach (Quad quad in quads)
                        {
                            if (quad.IsSloped) continue; // Rampa hiçbir yüzle aynı düzlemde olamaz.

                            quadCount++;
                            int axis = Math.Abs(quad.NormalX) > 0.5 ? 0 : Math.Abs(quad.NormalY) > 0.5 ? 1 : 2;
                            double plane = axis == 0 ? quad.MinX : axis == 1 ? quad.MinY : quad.MinZ;
                            var key = (axis, (long)Math.Round(plane * 1000.0));
                            if (!planes.TryGetValue(key, out List<Quad> list)) planes.Add(key, list = new List<Quad>());
                            list.Add(quad);
                        }
                    }
                }
            }

            foreach (KeyValuePair<(int axis, long plane), List<Quad>> pair in planes)
            {
                List<Quad> quads = pair.Value;
                for (int i = 0; i < quads.Count; i++)
                {
                    for (int j = i + 1; j < quads.Count; j++)
                    {
                        // Mesaj yalnızca hata varsa üretilir; burada milyonlarca çift var.
                        if (Overlaps(quads[i], quads[j], pair.Key.axis)) Assert.Fail($"{pair.Key}: {quads[i]} / {quads[j]}");
                    }
                }
            }

            Assert.Greater(quadCount, 10_000);
        }

        [Test]
        public void UcgenlerinYonu_NormalleAynidir()
        {
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkGeometry geometry = Build(coord);
                AssertWinding(geometry.Walls);
                AssertWinding(geometry.Plates);
            }
        }

        [Test]
        public void PlakaAlani_ChunkAlaniEksiDelikAlanidir()
        {
            int withHole = 0;
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkConnectors connectors = ConnectorRules.GetConnectors(Settings, Seed, coord);
                ChunkGeometry geometry = Build(coord);
                double floorHole = connectors.Down.HasValue ? 4.0 * 12.0 : 0.0;
                double ceilingHole = connectors.FromAbove.HasValue ? 4.0 * 12.0 : 0.0;
                double floorY = LevelMath.FloorYOfLevel(Settings, coord.Level);

                double floorArea = 0.0;
                double ceilingArea = 0.0;
                foreach (Quad quad in PlateQuads(coord))
                {
                    if (quad.IsSloped) continue;
                    double area = (quad.MaxX - quad.MinX) * (quad.MaxZ - quad.MinZ);
                    if (quad.NormalY > 0.5 && Math.Abs(quad.MinY - floorY) < Epsilon) floorArea += area;
                    if (quad.NormalY < -0.5 && Math.Abs(quad.MinY - floorY - 3.0) < Epsilon) ceilingArea += area;
                }

                Assert.AreEqual(Side * Side - floorHole, floorArea, 0.01, $"{coord}");
                Assert.AreEqual(Side * Side - ceilingHole, ceilingArea, 0.01, $"{coord}");

                // Kutular: aynı alan, birbirine binmeden, deliğe taşmadan.
                double boxArea = 0.0;
                foreach (SurfaceBox box in geometry.PlateBoxes)
                {
                    boxArea += box.SizeX * box.SizeZ;
                    Assert.AreEqual(-0.25, box.CenterY);
                    Assert.AreEqual(0.5, box.SizeY);
                }

                Assert.AreEqual(Side * Side - floorHole, boxArea, 1e-9);
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var cell = new CellCoord(coord.Chunk.X * Size + x, coord.Chunk.Y * Size + y);
                        bool isHole = connectors.Down.HasValue && connectors.Down.Value.ContainsCell(cell);
                        Assert.AreEqual(isHole ? 0 : 1, CountBoxesAt(geometry.PlateBoxes, (x + 0.5) * Cell, (y + 0.5) * Cell));
                    }
                }

                if (connectors.Down.HasValue)
                {
                    withHole++;
                    Assert.LessOrEqual(geometry.PlateBoxes.Count, 4);
                }
                else
                {
                    Assert.AreEqual(1, geometry.PlateBoxes.Count);
                }

                Assert.AreEqual(coord.Level == 0, geometry.TopCeilingBox.HasValue);
                if (geometry.TopCeilingBox.HasValue)
                {
                    SurfaceBox ceiling = geometry.TopCeilingBox.Value;
                    Assert.AreEqual(3.0, ceiling.CenterY - ceiling.SizeY * 0.5, 1e-9);
                    Assert.AreEqual(3.5, ceiling.CenterY + ceiling.SizeY * 0.5, 1e-9);
                    Assert.AreEqual(Side * Side, ceiling.SizeX * ceiling.SizeZ, 1e-9);
                }
            }

            Assert.That(withHole, Is.InRange(1, 74)); // İki durum da denenmiş olmalı.
        }

        [Test]
        public void KomsuChunklar_SinirDuvariniBirKezUretir([Values(0, 1)] int level)
        {
            int borderWalls = 0;
            for (int y = -2; y <= 2; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    ChunkGeometry own = Build(new LevelChunkCoord(level, x, y));
                    var ownBoxes = new List<SurfaceBox>(own.WallBoxes);
                    var eastBoxes = new List<SurfaceBox>(Build(new LevelChunkCoord(level, x + 1, y)).WallBoxes);
                    for (int i = 0; i < Size; i++)
                    {
                        // Doğu sınırındaki kenarın ortası; iki chunk'ın yerel koordinatında.
                        double z = (i + 0.5) * Cell;
                        var owner = new CellCoord(x * Size + 15, y * Size + i);
                        bool hasWall = WallRules.HasWall(Settings, Seed, level, owner, WallAxis.East);
                        Assert.AreEqual(hasWall ? 1 : 0, CountBoxesAt(ownBoxes, Side, z));
                        Assert.AreEqual(0, CountBoxesAt(eastBoxes, 0.0, z));
                        if (hasWall) borderWalls++;
                    }
                }
            }

            Assert.Greater(borderWalls, 0);
        }

        [Test]
        public void Rampa_IkiKatlaHizalidir_EgimVeKafaBosluguYeterli()
        {
            var directions = new HashSet<RampDirection>();
            double minHeadroom = double.MaxValue;
            double slopeDegrees = 0.0;
            foreach (LevelChunkCoord coord in SampleChunks())
            {
                ChunkConnectors connectors = ConnectorRules.GetConnectors(Settings, Seed, coord);
                Assert.AreEqual(connectors.Down.HasValue, Build(coord).Ramp.HasValue);
                if (!connectors.Down.HasValue) continue;

                Ramp ramp = connectors.Down.Value;
                directions.Add(ramp.Direction);
                double upperFloor = LevelMath.FloorYOfLevel(Settings, coord.Level);

                // Rampanın üst kenarının ortası ve iniş yönü, dünya koordinatında.
                double startX = (ramp.TopCell.X + 0.5 - ramp.StepX * 0.5) * Cell;
                double startZ = (ramp.TopCell.Y + 0.5 - ramp.StepY * 0.5) * Cell;

                // Görünen yüzey: üst ucu bu katın, alt ucu alt katın zemininde.
                List<Quad> sloped = new List<Quad>(PlateQuads(coord)).FindAll(q => q.IsSloped);
                Assert.AreEqual(1, sloped.Count);
                Assert.AreEqual(upperFloor, sloped[0].MaxY, Epsilon);
                Assert.AreEqual(upperFloor - 3.5, sloped[0].MinY, Epsilon);
                Assert.AreEqual(48.0, (sloped[0].MaxX - sloped[0].MinX) * (sloped[0].MaxZ - sloped[0].MinZ), 0.01);
                slopeDegrees = Math.Acos(sloped[0].NormalY) * 180.0 / Math.PI;
                Assert.LessOrEqual(slopeDegrees, 20.0);

                // Çarpışma kutusunun üst yüzü de aynı doğrunun üstünde olmalı (dönüş burada ayrıca hesaplanır).
                RampBox box = Build(coord).Ramp.Value;
                Assert.AreEqual(slopeDegrees, box.PitchDegrees, 0.01);
                double pitch = box.PitchDegrees * Math.PI / 180.0;
                double yaw = box.YawDegrees * Math.PI / 180.0;
                Assert.AreEqual(ramp.StepX, Math.Sin(yaw), 1e-9);
                Assert.AreEqual(ramp.StepY, Math.Cos(yaw), 1e-9);
                double topEndY = box.Center.Y + Math.Cos(pitch) * box.Size.Y * 0.5 + Math.Sin(pitch) * box.Size.Z * 0.5;
                double bottomEndY = box.Center.Y + Math.Cos(pitch) * box.Size.Y * 0.5 - Math.Sin(pitch) * box.Size.Z * 0.5;
                double bottomAlong = Math.Sin(pitch) * box.Size.Y * 0.5 + Math.Cos(pitch) * box.Size.Z * 0.5;
                double centerX = box.Center.X + coord.Chunk.X * Side;
                double centerZ = box.Center.Z + coord.Chunk.Y * Side;
                Assert.AreEqual(0.0, topEndY, 1e-9);
                Assert.AreEqual(-3.5, bottomEndY, 1e-9);
                Assert.AreEqual(startX + ramp.StepX * 12.0, centerX + ramp.StepX * bottomAlong, 1e-9);
                Assert.AreEqual(startZ + ramp.StepY * 12.0, centerZ + ramp.StepY * bottomAlong, 1e-9);

                // Kafa boşluğu: girişten 2 m önce ile çıkıştan 4 m sonrası arası, şeridin tüm genişliği.
                List<SurfaceBox> obstacles = WorldBoxes(coord);
                obstacles.AddRange(WorldBoxes(new LevelChunkCoord(coord.Level + 1, coord.Chunk)));
                for (double along = -2.0; along <= 16.0; along += 0.1)
                {
                    double surface = upperFloor - 3.5 * Math.Min(1.0, Math.Max(0.0, along / 12.0));
                    for (double across = -1.4; across <= 1.4; across += 0.35)
                    {
                        double x = startX + ramp.StepX * along + ramp.StepY * across;
                        double z = startZ + ramp.StepY * along - ramp.StepX * across;
                        minHeadroom = Math.Min(minHeadroom, HeadroomAt(obstacles, x, surface, z));
                    }
                }
            }

            TestContext.WriteLine($"Eğim {slopeDegrees:F2}°, en dar kafa boşluğu {minHeadroom:F2} m");
            Assert.GreaterOrEqual(minHeadroom, 2.2);
            Assert.AreEqual(4, directions.Count);
        }

        [Test]
        public void Uv_DunyaUzayindaVeMetreCinsindendir()
        {
            foreach (LevelChunkCoord coord in new[] { new LevelChunkCoord(0, 0, 0), new LevelChunkCoord(1, -2, 1) })
            {
                var quads = new List<Quad>(WallQuads(coord));
                quads.AddRange(PlateQuads(coord));
                foreach (Quad quad in quads)
                {
                    // 1 UV birimi = 1 m: UV alanı gerçek alana eşittir.
                    Assert.AreEqual(quad.Area, quad.UvArea, 0.01, $"{quad}");
                    if (quad.IsSloped || quad.NormalY < -0.5) continue;

                    if (quad.NormalY > 0.5)
                    {
                        Assert.AreEqual(quad.MinX, quad.MinU, Epsilon);
                        Assert.AreEqual(quad.MinZ, quad.MinV, Epsilon);
                    }
                    else
                    {
                        Assert.AreEqual(quad.MinY, quad.MinV, Epsilon);
                    }
                }

                foreach (Quad quad in WallQuads(coord))
                {
                    Assert.AreEqual(Math.Abs(quad.NormalZ) > 0.5 ? quad.MinX : quad.MinZ, quad.MinU, Epsilon);
                }
            }
        }

        [Test]
        public void YenidenKullanim_AyniSonucuVerirVeBellekAyirmaz()
        {
            var first = new LevelChunkCoord(1, 0, 0);
            var second = new LevelChunkCoord(0, -2, 1);
            ChunkData firstData = LevelChunkGenerator.Generate(Settings, Seed, first);
            ChunkData secondData = LevelChunkGenerator.Generate(Settings, Seed, second);
            ChunkConnectors firstConnectors = ConnectorRules.GetConnectors(Settings, Seed, first);
            ChunkConnectors secondConnectors = ConnectorRules.GetConnectors(Settings, Seed, second);

            ChunkGeometry expected = Build(first);
            var reused = new ChunkGeometry();
            TestDelegate rebuild = () =>
            {
                builder.Build(secondData, 0, secondConnectors, reused);
                builder.Build(firstData, 1, firstConnectors, reused);
            };
            rebuild(); // Isınma: JIT ve tamponların büyümesi.
            Assert.That(rebuild, Is.Not.AllocatingGCMemory());

            AssertSameBuffer(expected.Walls, reused.Walls);
            AssertSameBuffer(expected.Plates, reused.Plates);
            CollectionAssert.AreEqual(expected.WallBoxes, reused.WallBoxes);
            CollectionAssert.AreEqual(expected.PlateBoxes, reused.PlateBoxes);
            Assert.AreEqual(expected.PlateFloorIndexCount, reused.PlateFloorIndexCount);
            Assert.AreEqual(expected.Ramp, reused.Ramp);
            Assert.IsFalse(reused.TopCeilingBox.HasValue);
        }

        private ChunkGeometry Build(LevelChunkCoord coord)
        {
            var geometry = new ChunkGeometry();
            builder.Build(
                LevelChunkGenerator.Generate(Settings, Seed, coord), coord.Level,
                ConnectorRules.GetConnectors(Settings, Seed, coord), geometry);
            return geometry;
        }

        private IEnumerable<Quad> WallQuads(LevelChunkCoord coord) => Quads(Build(coord).Walls, coord);

        private IEnumerable<Quad> PlateQuads(LevelChunkCoord coord) => Quads(Build(coord).Plates, coord);

        private static IEnumerable<Quad> Quads(MeshBuffer buffer, LevelChunkCoord coord)
        {
            Assert.AreEqual(buffer.VertexCount / 4 * 6, buffer.IndexCount);
            for (int i = 0; i < buffer.VertexCount; i += 4)
            {
                yield return new Quad(
                    buffer.Vertices, i,
                    coord.Chunk.X * Side, LevelMath.FloorYOfLevel(Settings, coord.Level), coord.Chunk.Y * Side);
            }
        }

        // Katın bütün çarpışma kutuları, dünya koordinatında (rampa hariç).
        private List<SurfaceBox> WorldBoxes(LevelChunkCoord coord)
        {
            ChunkGeometry geometry = Build(coord);
            var boxes = new List<SurfaceBox>(geometry.WallBoxes);
            boxes.AddRange(geometry.PlateBoxes);
            if (geometry.TopCeilingBox.HasValue) boxes.Add(geometry.TopCeilingBox.Value);

            double floorY = LevelMath.FloorYOfLevel(Settings, coord.Level);
            return boxes.ConvertAll(b => new SurfaceBox(
                b.CenterX + coord.Chunk.X * Side, b.CenterY + floorY, b.CenterZ + coord.Chunk.Y * Side,
                b.SizeX, b.SizeY, b.SizeZ));
        }

        // Yüzeyin üstündeki ilk engele kadar olan mesafe; yüzeyin üstünü örten engel 0 verir.
        private static double HeadroomAt(List<SurfaceBox> boxes, double x, double surfaceY, double z)
        {
            double headroom = 100.0;
            foreach (SurfaceBox box in boxes)
            {
                if (Math.Abs(box.CenterX - x) >= box.SizeX * 0.5 || Math.Abs(box.CenterZ - z) >= box.SizeZ * 0.5) continue;
                if (box.CenterY + box.SizeY * 0.5 <= surfaceY + 1e-6) continue;
                headroom = Math.Min(headroom, Math.Max(0.0, box.CenterY - box.SizeY * 0.5 - surfaceY));
            }

            return headroom;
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

        private static void AssertSolid(WallRaster solid, bool facesZ, double along, double across, bool expected)
        {
            double x = facesZ ? along : across;
            double z = facesZ ? across : along;
            if (solid.TryGet(x, z, out bool isSolid)) Assert.AreEqual(expected, isSolid, $"({x}, {z})");
        }

        private static void AssertWinding(MeshBuffer buffer)
        {
            for (int i = 0; i < buffer.IndexCount; i += 3)
            {
                MeshVertex a = buffer.Vertices[buffer.Indices[i]];
                MeshVertex b = buffer.Vertices[buffer.Indices[i + 1]];
                MeshVertex c = buffer.Vertices[buffer.Indices[i + 2]];
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z;
                double vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                Assert.Greater(length, 0.0);

                // Birim normallerin iç çarpımı 1: yön aynı ve normal birim uzunlukta.
                double dot = (nx * a.NormalX + ny * a.NormalY + nz * a.NormalZ) / length;
                Assert.AreEqual(1.0, dot, 1e-3);
            }
        }

        private static bool Overlaps(Quad a, Quad b, int axis)
        {
            bool x = axis == 0 || Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX) > Epsilon;
            bool y = axis == 1 || Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY) > Epsilon;
            bool z = axis == 2 || Math.Min(a.MaxZ, b.MaxZ) - Math.Max(a.MinZ, b.MinZ) > Epsilon;
            return x && y && z;
        }

        private static void AssertSameBuffer(MeshBuffer expected, MeshBuffer actual)
        {
            Assert.AreEqual(expected.VertexCount, actual.VertexCount);
            Assert.AreEqual(expected.IndexCount, actual.IndexCount);
            for (int i = 0; i < expected.VertexCount; i++) Assert.AreEqual(expected.Vertices[i], actual.Vertices[i]);
            for (int i = 0; i < expected.IndexCount; i++) Assert.AreEqual(expected.Indices[i], actual.Indices[i]);
        }
    }
}
