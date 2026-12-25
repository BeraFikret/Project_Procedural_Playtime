using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Modül verisi ve deneme katmanı (M7 aşama 3).</summary>
    public sealed class ModuleTests
    {
        private static WorldDefinition WithModules(ModuleCatalog catalog) => WorldDefinition.Default.With(new ModuleTestLayer(catalog));

        [Test]
        public void ExampleModules_AreValid()
        {
            ModuleCatalog catalog = TestModules.Examples;
            Assert.That(catalog.Modules.Count, Is.EqualTo(3));
            Assert.That(catalog.TryGet("test_corner_room", out ModuleDefinition corner));
            Assert.That(corner.ExternalSockets.Count, Is.EqualTo(2));
            Assert.That(new ModuleCatalog(new[] { TestModules.TwoRooms }).Modules[0].PartnerOf(1), Is.EqualTo(2), "iç kapı eşleşti");
        }

        private static IEnumerable<TestCaseData> BrokenModules()
        {
            GridBox room = TestModules.Room;
            yield return Case("ızgarasında değil", new[] { room }, TestModules.Door(2, -48, SocketFacing.South));
            yield return Case("hacmin dışında", new[] { room }, TestModules.Door(0, -80, SocketFacing.South));
            yield return Case("duvara bakmıyor", new[] { room }, TestModules.Door(0, -48, SocketFacing.North));
            yield return Case("sığmıyor", new[] { room }, TestModules.Door(36, -48, SocketFacing.South));
            yield return Case("pivot", new[] { new GridBox(-48, 0, -48, 48, 60, 48) }, TestModules.Door(0, -48, SocketFacing.South));
            yield return Case("ızgarasında değil", new[] { new GridBox(-46, -8, -48, 48, 52, 48) }, TestModules.Door(0, -48, SocketFacing.South));
            yield return Case("iç içe", new[] { room, new GridBox(40, -8, -48, 136, 52, 48) }, TestModules.Door(0, -48, SocketFacing.South));
            yield return Case("eşi yok", new[] { room, new GridBox(48, -8, -48, 144, 52, 48) },
                TestModules.Door(0, -48, SocketFacing.South), new Socket(0, SocketTypeCatalog.Door, 48, 0, 0, SocketFacing.East, 180, 240));
            yield return Case("duvara konur", new[] { room }, new Socket(0, SocketTypeCatalog.Door, 0, -8, 0, SocketFacing.Down, 180, 240));
            yield return Case("bilinmeyen soket türü", new[] { room }, new Socket(0, "teleporter", 0, 0, -48, SocketFacing.South, 100, 100));
        }

        private static TestCaseData Case(string expected, GridBox[] boxes, params Socket[] sockets) =>
            new TestCaseData(expected, new ModuleDefinition("bozuk", boxes, sockets)).SetName($"Modül hatası: {expected}");

        [TestCaseSource(nameof(BrokenModules))]
        public void BrokenModule_GivesAClearTurkishError(string expected, ModuleDefinition module)
        {
            List<string> errors = module.Validate();
            Assert.That(errors, Is.Not.Empty);
            Assert.That(string.Join("\n", errors), Does.Contain(expected));
            Assert.That(() => new ModuleCatalog(new[] { module }), Throws.ArgumentException);
        }

        [Test]
        public void DuplicateIds_AreRejected()
        {
            Assert.That(ModuleCatalog.TryCreate(new[] { TestModules.CornerRoom, TestModules.CornerRoom }, out _, out List<string> errors), Is.False);
            Assert.That(string.Join("\n", errors), Does.Contain("tekrar ediyor"));
        }

        [Test]
        public void DepthCurve_IsIntegerAndClamped()
        {
            var curve = new ModuleDepthCurve(new[] { new ModuleDepthPoint(0, 0), new ModuleDepthPoint(100, 10), new ModuleDepthPoint(300, 2) });
            Assert.That(curve.WeightAt(-50), Is.EqualTo(0));
            Assert.That(curve.WeightAt(50), Is.EqualTo(5));
            Assert.That(curve.WeightAt(200), Is.EqualTo(6));
            Assert.That(curve.WeightAt(5000), Is.EqualTo(2));
            Assert.That(ModuleDepthCurve.Constant.WeightAt(1234), Is.EqualTo(1));
        }

        [Test]
        public void ModuleTestLayer_PlacesModules_ReachableFromSpawn_AndAligned()
        {
            var source = new SiteStructureSource(definition: WithModules(TestModules.Examples));
            Site site = source.GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Assert.That(site.Modules.Count, Is.GreaterThanOrEqualTo(2), "modüller yerleşmedi");
            TestContext.WriteLine(string.Join(", ", site.Modules));

            var moduleCells = new HashSet<ulong>();
            foreach (ModulePlacement placement in site.Modules)
            {
                foreach (ulong id in placement.CellIds)
                {
                    Assert.That(site.TryGetCell(id, out _), $"{placement}: hücresi sitede yok");
                    Assert.That(site.TryGetModule(id, out ModulePlacement back) && back == placement);
                    moduleCells.Add(id);
                }

                for (int n = 0; n < placement.Module.AiNodes.Count; n++)
                {
                    Vec3 node = placement.AiNodeMeters(n);
                    Assert.That(site.Cells.Any(c => moduleCells.Contains(c.Id) && c.ContainsInner(node + new Vec3(0, 0.5, 0))), $"{placement}: düğüm {n} odanın dışında");
                }
            }

            // Spawn'dan kapılarla (kilitli olmayan) bütün modül hücrelerine varılır; her bağlı kapı hizalı.
            var seen = new HashSet<ulong> { TestComplex.Spawn.Id };
            var queue = new Queue<StructureCell>();
            Assert.That(site.TryGetCell(TestComplex.Spawn.Id, out StructureCell spawn));
            queue.Enqueue(spawn);
            while (queue.Count > 0)
            {
                StructureCell cell = queue.Dequeue();
                if (cell.Id != TestComplex.Spawn.Id && !moduleCells.Contains(cell.Id) && cell.Id != ModuleTestLayer.ConnectorId &&
                    cell.Id != TestComplex.SouthRoomId) continue;

                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    CellPortal portal = cell.Portals[p];
                    if (portal.Kind != EdgeState.Door || portal.IsLockedDoor() || !portal.HasLink) continue;
                    Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, cell, p, out StructureCell other), $"{cell} {p}: arkası boş");
                    CellPortal back = other.Portals.First(q => q.DoorId == portal.DoorId);
                    Assert.That(back.OwnsDoor, Is.Not.EqualTo(portal.OwnsDoor), "kapının tek sahibi olur");
                    DoorPlacement.Get(cell, portal, out Vec3 at, out Vec3 facing, out _, out double width, out _);
                    DoorPlacement.Get(other, back, out Vec3 otherAt, out Vec3 otherFacing, out _, out double otherWidth, out _);
                    Vec3 gap = at - otherAt;
                    Assert.That(System.Math.Sqrt(Vec3.Dot(gap, gap)), Is.LessThan(1e-3), $"{cell} / {other}: kapılar hizasız");
                    Assert.That(Vec3.Dot(facing, otherFacing), Is.LessThan(-0.999));
                    Assert.That(width, Is.EqualTo(otherWidth).Within(1e-9));
                    if (seen.Add(other.Id)) queue.Enqueue(other);
                }
            }

            foreach (ulong id in moduleCells) Assert.That(seen, Does.Contain(id), $"{id:X}: spawn'dan varılamıyor");

            // Modül kutuları başka hücreye girmez (yüzle değmek serbest).
            foreach (StructureCell cell in site.Cells.Where(c => moduleCells.Contains(c.Id) || c.Id == ModuleTestLayer.ConnectorId))
            {
                foreach (StructureCell other in site.Cells)
                {
                    if (other.Id == cell.Id) continue;
                    Assert.That(Overlap(cell.Bounds, other.Bounds), Is.False, $"{cell} ile {other} çakışıyor");
                }
            }
        }

        [Test]
        public void TwoBoxModule_LinksItsRoomsInside()
        {
            var source = new SiteStructureSource(definition: WithModules(new ModuleCatalog(new[] { TestModules.TwoRooms })));
            Site site = source.GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Assert.That(site.Modules.Count, Is.EqualTo(1));
            ModulePlacement placement = site.Modules[0];
            Assert.That(site.TryGetCell(placement.CellIds[0], out StructureCell a));
            Assert.That(site.TryGetCell(placement.CellIds[1], out StructureCell b));
            int inner = a.Portals.ToList().FindIndex(p => p.HasLink && p.LinkedCellId == b.Id);
            Assert.That(inner, Is.GreaterThanOrEqualTo(0), "iç kapı yok");
            Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, a, inner, out StructureCell linked) && linked.Id == b.Id);
        }

        [Test]
        public void Placement_IsDeterministic_AndOtherSitesAreUnchanged()
        {
            WorldDefinition definition = WithModules(TestModules.Examples);
            Site first = new SiteStructureSource(useCache: false, definition: definition).GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Site second = new SiteStructureSource(useCache: false, definition: definition).GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Assert.That(second.Modules.Select(m => m.ToString()), Is.EqualTo(first.Modules.Select(m => m.ToString())));
            Assert.That(second.Cells.Select(c => c.ToString()), Is.EqualTo(first.Cells.Select(c => c.ToString())));

            // Katman yalnızca kök siteye ekler; varsayılan dünyada modül yok.
            var plain = new SiteStructureSource(useCache: false);
            Site plainRoot = plain.GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Assert.That(plainRoot.Modules, Is.Empty);
            var added = new HashSet<ulong>(first.Modules.SelectMany(m => m.CellIds)) { ModuleTestLayer.ConnectorId };
            Assert.That(first.Cells.Where(c => !added.Contains(c.Id) && c.Id != TestComplex.SouthRoomId).Select(c => c.ToString()),
                Is.EqualTo(plainRoot.Cells.Where(c => c.Id != TestComplex.SouthRoomId).Select(c => c.ToString())));
            var neighbor = new SiteCoord(1, 0);
            Assert.That(new SiteStructureSource(useCache: false, definition: definition).GetSite(SiteTestKit.Seed, neighbor).Cells.Select(c => c.ToString()),
                Is.EqualTo(plain.GetSite(SiteTestKit.Seed, neighbor).Cells.Select(c => c.ToString())));
        }

        [Test]
        public void EmptyLibrary_ChangesNothing()
        {
            Site site = new SiteStructureSource(useCache: false, definition: WithModules(ModuleCatalog.Empty)).GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Site plain = new SiteStructureSource(useCache: false).GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Assert.That(site.Cells.Select(c => c.ToString()), Is.EqualTo(plain.Cells.Select(c => c.ToString())));
        }

        private static bool Overlap(in Aabb a, in Aabb b)
        {
            const double Eps = 1e-3;
            return a.Min.X + Eps < b.Max.X && b.Min.X + Eps < a.Max.X && a.Min.Y + Eps < b.Max.Y && b.Min.Y + Eps < a.Max.Y &&
                   a.Min.Z + Eps < b.Max.Z && b.Min.Z + Eps < a.Max.Z;
        }
    }
}
