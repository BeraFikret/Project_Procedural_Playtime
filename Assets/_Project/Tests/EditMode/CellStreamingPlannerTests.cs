using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class CellStreamingPlannerTests
    {
        private static readonly Chunk3Coord Center = new Chunk3Coord(0, 0, 0);

        private CellStreamingPlanner planner;
        private readonly HashSet<CellPart> loaded = new HashSet<CellPart>();
        private readonly List<CellPart> toLoad = new List<CellPart>();
        private readonly List<CellPart> toUnload = new List<CellPart>();

        // Her biri tek chunk'a sığan odalar; kimlikleri x'teki chunk numarasından türetilir.
        private static StructureCell Cell(ulong id, int chunkX) =>
            StructureCell.FromRoom(PrismRoom.CreateRectangle(id, chunkX * 1024 + 512, 512, 48, 48, 0, 64, 48));

        private static readonly StructureCell A = Cell(1, 0);
        private static readonly StructureCell B = Cell(2, 1);
        private static readonly StructureCell C = Cell(3, 2);

        [SetUp]
        public void SetUp()
        {
            planner = new CellStreamingPlanner(WorldSettings.Default, new ChunkStreamingPlanner3D(3, 1, 1));
            loaded.Clear();
        }

        // Planı uygular ve yapılanları "+yüklenen -boşaltılan" olarak yazar.
        private string Step(double now, StructureCell[] rendered, StructureCell[] prepared, Chunk3Coord? center = null)
        {
            planner.Plan(
                center ?? Center, new List<StructureCell>(rendered), new List<StructureCell>(prepared), now, loaded, toLoad, toUnload);
            string log = "";
            foreach (CellPart part in toLoad)
            {
                Assert.That(loaded.Add(part), "kurulu parça yeniden yüklenmez");
                log += "+" + part.CellId;
            }

            foreach (CellPart part in toUnload)
            {
                Assert.That(loaded.Remove(part));
                log += "-" + part.CellId;
            }

            return log;
        }

        private static StructureCell[] Cells(params StructureCell[] cells) => cells;

        [Test]
        public void OnlyVisibleOrPreparedCells_AreLoaded_RenderedFirst()
        {
            Assert.That(Step(0, Cells(C), Cells(A)), Is.EqualTo("+3+1"), "görünen uzak oda, hazırlanan yakın odadan önce");
            Assert.That(planner.GetTier(3), Is.EqualTo(CellTier.Rendered));
            Assert.That(planner.GetTier(1), Is.EqualTo(CellTier.Prepared));
            Assert.That(planner.GetTier(2), Is.EqualTo(CellTier.Hidden));
            Assert.That(Step(0, Cells(C), Cells(A)), Is.Empty);
        }

        [Test]
        public void OpeningADoor_PromotesWithoutRebuilding()
        {
            Step(0, Cells(A), Cells(B));
            var before = new HashSet<CellPart>(loaded);
            Assert.That(Step(1, Cells(A, B), Cells(C)), Is.EqualTo("+3"), "yalnızca yeni hazırlanan hücre kurulur");
            Assert.That(planner.GetTier(2), Is.EqualTo(CellTier.Rendered));
            Assert.That(before.IsSubsetOf(loaded));
            Assert.That(Step(2, Cells(A), Cells(B)), Is.Empty);
            Assert.That(planner.GetTier(2), Is.EqualTo(CellTier.Prepared));
        }

        [Test]
        public void HiddenCell_WaitsForTheGracePeriod()
        {
            Step(0, Cells(A, B), Cells());
            Assert.That(planner.NextExpiry, Is.EqualTo(double.PositiveInfinity));
            Assert.That(Step(10, Cells(A), Cells()), Is.Empty);
            Assert.That(planner.GetTier(2), Is.EqualTo(CellTier.Hidden), "hemen gizlenir");
            Assert.That(planner.NextExpiry, Is.EqualTo(13.0));
            Assert.That(Step(12.9, Cells(A), Cells()), Is.Empty);
            Assert.That(planner.NextExpiry, Is.EqualTo(13.0), "ara planlar süreyi uzatmaz");
            Assert.That(Step(13, Cells(A), Cells()), Is.EqualTo("-2"));
            Assert.That(planner.NextExpiry, Is.EqualTo(double.PositiveInfinity));
        }

        [Test]
        public void FlickeringDoor_NeverRebuilds()
        {
            Step(0, Cells(A, B), Cells());
            for (int i = 1; i < 20; i++)
            {
                Assert.That(Step(i * 2.0, i % 2 == 0 ? Cells(A, B) : Cells(A), Cells()), Is.Empty);
            }
        }

        [Test]
        public void ZeroGrace_UnloadsAtOnce()
        {
            planner = new CellStreamingPlanner(WorldSettings.Default, new ChunkStreamingPlanner3D(3, 1, 1), 0.0);
            Step(0, Cells(A, B), Cells());
            Assert.That(Step(0, Cells(A), Cells()), Is.EqualTo("-2"));
        }

        [Test]
        public void Distance_UnloadsWithoutWaiting_WithHysteresis()
        {
            Step(0, Cells(A), Cells());
            Assert.That(Step(1, Cells(A), Cells(), new Chunk3Coord(4, 0, 0)), Is.Empty, "pay içinde");
            Assert.That(Step(1, Cells(A), Cells(), new Chunk3Coord(5, 0, 0)), Is.EqualTo("-1"));
            Assert.That(Step(1, Cells(A), Cells(), new Chunk3Coord(4, 0, 0)), Is.Empty, "yarıçapın dışında, yüklenmez");
            Assert.That(Step(1, Cells(A), Cells(), new Chunk3Coord(3, 0, 0)), Is.EqualTo("+1"));
        }

        [Test]
        public void Shaft_LoadsOnlyChunksInRange_NearestFirst_AndDeterministically()
        {
            Chunk3Coord center = Chunk3Math.FromWorld(WorldSettings.Default, 75, 1, 0);
            Step(0, Cells(SiteTestKit.RootShaftCell), Cells(), center);
            var first = new List<CellPart>(toLoad);
            Assert.That(first.Count, Is.GreaterThan(10));
            Assert.That(first[0].Chunk, Is.EqualTo(center));
            foreach (CellPart part in first)
            {
                Assert.That(Math.Abs(part.Chunk.X - center.X), Is.LessThanOrEqualTo(3));
                Assert.That(Math.Abs(part.Chunk.Y - center.Y), Is.LessThanOrEqualTo(1));
                Assert.That(SiteTestKit.RootShaftCell.Bounds.TouchesRegion(Chunk3Math.BoundsOf(WorldSettings.Default, part.Chunk)));
            }

            // Kurulu küme ters sırada doldurulsa da sonuç aynıdır.
            SetUp();
            for (int i = first.Count - 1; i >= 0; i--) loaded.Add(first[i]);
            Step(0, Cells(), Cells(), center);
            var unloadA = new List<CellPart>(toUnload);
            SetUp();
            foreach (CellPart part in first) loaded.Add(part);
            Step(0, Cells(), Cells(), center);
            Assert.That(toUnload, Is.EqualTo(unloadA));
            Assert.That(toUnload.Count, Is.EqualTo(first.Count));
            Assert.That(toUnload[toUnload.Count - 1].Chunk, Is.EqualTo(center), "boşaltma uzaktan yakına");
        }

        [Test]
        public void NoCells_UnloadEverything_AfterTheGracePeriod()
        {
            Step(0, Cells(A, B), Cells(C));
            Assert.That(Step(1, Cells(), Cells()), Is.Empty);
            Assert.That(Step(4, Cells(), Cells()), Is.EqualTo("-3-2-1"));
        }
    }
}
