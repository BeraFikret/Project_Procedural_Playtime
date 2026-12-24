using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class CellPartTests
    {
        [Test]
        public void CellParts_TogetherAreTheOldChunkGeometry()
        {
            var source = new SiteStructureSource();
            var rooms = new List<PrismRoom>();
            var cells = new List<StructureCell>();
            var builder = new StructureGeometryBuilder();
            var whole = new StructureGeometry();
            var part = new StructureGeometry();
            int compared = 0, shared = 0;
            for (int y = -4; y <= 0; y++)
            {
                for (int z = -4; z <= 3; z++)
                {
                    for (int x = -4; x <= 6; x++)
                    {
                        Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, new Chunk3Coord(x, y, z));
                        source.Query(12345, region, rooms);
                        source.Query(12345, region, cells);
                        builder.Build(rooms, region, whole);

                        double walls = 0.0, plates = 0.0;
                        int indices = 0, filled = 0;
                        foreach (StructureCell cell in cells)
                        {
                            // Eski yol yalnızca odaları bilirdi; ek katılar karşılaştırmaya girmez. Bölümlü
                            // şaftın her bölümü ayrı bir oda olarak sayılır.
                            bool any = false;
                            foreach (PrismRoom room in cell.Rooms)
                            {
                                if (!room.Bounds.TouchesRegion(region)) continue;

                                builder.Build(new StructureCell(cell.Id, cell.Kind, room), region, part);
                                walls += Area(part.Walls);
                                plates += Area(part.Plates);
                                indices += part.Walls.IndexCount + part.Plates.IndexCount;
                                any |= !part.IsEmpty;
                            }

                            if (any) filled++;
                        }

                        Assert.That(indices, Is.EqualTo(whole.Walls.IndexCount + whole.Plates.IndexCount));
                        Assert.That(walls, Is.EqualTo(Area(whole.Walls)).Within(1e-3));
                        Assert.That(plates, Is.EqualTo(Area(whole.Plates)).Within(1e-3));
                        if (filled > 0) compared++;
                        if (filled > 1) shared++;
                    }
                }
            }

            TestContext.WriteLine($"{compared} dolu chunk, {shared} tanesinde birden çok hücre");
            Assert.That(compared, Is.GreaterThan(20));
            Assert.That(shared, Is.GreaterThan(0));
        }

        private static double Area(MeshBuffer buffer)
        {
            var soup = new TriangleSoup();
            soup.Add(buffer, default);
            return soup.Area;
        }

        [Test]
        public void RampTops_AreGroundPlates_RailsAreWalls()
        {
            StructureCell shaft = SiteTestKit.RootShaftCell;
            var geometry = new StructureGeometry();
            new StructureGeometryBuilder().Build(shaft, shaft.Bounds.Expanded(1.0), geometry);
            double up = 0.0;
            for (int i = 0; i < geometry.Plates.IndexCount; i++)
            {
                float y = geometry.Plates.Vertices[geometry.Plates.Indices[i]].NormalY;
                Assert.That(i < geometry.PlateUpIndexCount ? y : -y, Is.GreaterThan(0.9f), "önce yukarı, sonra aşağı bakanlar");
                up += y;
            }

            Assert.That(up, Is.GreaterThan(0.0));
        }

        [Test]
        public void Build_DoesNotAllocate_WhenWarm()
        {
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            var regions = new List<Aabb>();
            foreach (Chunk3Coord coord in RoomMath.ChunksAround(SiteTestKit.RootShaftCell.Bounds))
            {
                regions.Add(Chunk3Math.BoundsOf(WorldSettings.Default, coord));
            }

            void BuildAll()
            {
                for (int i = 0; i < regions.Count; i++) builder.Build(SiteTestKit.RootShaftCell, regions[i], geometry);
            }

            TestDelegate action = BuildAll;
            BuildAll();
            Assert.That(action, Is.Not.AllocatingGCMemory());
        }
    }
}
