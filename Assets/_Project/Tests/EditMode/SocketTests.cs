using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Soketler ve ek açıklıklar (M7 aşama 2): tam eşleşme, birden çok açıklıklı duvar, zemin/tavan delikleri.</summary>
    public sealed class SocketTests
    {
        private static Socket DoorAt(int x, int z, SocketFacing facing, string[] tags = null) =>
            new Socket(1, SocketTypeCatalog.Door, x, 0, z, facing, 180, 240, tags);

        [Test]
        public void Sockets_MatchOnlyOnExactEquality()
        {
            Socket a = DoorAt(64, 0, SocketFacing.East);
            Assert.That(a.Matches(DoorAt(64, 0, SocketFacing.West)));
            Assert.That(a.Matches(DoorAt(68, 0, SocketFacing.West)), Is.False, "0.25 m kaymış");
            Assert.That(a.Matches(DoorAt(64, 0, SocketFacing.East)), Is.False, "aynı yön");
            Assert.That(a.Matches(new Socket(1, SocketTypeCatalog.Vent, 64, 0, 0, SocketFacing.West, 180, 240)), Is.False, "başka tür");
            Assert.That(a.Matches(new Socket(1, SocketTypeCatalog.Door, 64, 0, 0, SocketFacing.West, 180, 230)), Is.False, "başka ölçü");
            Assert.That(new Socket(1, SocketTypeCatalog.Door, 65, 0, 0, SocketFacing.East, 180, 240).IsOnGrid, Is.False);

            Socket tagged = DoorAt(64, 0, SocketFacing.East, new[] { "lab" });
            Assert.That(tagged.Matches(DoorAt(64, 0, SocketFacing.West, new[] { "lab", "metal" })));
            Assert.That(tagged.Matches(DoorAt(64, 0, SocketFacing.West, new[] { "cave" })), Is.False, "ortak etiket yok");
            Assert.That(tagged.Matches(DoorAt(64, 0, SocketFacing.West)), "etiketsiz soket her şeyle uyumlu");

            Assert.That(Socket.Rotate(SocketFacing.East, 1), Is.EqualTo(SocketFacing.North));
            Assert.That(Socket.Rotate(SocketFacing.South, 1), Is.EqualTo(SocketFacing.East));
            Assert.That(Socket.Rotate(SocketFacing.Up, 3), Is.EqualTo(SocketFacing.Up));
        }

        [Test]
        public void SocketTypes_AreData_AndExtensible()
        {
            SocketTypeCatalog defaults = SocketTypeCatalog.Default;
            foreach (string id in new[] { "door", "vent", "hatch", "window", "open" }) Assert.That(defaults.TryGet(id, out _), id);
            Assert.That(defaults.Get("hatch").IsHorizontal);
            Assert.That(defaults.Get("window").Passable, Is.False);

            var catalog = new SocketTypeCatalog();
            catalog.Register(new SocketTypeDefinition("bulkhead", true, false, true, false, 24, 32, EdgeState.Door));
            Assert.That(catalog.Get("bulkhead").HasCover);
            Assert.That(() => catalog.Register(new SocketTypeDefinition("bulkhead", true, false, true, false, 24, 32, EdgeState.Door)),
                Throws.ArgumentException);
        }

        private static IEnumerable<TestCaseData> OpeningRooms()
        {
            PrismRoom box = PrismRoom.CreateRectangle(7, 32, -48, 80, 64, 0, 160, 48);
            yield return new TestCaseData(box.WithEdge(0, EdgeState.Door)
                .WithOpening(RoomOpening.InWall("door", 0, -52, 0, 150, 225))
                .WithOpening(RoomOpening.InWall("vent", 0, 52, 8, 100, 100))).SetName("Açıklık: kapı + iki ek, aynı duvar");
            yield return new TestCaseData(box.WithEdge(1, EdgeState.Window)
                .WithOpening(RoomOpening.InWall("window", 1, 40, 16, 100, 100))
                .WithOpening(RoomOpening.InWall("door", 3, 0, 0, 180, 240))).SetName("Açıklık: pencere + ek pencere, karşıda ek kapı");
            yield return new TestCaseData(box
                .WithOpening(RoomOpening.InFloor("hatch", -32, 16, 100, 150))
                .WithOpening(RoomOpening.InFloor("hatch", 40, -24, 100, 100))
                .WithOpening(RoomOpening.InCeiling("hatch", 0, 0, 200, 100))).SetName("Açıklık: iki zemin kapağı + tavan kapağı");
            yield return new TestCaseData(PrismRoom.CreateRectangle(9, 0, 0, 80, 40, 90, 0, 48).WithEdge(2, EdgeState.Door)
                .WithOpening(RoomOpening.InFloor("hatch", 20, -8, 150, 100))
                .WithOpening(RoomOpening.InWall("vent", 2, 52, 4, 100, 100))).SetName("Açıklık: yaw 90, kapak ve vent");
            yield return new TestCaseData(PrismRoom.CreateRectangle(11, 0, 0, 64, 40, 270, 0, 48)
                .WithOpening(RoomOpening.InCeiling("hatch", -24, 12, 100, 100))).SetName("Açıklık: yaw 270, tavan kapağı");
            yield return new TestCaseData(SocketTestCells.RoomA).SetName("Açıklık: soket test odası A");

            // İnce konumlu (hizalama için 1/65536 m) ama eksene hizalı dikdörtgen: hazır modül odaları böyle kurulur.
            yield return new TestCaseData(box
                .WithOpening(RoomOpening.InFloor("hatch", -32, 16, 100, 150))
                .WithOpening(RoomOpening.InCeiling("hatch", 0, 0, 200, 100))
                .MovedToExact(2.0123, -3.0071).WithExactHalfWidth(5.0371)).SetName("Açıklık: ince konumlu oda, zemin + tavan kapağı");
            yield return new TestCaseData(PrismRoom.CreateRectangle(13, 0, 0, 80, 40, 90, 0, 48)
                .WithOpening(RoomOpening.InFloor("hatch", 20, -8, 150, 100))
                .MovedToExact(-7.00003, 11.4567)).SetName("Açıklık: ince konumlu oda, yaw 90, zemin kapağı");
        }

        [TestCaseSource(nameof(OpeningRooms))]
        public void RoomWithExtraOpenings_IsClosed_WithTheExpectedVolume_AndClipsWithoutLoss(PrismRoom room)
        {
            TriangleSoup soup = RoomMath.BuildWhole(room);
            Vec3 hole = soup.AreaVector;
            Assert.That(Math.Sqrt(Vec3.Dot(hole, hole)), Is.LessThan(5e-3), "yüzey kapalı değil");

            double expected = RoomMath.SolidVolume(room);
            foreach (RoomOpening opening in room.ExtraOpenings)
            {
                double area = opening.Width / 100.0 * (opening.Height / 100.0);
                expected -= area * (opening.Surface == OpeningSurface.Wall ? room.WallMeters
                    : opening.Surface == OpeningSurface.Floor ? PrismRoom.FloorThicknessMeters : PrismRoom.CeilingThicknessMeters);
            }

            Assert.That(soup.VolumeAround(RoomMath.WholeRegion(room).Min), Is.EqualTo(expected).Within(1e-4 * expected + 1e-2));

            var pieces = new TriangleSoup();
            foreach (Chunk3Coord coord in RoomMath.ChunksAround(room))
            {
                Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, coord);
                StructureGeometry geometry = RoomMath.Build(room, region);
                pieces.Add(geometry.Walls, region.Min);
                pieces.Add(geometry.Plates, region.Min);
            }

            Assert.That(pieces.Area, Is.EqualTo(soup.Area).Within(1e-3), "parçalara bölünce alan değişti");
            Assert.That(pieces.FindCoplanarOverlap(), Is.Null, "çift yüz");
        }

        [Test]
        public void ExtraOpenings_AreValidated()
        {
            PrismRoom box = PrismRoom.CreateRectangle(7, 0, 0, 64, 48, 0, 0, 48).WithEdge(0, EdgeState.Door);
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("door", 0, 8, 0, 180, 240)), Is.Not.Null, "asıl kapıya değiyor");
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("door", 0, 44, 0, 180, 240)), Is.Not.Null, "köşeye taşıyor");
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("door", 1, 0, 16, 180, 240)), Is.Not.Null, "tavanı aşıyor");
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("door", 9, 0, 0, 180, 240)), Is.Not.Null, "kenar yok");
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("hatch", 1, 0, 0, 100, 100)), Is.Not.Null, "kapak duvarda olmaz");
            Assert.That(box.WhyNotOpening(RoomOpening.InFloor("door", 0, 0, 180, 240)), Is.Not.Null, "kapı zeminde olmaz");
            Assert.That(box.WhyNotOpening(RoomOpening.InFloor("hatch", 56, 0, 100, 100)), Is.Not.Null, "duvara taşıyor");
            Assert.That(box.WhyNotOpening(RoomOpening.InWall("teleporter", 1, 0, 0, 100, 100)), Is.Not.Null, "bilinmeyen tür");

            // Kapılar arasında iki kanadın kayma payı kadar duvar kalmalı (0.8 + 0.65 m).
            PrismRoom once = box.WithOpening(RoomOpening.InWall("door", 1, -24, 0, 180, 240));
            Assert.That(once.WhyNotOpening(RoomOpening.InWall("door", 1, 10, 0, 180, 240)), Is.Not.Null, "öbür ek kapıya değiyor");
            Assert.That(once.WhyNotOpening(RoomOpening.InWall("door", 1, 20, 0, 150, 240)), Is.Not.Null, "kanatlara yer yok");
            Assert.That(once.WhyNotOpening(RoomOpening.InWall("door", 1, 28, 0, 150, 240)), Is.Null);

            PrismRoom holed = box.WithOpening(RoomOpening.InFloor("hatch", 0, 0, 100, 100));
            Assert.That(holed.WhyNotOpening(RoomOpening.InFloor("hatch", 16, 0, 100, 100)), Is.Not.Null, "deliğe değiyor");
            Assert.That(holed.WhyNotOpening(RoomOpening.InCeiling("hatch", 0, 0, 100, 100)), Is.Null, "tavan ayrı yüz");

            PrismRoom round = PrismRoom.CreateRound(8, 0, 0, 120, 24, 0, 0, 48);
            Assert.That(round.WhyNotOpening(RoomOpening.InFloor("hatch", 0, 0, 100, 100)), Is.Not.Null, "yuvarlak odada delik");
            PrismRoom yawed = PrismRoom.CreateRectangle(9, 0, 0, 64, 48, 30, 0, 48);
            Assert.That(yawed.WhyNotOpening(RoomOpening.InFloor("hatch", 0, 0, 100, 100)), Is.Not.Null, "eğik odada delik");
            Assert.That(() => box.WithOpening(RoomOpening.InWall("door", 0, 8, 0, 180, 240)), Throws.ArgumentException);

            // Oda sonradan değişince açıklıklar yeniden denetlenir.
            PrismRoom side = box.WithOpening(RoomOpening.InWall("door", 1, 0, 0, 180, 240));
            Assert.That(() => side.WithEdge(1, EdgeState.Door), Throws.InvalidOperationException, "asıl kapı ek kapının üstüne geldi");
            Assert.That(() => side.WithEdge(1, EdgeState.Open), Throws.InvalidOperationException, "kenar açıldı");
            // İnce konumlu eksen hizalı odada delik olur; deliğin merkezi odanın tam merkezini izler.
            PrismRoom fine = box.WithOpening(RoomOpening.InFloor("hatch", 16, 0, 100, 100)).MovedToExact(0.01, 0);
            var fineCell = new StructureCell(14, CellKind.Room, fine);
            int hatch = fineCell.IndexOfSlot(CellPortal.ExtraSlotOf(0, 0));
            DoorPlacement.Get(fineCell, fineCell.Portals[hatch], out Vec3 hatchOrigin, out _, out _, out double hatchWidth, out _);
            Assert.That(hatchOrigin.X, Is.EqualTo(0.01 + 1.0).Within(1e-4), "kapak deliğin ortasında");
            Assert.That(hatchWidth, Is.EqualTo(1.0).Within(1e-9));
            Assert.That(fineCell.Portals[hatch].Socket.X, Is.EqualTo(16), "soket en yakın 1/16 m'de");

            // Özel katalogdaki tür kesimiyle birlikte saklanır; hücre kurulurken varsayılan kataloğa bakılmaz.
            var catalog = new SocketTypeCatalog();
            catalog.Register(new SocketTypeDefinition("bulkhead", true, false, true, false, 120, 200, EdgeState.Door));
            PrismRoom custom = PrismRoom.CreateRectangle(12, 0, 0, 64, 48, 0, 0, 48).WithOpening(RoomOpening.InWall("bulkhead", 1, 0, 0, 120, 200), catalog);
            Assert.That(new StructureCell(12, CellKind.Room, custom).Portals[0].Kind, Is.EqualTo(EdgeState.Door));

            // Vent eşiği yürünen döşeme değildir; zemindeki kapı öyledir.
            Assert.That(RoomOpening.InWall("vent", 1, 0, 8, 100, 100).IsWalkable, Is.False);
            Assert.That(side.ExtraOpenings[0].IsWalkable);
        }

        [Test]
        public void ExtraOpenings_BecomePortals_WithAlignedSockets_AndDanglingDoorsAreUnresolved()
        {
            StructureCell a = SocketTestCells.CellA, b = SocketTestCells.CellB;
            Assert.That(a.Portals.Count, Is.EqualTo(4));
            CellPortal linked = a.Portals[a.IndexOfSlot(CellPortal.ExtraSlotOf(0, 0))];
            CellPortal other = b.Portals[b.IndexOfSlot(CellPortal.ExtraSlotOf(0, 0))];
            Assert.That(linked.HasLink && linked.LinkedCellId == b.Id && other.LinkedCellId == a.Id);
            Assert.That(linked.DoorId, Is.EqualTo(other.DoorId), "iki taraf aynı kapı");
            Assert.That(linked.OwnsDoor != other.OwnsDoor);
            Assert.That(linked.Socket.IsOnGrid && other.Socket.IsOnGrid);
            Assert.That(linked.Socket.Matches(other.Socket), $"{linked.Socket} / {other.Socket}");
            Assert.That(linked.Socket.X, Is.EqualTo(68));
            Assert.That(linked.Socket.Z, Is.EqualTo(-28));
            Assert.That(linked.IsLockedDoor(), Is.False);

            // M8: boşa açılan kapı, vent ve kapak kilitli DEĞİL, çözülmemiştir (bağlantısız, kapalı); kilit ancak
            // açma denemesinde doğar.
            for (int i = 1; i < 4; i++)
            {
                CellPortal portal = a.Portals[a.IndexOfSlot(CellPortal.ExtraSlotOf(0, i))];
                Assert.That(portal.IsLockedDoor(), Is.False, $"{portal.Socket}");
                Assert.That(portal.HasLink, Is.False);
                Assert.That(portal.Socket.LockReason, Is.Null.Or.Empty);
            }

            Socket hatch = a.Portals[a.IndexOfSlot(CellPortal.ExtraSlotOf(0, 3))].Socket;
            Assert.That(hatch.Facing, Is.EqualTo(SocketFacing.Down));
            Assert.That(hatch.Y, Is.EqualTo(SocketTestCells.FloorY - 8));
            Assert.That(hatch.X, Is.EqualTo(-32));
            Socket vent = a.Portals[a.IndexOfSlot(CellPortal.ExtraSlotOf(0, 2))].Socket;
            Assert.That(vent.Facing, Is.EqualTo(SocketFacing.North));
            Assert.That(vent.Y, Is.EqualTo(SocketTestCells.FloorY + 8));
            Assert.That(vent.Z, Is.EqualTo(60));

            // Kapağın yeri (DoorView bunu kullanır) iki tarafta aynı nokta, zıt yön.
            DoorPlacement.Get(a, linked, out Vec3 originA, out Vec3 forwardA, out _, out double widthA, out _);
            DoorPlacement.Get(b, other, out Vec3 originB, out Vec3 forwardB, out _, out _, out _);
            Vec3 gap = originA - originB;
            Assert.That(Vec3.Dot(gap, gap), Is.LessThan(1e-18));
            Assert.That(Vec3.Dot(forwardA, forwardB), Is.EqualTo(-1.0).Within(1e-9));
            Assert.That(widthA, Is.EqualTo(1.8).Within(1e-12));
        }

        [Test]
        public void LockedDoors_NeverOpen_AndHideWhatIsBehind()
        {
            // Sabit kilitli açıklık (Locked("test")): hiç açılmaz.
            StructureCell a = new StructureCell(SocketTestCells.IdA, CellKind.Room, new[]
            {
                PrismRoom.CreateRectangle(SocketTestCells.IdA, 0, 0, 64, 56, 0, SocketTestCells.FloorY, 48, wallCentimeters: 25)
                    .WithOpening(RoomOpening.InWall("door", 1, -16, 0, 180, 240).Locked("test"))
            });
            CellPortal locked = a.Portals[a.IndexOfSlot(CellPortal.ExtraSlotOf(0, 0))];
            Assert.That(locked.IsLockedDoor());
            var store = new DoorStateStore();
            store.Set(locked, DoorState.Open);
            Assert.That(store.Get(locked), Is.EqualTo(DoorState.Closed));
            Assert.That(store.Count, Is.Zero);
            Assert.That(store.Version, Is.Zero);

            // Kilit iki ucu birden bağlamalı: kilitli açıklık bağlanamaz (öbür taraf görüşü geçirirdi).
            var lockedLink = new PortalLink(SocketTestCells.IdA, CellPortal.ExtraSlotOf(0, 0), SocketTestCells.IdB, CellPortal.ExtraSlotOf(0, 0), DoorState.Open);
            PrismRoom roomA = PrismRoom.CreateRectangle(SocketTestCells.IdA, 0, 0, 64, 56, 0, SocketTestCells.FloorY, 48, wallCentimeters: 25)
                .WithOpening(RoomOpening.InWall("door", 1, -16, 0, 180, 240).Locked("test"));
            Assert.That(() => new StructureCell(SocketTestCells.IdA, CellKind.Room, new[] { roomA }, links: new[] { lockedLink }),
                Throws.ArgumentException);

            // Kapalı kapının arkası hazırlanır; kilitli kapının arkası ne görünür ne hazırlanır.
            var cellA = SocketTestCells.CellA;
            var source = new FakeStructureSource(cellA, SocketTestCells.CellB);
            var visibility = new CellVisibility(source, 0, 500.0, 64);
            var rendered = new List<StructureCell>();
            var prepared = new List<StructureCell>();
            visibility.Compute(cellA, new Vec3(0, 201, 0), store, rendered, prepared);
            Assert.That(rendered, Is.EqualTo(new[] { cellA }));
            Assert.That(prepared.Count, Is.EqualTo(1), "yalnızca bağlı kapalı kapının arkası (çözülmemişin arkası yok)");

            // Kilitsiz hali (bağlantı varsayılanı açık): B görünür.
            StructureCell freeA = SocketTestCells.CellA;
            var open = new FakeStructureSource(freeA, SocketTestCells.CellB);
            var openLink = new DoorStateStore();
            openLink.Set(freeA.Portals[freeA.IndexOfSlot(CellPortal.ExtraSlotOf(0, 0))], DoorState.Open);
            new CellVisibility(open, 0, 500.0, 64).Compute(freeA, new Vec3(0, 201, 0), openLink, rendered, prepared);
            Assert.That(rendered.Count, Is.EqualTo(2));
        }
    }
}
