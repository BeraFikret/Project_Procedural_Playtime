using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class Chunk3Tests
    {
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [Test]
        public void StructureSettings_HaveTheAgreedDefaults()
        {
            Assert.That(Settings.GeneratorMode, Is.EqualTo(GeneratorMode.Structures));
            Assert.That(Settings.ChunkHeightMeters, Is.EqualTo(32.0));
            // M5 kararı (km derinlik): en derin taban -3000 m, düşme sınırı onun 100 m altı; kök şaft 900 m,
            // diğer şaftlar 300-3000 m. M8 iskelet kapıları: dev şaftta ~28 m, ortada ~14 m inişte bir, trunk'ta ~24 m'de bir.
            Assert.That(Settings.MaxWorldDepthMeters, Is.EqualTo(3000));
            Assert.That(Settings.FallResetY, Is.EqualTo(-(Settings.MaxWorldDepthMeters + 100.0)));
            Assert.That(Settings.RootShaftDepthMeters, Is.EqualTo(900));
            Assert.That(Settings.MinShaftDepthMeters, Is.EqualTo(300));
            Assert.That(Settings.GiantShaftDoorSpacingMeters, Is.EqualTo(28));
            Assert.That(Settings.MediumShaftDoorSpacingMeters, Is.EqualTo(14));
            Assert.That(Settings.TrunkDoorSpacingMeters, Is.EqualTo(24));
            Assert.That(PrismRoom.MaxShaftHeight, Is.EqualTo(3004 * 16));
            Assert.That(Settings.SiteCellSizeMeters, Is.EqualTo(640));
            Assert.That(Settings.ExtraLinkProbability, Is.EqualTo(0.15));
            Assert.That(Settings.SiteCacheCapacity, Is.EqualTo(64));
            Assert.That(() => new WorldSettings(maxWorldDepthMeters: 3001), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(minShaftDepthMeters: 3001), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(rootShaftDepthMeters: 40), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(giantShaftDoorSpacingMeters: 6), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(mediumShaftDoorSpacingMeters: 6), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(trunkDoorSpacingMeters: 5), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(extraLinkProbability: 1.5), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new WorldSettings(chunkHeightMeters: 0.0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [TestCase(0.0, 0.0, 0.0, 0, 0, 0)]
        [TestCase(-0.001, -0.001, -0.001, -1, -1, -1)]
        [TestCase(64.0, 32.0, 64.0, 1, 1, 1)]
        [TestCase(63.999, 31.999, 63.999, 0, 0, 0)]
        [TestCase(-64.0, -32.0, -64.0, -1, -1, -1)]
        [TestCase(-64.001, -32.001, -64.001, -2, -2, -2)]
        public void FromWorld_FloorsTowardsMinusInfinity(double x, double y, double z, int cx, int cy, int cz)
        {
            Assert.That(Chunk3Math.FromWorld(Settings, x, y, z), Is.EqualTo(new Chunk3Coord(cx, cy, cz)));
        }

        [Test]
        public void Bounds_OfNeighbours_ShareTheSamePlane()
        {
            for (int i = -50; i < 50; i++)
            {
                Aabb a = Chunk3Math.BoundsOf(Settings, new Chunk3Coord(i, i, i));
                Aabb b = Chunk3Math.BoundsOf(Settings, new Chunk3Coord(i + 1, i + 1, i + 1));
                Assert.That(a.Max, Is.EqualTo(b.Min));
                Assert.That(Chunk3Math.FromWorld(Settings, a.Min.X, a.Min.Y, a.Min.Z), Is.EqualTo(new Chunk3Coord(i, i, i)));
            }
        }

        [Test]
        public void Plan_LoadsBothRadii_CenterFirst()
        {
            var center = new Chunk3Coord(-5, -2, 7);
            var load = new List<Chunk3Coord>();
            var unload = new List<Chunk3Coord>();
            new ChunkStreamingPlanner3D(3, 1, 1).Plan(center, new HashSet<Chunk3Coord>(), load, unload);

            Assert.That(load.Count, Is.EqualTo(7 * 7 * 3));
            Assert.That(new HashSet<Chunk3Coord>(load).Count, Is.EqualTo(load.Count));
            Assert.That(unload, Is.Empty);
            Assert.That(load[0], Is.EqualTo(center));
            for (int i = 0; i < load.Count; i++)
            {
                int ring = Math.Max(Math.Abs(load[i].Y + 2), Math.Max(Math.Abs(load[i].X + 5), Math.Abs(load[i].Z - 7)));
                Assert.That(ring <= 1, Is.EqualTo(i < 27), "oyuncunun çevresindeki 3x3x3 önce gelmeli");
                Assert.That(Math.Abs(load[i].Y + 2), Is.LessThanOrEqualTo(1));
            }
        }

        [Test]
        public void Plan_KeepsChunksInsideTheMargin_OnBothAxes()
        {
            var planner = new ChunkStreamingPlanner3D(2, 1, 1);
            var loaded = new HashSet<Chunk3Coord>();
            var load = new List<Chunk3Coord>();
            var unload = new List<Chunk3Coord>();
            planner.Plan(default, loaded, load, unload);
            loaded.UnionWith(load);

            planner.Plan(new Chunk3Coord(1, 0, 0), loaded, load, unload);
            Assert.That(load.Count, Is.EqualTo(5 * 3));
            Assert.That(unload, Is.Empty);
            planner.Plan(new Chunk3Coord(0, 1, 0), loaded, load, unload);
            Assert.That(load.Count, Is.EqualTo(25));
            Assert.That(unload, Is.Empty);

            planner.Plan(new Chunk3Coord(2, 0, 0), loaded, load, unload);
            Assert.That(unload.Count, Is.EqualTo(5 * 3));
            Assert.That(unload, Has.All.Matches<Chunk3Coord>(c => c.X == -2));
            planner.Plan(new Chunk3Coord(0, 2, 0), loaded, load, unload);
            Assert.That(unload.Count, Is.EqualTo(25));
            Assert.That(unload, Has.All.Matches<Chunk3Coord>(c => c.Y == -1));
        }

        [Test]
        public void Plan_OrderDoesNotDependOnInsertionOrder()
        {
            var planner = new ChunkStreamingPlanner3D(2, 1, 0);
            var coords = new List<Chunk3Coord>();
            for (int i = 0; i < 300; i++) coords.Add(new Chunk3Coord(i * 37 % 13, i * 17 % 7, i * 29 % 11));
            var forward = new HashSet<Chunk3Coord>(coords);
            coords.Reverse();
            var backward = new HashSet<Chunk3Coord>(coords);
            List<Chunk3Coord> loadA = new List<Chunk3Coord>(), unloadA = new List<Chunk3Coord>();
            List<Chunk3Coord> loadB = new List<Chunk3Coord>(), unloadB = new List<Chunk3Coord>();
            planner.Plan(new Chunk3Coord(4, 2, 4), forward, loadA, unloadA);
            planner.Plan(new Chunk3Coord(4, 2, 4), backward, loadB, unloadB);

            Assert.That(unloadA, Is.Not.Empty);
            Assert.That(loadB, Is.EqualTo(loadA));
            Assert.That(unloadB, Is.EqualTo(unloadA));
            Assert.That(Ring(unloadA[0]), Is.GreaterThanOrEqualTo(Ring(unloadA[unloadA.Count - 1])), "uzak olan önce boşalır");
        }

        private static int Ring(Chunk3Coord c) => Math.Max(Math.Abs(c.Y - 2), Math.Max(Math.Abs(c.X - 4), Math.Abs(c.Z - 4)));

        [TestCase(0, 1, 1)]
        [TestCase(1, -1, 1)]
        [TestCase(1, 1, -1)]
        public void Planner_RejectsInvalidRadii(int load, int vertical, int margin)
        {
            Assert.That(() => new ChunkStreamingPlanner3D(load, vertical, margin), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }
}
