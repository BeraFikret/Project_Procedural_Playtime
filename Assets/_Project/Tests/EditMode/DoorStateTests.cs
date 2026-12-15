using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class DoorStateTests
    {
        private static CellPortal Door(ulong id, DoorState defaultState) => new CellPortal(0, 0, EdgeState.Door, id, defaultState, true, null);

        [Test]
        public void DoorId_IsDeterministic_AndUnique()
        {
            var seen = new HashSet<ulong>();
            for (ulong room = 0; room < 2000; room++)
            {
                for (int edge = 0; edge < 64; edge++)
                {
                    ulong id = DoorId.Create(room, edge);
                    Assert.That(id, Is.EqualTo(DoorId.Create(room, edge)));
                    Assert.That(seen.Add(id), $"oda {room} kenar {edge} çakıştı");
                }
            }
        }

        [Test]
        public void DefaultState_IsClosedForAboutThreeQuarters()
        {
            const int Count = 40000;
            int closed = 0;
            for (int i = 0; i < Count; i++)
            {
                DoorState state = DoorId.DefaultState(DoorId.Create((ulong)(i / 32), i % 32));
                Assert.That(state, Is.Not.EqualTo(DoorState.Opening));
                if (state == DoorState.Closed) closed++;
            }

            TestContext.WriteLine($"Kapalı: %{100.0 * closed / Count:F2}");
            Assert.That(closed / (double)Count, Is.EqualTo(0.75).Within(0.01));
        }

        [Test]
        public void Store_KeepsOnlyDifferencesFromTheDefault()
        {
            var store = new DoorStateStore();
            CellPortal door = Door(7, DoorState.Closed);
            Assert.That(store.Get(door), Is.EqualTo(DoorState.Closed));
            Assert.That(store.Get(Door(8, DoorState.Open)), Is.EqualTo(DoorState.Open));

            store.Set(door, DoorState.Closed);
            Assert.That((store.Count, store.Version), Is.EqualTo((0, 0)), "değişiklik yok");
            store.Set(door, DoorState.Opening);
            store.Set(door, DoorState.Open);
            store.Set(door, DoorState.Open);
            Assert.That((store.Count, store.Version, store.Get(door)), Is.EqualTo((1, 2, DoorState.Open)));
            store.Set(door, DoorState.Closed);
            Assert.That((store.Count, store.Version, store.Get(door)), Is.EqualTo((0, 3, DoorState.Closed)));
        }

        [Test]
        public void Store_DoesNotDependOnTheOrderOfWrites()
        {
            var forward = new DoorStateStore();
            var backward = new DoorStateStore();
            for (int i = 0; i < 500; i++) forward.Set(DoorAt(i), Wanted(i));
            for (int i = 499; i >= 0; i--) backward.Set(DoorAt(i), Wanted(i));
            for (int i = 0; i < 500; i++)
            {
                Assert.That(forward.Get(DoorAt(i)), Is.EqualTo(Wanted(i)));
                Assert.That(backward.Get(DoorAt(i)), Is.EqualTo(Wanted(i)));
            }

            Assert.That(forward.Count, Is.EqualTo(backward.Count));
        }

        private static CellPortal DoorAt(int i) => Door(DoorId.Create((ulong)i, 0), DoorId.DefaultState(DoorId.Create((ulong)i, 0)));

        private static DoorState Wanted(int i) => i % 3 == 0 ? DoorState.Open : DoorState.Closed;

        [Test]
        public void LinkedDoor_IsOneDoor_WithOneOwner()
        {
            var source = new FakeStructureSource(2, (1, 1, 2, 3, EdgeState.Door, DoorState.Open));
            CellPortal a = source[1].Portals[0], b = source[2].Portals[0];
            Assert.That(a.DoorId, Is.EqualTo(b.DoorId).And.EqualTo(DoorId.Create(1, 1)));
            Assert.That(a.OwnsDoor && !b.OwnsDoor);
            Assert.That((a.LinkedCellId, b.LinkedCellId), Is.EqualTo((2UL, 1UL)));
            Assert.That((a.DefaultDoorState, b.DefaultDoorState), Is.EqualTo((DoorState.Open, DoorState.Open)));

            StructureCell lone = StructureCell.FromRoom(PrismRoom.CreateRectangle(9, 0, 0, 48, 48, 0, 0, 48).WithEdge(2, EdgeState.Door));
            Assert.That(lone.Portals.Count, Is.EqualTo(1));
            Assert.That(!lone.Portals[0].HasLink && lone.Portals[0].OwnsDoor);
        }
    }
}
