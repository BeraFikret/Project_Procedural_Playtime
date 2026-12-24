using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class CellLocatorTests
    {
        private static StructureCell Cell(ulong id, int centerX, int floorY = 0) =>
            StructureCell.FromRoom(PrismRoom.CreateRectangle(id, centerX, 0, 48, 48, 0, floorY, 48));

        // Oda: iç yüz x = +-3, dış yüz x = +-3.3; zemin 0 (altı -0.5), tavan 3 (üstü 3.2).
        [TestCase(0, 1, 0, true, true)]
        [TestCase(2.99, 1, -2.99, true, true)]
        [TestCase(3.2, 1, 0, false, true)]
        [TestCase(3.25, 1, 3.25, false, true)]
        [TestCase(3.31, 1, 0, false, false)]
        [TestCase(0, -0.4, 0, true, true)]
        [TestCase(0, -0.51, 0, false, false)]
        [TestCase(0, 3.19, 0, true, true)]
        [TestCase(0, 3.21, 0, false, false)]
        public void Contains_UsesWallsPlatesAndHeight(double x, double y, double z, bool inner, bool outer)
        {
            StructureCell cell = Cell(1, 0);
            var point = new Vec3(x, y, z);
            Assert.That(cell.ContainsInner(point), Is.EqualTo(inner));
            Assert.That(cell.ContainsOuter(point), Is.EqualTo(outer));
            Assert.That(new CellLocator(new FakeStructureSource(cell), 0).Find(point), Is.EqualTo(outer ? cell : null));
        }

        [Test]
        public void Overlap_PrefersTheInnerPolygon_ThenTheSmallerId()
        {
            // a: iç yüz 3, dış yüz 3.3. b: dış yüz 2.825, iç yüz 3.125. Duvarlar birbirine giriyor.
            StructureCell a = Cell(9, 0), b = Cell(4, 98);
            Assert.That(b.Bounds.Min.X, Is.EqualTo(2.825).Within(1e-4));
            foreach (StructureCell[] order in new[] { new[] { a, b }, new[] { b, a } })
            {
                var locator = new CellLocator(new FakeStructureSource(order), 0);
                Assert.That(locator.Find(new Vec3(2.9, 1, 0)), Is.EqualTo(a), "a'nın içinde, b'nin duvarında: Id'ye bakılmaz");
                Assert.That(locator.Find(new Vec3(3.05, 1, 0)), Is.EqualTo(b), "ikisinin de duvarında: küçük Id");
                Assert.That(locator.Find(new Vec3(3.2, 1, 0)), Is.EqualTo(b));
            }
        }

        [Test]
        public void CurrentCell_IsKeptWithoutAQuery_WhileInside()
        {
            StructureCell cell = Cell(1, 0);
            var source = new FakeStructureSource(cell);
            var locator = new CellLocator(source, 0);
            Assert.That(locator.Find(new Vec3(1, 1, 0), cell), Is.EqualTo(cell));
            Assert.That(source.QueryCount, Is.Zero);
            Assert.That(locator.Find(new Vec3(50, 1, 0), cell), NUnit.Framework.Is.Null);
            Assert.That(source.QueryCount, Is.EqualTo(1));
        }

        [Test]
        public void RealWorld_WalkingThroughADoor_NeverLeavesTheComplex()
        {
            var source = new SiteStructureSource();
            var locator = new CellLocator(source, 12345);
            StructureCell cell = null;
            var seen = new List<StructureCell>();
            for (double x = 0.0; x < 80.0; x += 0.05)
            {
                cell = locator.Find(new Vec3(x, 1.0, 0.0), cell);
                Assert.That(cell, NUnit.Framework.Is.Not.Null, $"x = {x}: duvar kalınlığında boşluk");
                if (seen.Count == 0 || seen[seen.Count - 1] != cell) seen.Add(cell);
            }

            Assert.That(seen, Is.EqualTo(new[] { TestComplex.Spawn, TestComplex.Corridor, source.GetSite(12345, SiteCoord.Root).ShaftCell }));
            Assert.That(locator.Find(new Vec3(0, -50, 0)), NUnit.Framework.Is.Null);
        }

        [Test]
        public void Find_DoesNotAllocate_WhenWarm()
        {
            var locator = new CellLocator(new SiteStructureSource(), 12345);
            void Walk()
            {
                for (int i = 0; i < 400; i++) locator.Find(new Vec3(i * 1.7 - 300.0, 1.0 - i % 90, 80.0));
            }

            TestDelegate action = Walk;
            Walk();
            Assert.That(action, Is.Not.AllocatingGCMemory());
        }
    }
}
