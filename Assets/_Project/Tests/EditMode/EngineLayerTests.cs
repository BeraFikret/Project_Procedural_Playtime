using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Katman hattı (M7 aşama 1): örnek katman Core'a dokunmadan hücre ekler, diğer katmanları değiştirmez.</summary>
    public sealed class EngineLayerTests
    {
        private const int Range = 2;

        private static readonly WorldSettings Settings = WorldSettings.Default;

        // Test derlemesinde yazılmış örnek katman: her sitenin merkezinde, yüzeyin 100 m üstünde 4 × 4 m'lik bir oda.
        private sealed class BeaconLayer : SiteLayer
        {
            public const int FloorY = 1600;

            public override string Id => "test-beacon";

            public override int Order => 50;

            protected override void Build(SiteContext context)
            {
                ulong id = context.LayerHash(this) | (1UL << 63);
                int x = (int)(context.CenterX * StructureUnits.PerMeter);
                int z = (int)(context.CenterZ * StructureUnits.PerMeter);
                context.Cells.Add(new StructureCell(id, CellKind.Room, PrismRoom.CreateRectangle(id, x, z, 32, 32, 0, FloorY, 48)));
            }
        }

        [Test]
        public void SampleLayer_FromTheTestAssembly_AddsACellToEverySite()
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Default.With(new BeaconLayer()));
            var found = new List<StructureCell>();
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                StructureCell beacon = site.Cells[site.Cells.Count - 1];
                Assert.That(beacon.Rooms[0].FloorY, Is.EqualTo(BeaconLayer.FloorY), $"{coord}: örnek katmanın hücresi sonda");
                Assert.That(site.TryGetCell(beacon.Id, out _));

                // Akışın sorgusu da bulur.
                double cx = SiteMath.CenterX(Settings, coord), cz = SiteMath.CenterZ(Settings, coord);
                source.Query(SiteTestKit.Seed, new Aabb(new Vec3(cx - 1, 99, cz - 1), new Vec3(cx + 1, 101, cz + 1)), found);
                Assert.That(found, Does.Contain(beacon));
            }
        }

        [Test]
        public void AddingOrRemovingALayer_DoesNotChangeTheOtherLayers()
        {
            var plain = new SiteStructureSource();
            var withBeacon = new SiteStructureSource(definition: WorldDefinition.Default.With(new BeaconLayer()));
            var withoutLabs = new SiteStructureSource(definition: WorldDefinition.Default.Without("labs"));
            int labCells = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site a = plain.GetSite(SiteTestKit.Seed, coord);
                Site b = withBeacon.GetSite(SiteTestKit.Seed, coord);
                Assert.That(b.Cells.Count, Is.EqualTo(a.Cells.Count + 1));
                for (int i = 0; i < a.Cells.Count; i++) AssertSameCell(a.Cells[i], b.Cells[i]);
                Assert.That(b.LabBlocks.Count, Is.EqualTo(a.LabBlocks.Count));

                // Lab katmanı yokken: kollar ve trunk'lar aynı, lab girişleri yok.
                Site c = withoutLabs.GetSite(SiteTestKit.Seed, coord);
                Assert.That(c.LabEntrances.Count, Is.Zero);
                Assert.That(c.Chambers.Count, Is.EqualTo(a.Chambers.Count));
                Assert.That(c.Stairwells.Count, Is.EqualTo(a.Stairwells.Count));
                var rest = new List<StructureCell>();
                foreach (StructureCell cell in a.Cells) if (!IsLabEntrance(a, cell)) rest.Add(cell);
                labCells += a.Cells.Count - rest.Count;
                Assert.That(c.Cells.Count, Is.EqualTo(rest.Count));
                for (int i = 0; i < rest.Count; i++)
                {
                    if (rest[i].Kind != CellKind.Shaft) AssertSameCell(rest[i], c.Cells[i]);
                }
            }

            TestContext.Out.WriteLine($"lab katmanı olmadan {labCells} giriş hücresi eksik, diğer hücreler aynı");
            Assert.That(labCells, Is.GreaterThan(0));
        }

        // Şafttan önce sıralanan ve yer ayıran katman: kollar ve lab girişleri yine şafta bağlanabilmeli.
        private sealed class EarlyReserveLayer : SiteLayer
        {
            public override string Id => "aaa-early";

            public override int Order => -2000;

            protected override void Plan(SiteContext context)
            {
                // Sitenin köşesinde, hiçbir şeye değmeyen küçük bir kutu.
                long corner = context.Half - 64;
                context.Reserved.Add(ReservedShape.Box(corner, corner, 16, 16, 0, 0, 16));
            }
        }

        [Test]
        public void ALayerBeforeTheShaft_DoesNotChangeTheSite()
        {
            var plain = new SiteStructureSource();
            var early = new SiteStructureSource(definition: WorldDefinition.Default.With(new EarlyReserveLayer()));
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site a = plain.GetSite(SiteTestKit.Seed, coord), b = early.GetSite(SiteTestKit.Seed, coord);
                Assert.That(b.Cells.Count, Is.EqualTo(a.Cells.Count));
                for (int i = 0; i < a.Cells.Count; i++) AssertSameCell(a.Cells[i], b.Cells[i]);
            }

            Assert.That(() => SiteGenerator.Generate(SiteTestKit.Seed, Settings, SiteCoord.Root, WorldDefinition.Default.Without("shaft")),
                Throws.InvalidOperationException);
        }

        [Test]
        public void LayerChannels_KeepTheOldNumbers_AndDeriveNewOnesFromTheId()
        {
            Assert.That(new ChamberLayer().Channel, Is.EqualTo((int)HashChannel.SiteChambers));
            Assert.That(new LabLayer().Channel, Is.EqualTo((int)HashChannel.LabBlocks));
            Assert.That(new TrunkLayer().Channel, Is.EqualTo((int)HashChannel.TrunkEast));

            int beacon = new BeaconLayer().Channel;
            Assert.That(beacon, Is.EqualTo(LayerChannels.FromId("test-beacon")), "yalnızca Id'ye bağlı");
            Assert.That(beacon, Is.GreaterThanOrEqualTo(LayerChannels.FirstDerived));
            Assert.That(LayerChannels.FromId("test-beacon-2"), Is.Not.EqualTo(beacon));
        }

        [Test]
        public void WorldDefinition_RejectsDuplicateIds_AndSortsByOrder()
        {
            Assert.That(() => WorldDefinition.Default.With(new ChamberLayer()), Throws.ArgumentException);
            var definition = new WorldDefinition(new ISiteLayer[] { new LabLayer(), new BeaconLayer(), new ShaftLayer() });
            Assert.That(definition.Layers[0].Id, Is.EqualTo("shaft"));
            Assert.That(definition.Layers[2].Id, Is.EqualTo("test-beacon"));
        }

        private static bool IsLabEntrance(Site site, StructureCell cell)
        {
            foreach (Core.Labs.LabEntrance entrance in site.LabEntrances)
            {
                if (cell.Id == entrance.First.Id || cell.Id == entrance.Corner.Id || cell.Id == entrance.Second.Id) return true;
            }

            return false;
        }

        private static void AssertSameCell(StructureCell a, StructureCell b)
        {
            Assert.That((b.Id, b.Kind, b.Bounds.Min, b.Bounds.Max, b.Portals.Count, b.Solids.Count),
                Is.EqualTo((a.Id, a.Kind, a.Bounds.Min, a.Bounds.Max, a.Portals.Count, a.Solids.Count)), $"{a}");
        }
    }
}
