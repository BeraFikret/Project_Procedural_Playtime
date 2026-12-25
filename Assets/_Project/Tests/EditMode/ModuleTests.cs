using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Modül verisi ve deneme katmanı (M7 aşama 3).</summary>
    public sealed class ModuleTests
    {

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

    }
}
