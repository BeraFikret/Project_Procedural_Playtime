using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class CellVisibilityTests
    {
        private const EdgeState Door = EdgeState.Door;
        private const DoorState Closed = DoorState.Closed;
        private const DoorState Opened = DoorState.Open;

        private static string See(
            FakeStructureSource source, int start, DoorStateStore doors = null, int hops = CellVisibility.DefaultMaxPortalHops, double distance = 1000)
        {
            var rendered = new List<StructureCell> { null };
            var prepared = new List<StructureCell> { null };
            StructureCell cell = start == 0 ? null : source[start];
            Vec3 eye = cell == null ? default : (cell.Bounds.Min + cell.Bounds.Max) * 0.5;
            new CellVisibility(source, 0, distance, hops).Compute(cell, eye, doors ?? new DoorStateStore(), rendered, prepared);
            return Ids(rendered) + "|" + Ids(prepared);
        }

        private static string Ids(List<StructureCell> cells) => string.Join(" ", cells.ConvertAll(c => c.Id.ToString()));

        // Kapılar 1: A-B arası, 2: B-C arası.
        [TestCase(Closed, Closed, 1, "1|2")]
        [TestCase(Closed, Closed, 2, "2|3 1")]
        [TestCase(Opened, Closed, 1, "1 2|3")]
        [TestCase(Closed, Opened, 1, "1|2")]
        [TestCase(Opened, Opened, 1, "1 2 3|")]
        [TestCase(DoorState.Opening, DoorState.Opening, 1, "1 2 3|")]
        public void Chain_DependsOnDoorStates(DoorState first, DoorState second, int start, string expected)
        {
            var source = new FakeStructureSource(3, (1, 1, 2, 3, Door, first), (2, 1, 3, 3, Door, second));
            Assert.That(See(source, start), Is.EqualTo(expected));
        }

        [Test]
        public void ChangingTheStore_ChangesVisibility()
        {
            var source = new FakeStructureSource(2, (1, 1, 2, 3, Door, Closed));
            var doors = new DoorStateStore();
            Assert.That(See(source, 1, doors), Is.EqualTo("1|2"));

            // Kapı komşunun tarafından açılsa da aynı kapıdır.
            doors.Set(source[2].Portals[0], DoorState.Opening);
            Assert.That(See(source, 1, doors), Is.EqualTo("1 2|"));
            doors.Set(source[1].Portals[0], Closed);
            Assert.That(See(source, 2, doors), Is.EqualTo("2|1"));
        }

        [TestCase(EdgeState.Window)]
        [TestCase(EdgeState.Open)]
        public void WindowAndOpenEdge_AlwaysLetTheViewThrough(EdgeState kind)
        {
            var source = new FakeStructureSource(3, (1, 1, 2, 3, kind, Closed), (2, 1, 3, 3, Door, Closed));
            Assert.That(See(source, 1), Is.EqualTo("1 2|3"));
            Assert.That(source[1].Portals[0].Kind, Is.EqualTo(kind), "portalın türü korunur: pencere geçit değildir");
        }

        [Test]
        public void MaxPortalHops_LimitsTheSearch()
        {
            var links = new (int, int, int, int, EdgeState, DoorState)[6];
            for (int i = 0; i < 6; i++) links[i] = (i + 1, 1, i + 2, 3, EdgeState.Open, Closed);
            var source = new FakeStructureSource(7, links);
            Assert.That(See(source, 1, hops: 4), Is.EqualTo("1 2 3 4 5|"));
            Assert.That(See(source, 4, hops: 4), Is.EqualTo("4 5 3 6 2 7 1|"));
            Assert.That(See(source, 1), Is.EqualTo("1 2 3 4 5 6 7|"), "varsayılan sınır (8) zincirin tamamını görür");
            Assert.That(See(source, 1, hops: 5), Is.EqualTo("1 2 3 4 5 6|"));
            Assert.That(See(source, 1, hops: 1), Is.EqualTo("1 2|"));
            Assert.That(See(source, 1, hops: 0), Is.EqualTo("1|"));
        }

        [Test]
        public void MaxVisibleDistance_IsMeasuredToTheCellBox()
        {
            // Göz x = 0'da; 2. odanın dış yüzü 10 - 3.3 = 6.7 m, 3. odanınki 16.7 m ötede.
            var source = new FakeStructureSource(3, (1, 1, 2, 3, EdgeState.Open, Closed), (2, 1, 3, 3, Door, Closed));
            Assert.That(See(source, 1, distance: 6.6), Is.EqualTo("1|"));
            Assert.That(See(source, 1, distance: 6.8), Is.EqualTo("1 2|"));
            Assert.That(See(source, 1, distance: 16.8), Is.EqualTo("1 2|3"));
        }

        [Test]
        public void Loops_Terminate_AndACellIsInOnlyOneList()
        {
            // 1-2-3-1 döngüsü. 3'ün 1'e kapısı kapalı ama 2 üzerinden görünüyor: hazırlanana yazılmaz.
            var source = new FakeStructureSource(
                3, (1, 1, 2, 3, EdgeState.Open, Closed), (2, 1, 3, 3, EdgeState.Open, Closed), (3, 1, 1, 3, Door, Closed));
            Assert.That(See(source, 1), Is.EqualTo("1 2 3|"));
            Assert.That(See(source, 3), Is.EqualTo("3 2 1|"));
        }

        [Test]
        public void Order_IsDeterministic()
        {
            var source = new FakeStructureSource(
                5, (1, 2, 2, 0, Door, Opened), (1, 0, 3, 0, Door, Opened), (1, 1, 4, 0, Door, Closed), (3, 1, 5, 0, Door, Closed));
            Assert.That(See(source, 1), Is.EqualTo("1 3 2|4 5"), "kenar sırası, bağlantıların yazılış sırası değil");
            for (int i = 0; i < 5; i++) Assert.That(See(source, 1), Is.EqualTo("1 3 2|4 5"));
        }

        [Test]
        public void NoStartCell_SeesNothing()
        {
            var source = new FakeStructureSource(2, (1, 1, 2, 3, EdgeState.Open, Closed));
            Assert.That(See(source, 0), Is.EqualTo("|"));
        }

        [Test]
        public void TestComplex_FromSpawn()
        {
            var source = new SiteStructureSource();
            var doors = new DoorStateStore();
            var rendered = new List<StructureCell>();
            var prepared = new List<StructureCell>();
            var visibility = new CellVisibility(source, 1, 192.0);
            visibility.Compute(TestComplex.Spawn, new Vec3(0, 1, 0), doors, rendered, prepared);
            Assert.That(rendered, Is.EqualTo(new[] { TestComplex.Spawn, TestComplex.NorthRoom, TestComplex.ObservationRoom }));
            Assert.That(prepared, Is.EqualTo(new[] { TestComplex.Corridor, TestComplex.SouthRoom }));

            doors.Set(TestComplex.Spawn.Portals[0], DoorState.Opening);
            visibility.Compute(TestComplex.Spawn, new Vec3(0, 1, 0), doors, rendered, prepared);
            Assert.That(rendered, Does.Contain(TestComplex.Corridor));
            Assert.That(prepared, Is.EqualTo(new[] { TestComplex.SouthRoom, source.GetSite(1, SiteCoord.Root).ShaftCell }));
        }
    }
}
