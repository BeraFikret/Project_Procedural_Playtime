using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class RampPlannerTests
    {
        private const int Cases = 300;

        // Sabit tohumlu rastgele talep: 1-5 kapı, 8 yönden farklı kenarlarda, aralarında en az 7 m.
        private static (ShaftSpec Spec, List<RampPortal> Portals) RandomRequest(int i)
        {
            int draw = 0;
            int Next(int count) => (int)(WorldHash.Mix64(((ulong)(uint)i << 20) + (ulong)++draw) % (ulong)count);

            var variant = (ShaftVariant)Next(3);
            int depth = 60 + Next(301);
            bool cap = Next(2) == 1;
            var shape = new ShaftShape(1UL, variant, -depth * 16, cap ? -224 - 56 * Next(5) : 56, cap);
            int minSteps = Math.Max(0, -FloorSteps(shape.MaxPortalY));
            int maxSteps = (-shape.MinPortalY) / 56;
            var portals = new List<RampPortal>();
            var used = new bool[8];
            int count = 1 + Next(5);
            for (int tries = 0; portals.Count < count && tries < 50; tries++)
            {
                int d = Next(8);
                int y = -56 * (minSteps + Next(maxSteps - minSteps + 1));
                if (used[d] || portals.Exists(p => Math.Abs(p.Y - y) < 112)) continue;

                used[d] = true;
                portals.Add(new RampPortal(shape.DoorEdge(d), y));
            }

            RampPortal top = portals[0];
            foreach (RampPortal p in portals) if (p.Y > top.Y || (p.Y == top.Y && p.Edge < top.Edge)) top = p;
            return (shape.ToSpec(top.Y, top.Edge), portals);
        }

        private static int FloorSteps(int y) => Core.Coordinates.WorldMath.FloorDiv(y, 56);

        [Test]
        public void RandomRequests_AreAlwaysPlanned_AndKeepEveryRule()
        {
            int segments = 0, portalsSeen = 0;
            for (int i = 0; i < Cases; i++)
            {
                (ShaftSpec spec, List<RampPortal> portals) = RandomRequest(i);
                RampSegment[] plan = RampPlanner.Plan(spec, portals);
                segments += plan.Length;
                portalsSeen += portals.Count;
                AssertRules(spec, portals, plan, $"talep {i}");
            }

            TestContext.WriteLine($"{Cases} talep, {portalsSeen} kapı, ortalama {segments / (double)Cases:F1} dilim");
        }

        private static void AssertRules(ShaftSpec spec, IReadOnlyList<RampPortal> portals, RampSegment[] plan, string name)
        {
            Assert.That(plan[0].IsLanding, name);
            for (int i = 0; i < plan.Length; i++)
            {
                RampSegment s = plan[i];
                Assert.That(s.StartY, Is.GreaterThanOrEqualTo(s.EndY), $"{name}: monoton iner");
                if (s.IsLanding) Assert.That(s.StartY, Is.EqualTo(s.EndY), $"{name}: platform düz");
                if (i == 0) continue;

                Assert.That(s.StartY, Is.EqualTo(plan[i - 1].EndY), $"{name}: dilim {i} kesintisiz");
                Assert.That(s.Edge, Is.EqualTo(spec.NextEdge(plan[i - 1].Edge)), $"{name}: her dilim bir sonraki kenarda");
            }

            Assert.That(plan[plan.Length - 1].EndY, Is.EqualTo(spec.FloorY / 16.0), $"{name}: zeminde biter");

            // Her kapının önünde tam o yükseklikte düz platform.
            foreach (RampPortal p in portals)
            {
                bool found = Array.Exists(plan, s => s.IsLanding && s.Edge == p.Edge && s.StartY == p.Y / 16.0);
                Assert.That(found, $"{name}: {p} için platform yok");
            }

            // Bir tur alttaki dilimle arada en az 4 m net boşluk (+ 0.4 m rampa kalınlığı).
            for (int i = 0; i + spec.Sides < plan.Length; i++)
            {
                Assert.That(plan[i].StartY - plan[i + spec.Sides].StartY, Is.GreaterThanOrEqualTo(4.4 - 1e-9), $"{name}: dilim {i}");
                Assert.That(plan[i].EndY - plan[i + spec.Sides].EndY, Is.GreaterThanOrEqualTo(4.4 - 1e-9), $"{name}: dilim {i}");
            }

            // Eğim: rampanın gerçek yüzeylerinden ölçülür (en dik yer kısa iç kenardır).
            Shaft shaft = new Shaft(spec, 0.0, 0.0, portals);
            for (int i = 0; i < plan.Length; i++)
            {
                foreach (ConvexFace face in shaft.Solids[i].Faces)
                {
                    if (face.Normal.Y <= 0.5) continue;
                    double angle = Math.Acos(Math.Min(1.0, face.Normal.Y)) * 180.0 / Math.PI;
                    Assert.That(angle, Is.LessThanOrEqualTo(20.0), $"{name}: dilim {i}");
                    if (plan[i].IsLanding) Assert.That(angle, Is.EqualTo(0.0).Within(1e-6));
                }
            }
        }

        [Test]
        public void Plan_IsDeterministic_AndIndependentOfRequestOrder()
        {
            for (int i = 0; i < 50; i++)
            {
                (ShaftSpec spec, List<RampPortal> portals) = RandomRequest(i);
                RampSegment[] first = RampPlanner.Plan(spec, portals);
                var reversed = new List<RampPortal>(portals);
                reversed.Reverse();
                Assert.That(RampPlanner.Plan(spec, portals), Is.EqualTo(first));
                Assert.That(RampPlanner.Plan(spec, reversed), Is.EqualTo(first));
            }
        }

        [Test]
        public void SinglePortal_IsTheM4bRamp()
        {
            // M4b'nin 120 m'lik kök şaftı (ShaftSpec'in varsayılanları).
            var spec = new ShaftSpec(TestComplex.RootShaftId, startEdge: TestComplex.RootShaftDoorEdge);
            var legacy = new Shaft(spec, TestComplex.RootShaftCenter.X, TestComplex.RootShaftCenter.Z, 0);
            RampSegment[] plan = RampPlanner.Plan(spec, new[] { new RampPortal(spec.StartEdge, spec.TopLandingY) });
            Assert.That(plan, Is.EqualTo(legacy.Segments));
            Assert.That(plan.Length, Is.EqualTo(9 + 8 * 4 + 2), "M4b: 9 platform, 8 tam kat ve kısa son kat");
        }

        [Test]
        public void ExtraTurn_IsAdded_WhenTheNextPortalIsTooCloseAround()
        {
            // Bir sonraki kenarda 21 m aşağısı: eğim için tam tur gerekir.
            var spec = new ShaftSpec(1UL);
            RampSegment[] plan = RampPlanner.Plan(spec, new[] { new RampPortal(32, 0), new RampPortal(33, -336) });
            int landing = Array.FindIndex(plan, 1, s => s.IsLanding);
            Assert.That(plan[landing].Edge, Is.EqualTo(33));
            Assert.That(landing, Is.EqualTo(1 + spec.Sides), "tam bir tur eğimli dilim");
        }

        [Test]
        public void SameEdge_TwiceAFullTurnApart_IsPlanned()
        {
            var spec = new ShaftSpec(1UL);
            RampSegment[] plan = RampPlanner.Plan(spec, new[] { new RampPortal(32, 0), new RampPortal(32, -224) });
            Assert.That(Array.FindAll(plan, s => s.IsLanding && s.Edge == 32 && (s.StartY == 0.0 || s.StartY == -14.0)).Length, Is.EqualTo(2));
        }

        [TestCase(32, 0, 32, -16, "1 m: tur arası boşluk yetmez")]
        [TestCase(32, 0, 32, 0, "aynı portal iki kez")]
        [TestCase(32, 0, 33, -10, "bir tur ötede 4.4 m'den yakın")]
        [TestCase(32, -1920, 0, 0, "tabanda platform olmaz")]
        [TestCase(70, 0, 0, -100, "böyle bir kenar yok")]
        public void ImpossibleRequest_FailsWithAClearError(int edgeA, int yA, int edgeB, int yB, string why)
        {
            var spec = new ShaftSpec(1UL);
            var portals = new[] { new RampPortal(edgeA, yA), new RampPortal(edgeB, yB) };
            var output = new List<RampSegment> { default };
            Assert.That(RampPlanner.TryPlan(spec, portals, output, out string error), Is.False, why);
            Assert.That(output, Is.Empty);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            TestContext.WriteLine($"{why}: {error}");
            Assert.That(() => RampPlanner.Plan(spec, portals), Throws.ArgumentException);
            Assert.That(() => new Shaft(spec, 0.0, 0.0, portals), Throws.ArgumentException);
        }

        [Test]
        public void SameEdgeDoors_SplitTheShaftIntoSections_WithDistinctSlots()
        {
            var spec = new ShaftSpec(9UL);
            var portals = new[] { new RampPortal(32, 0), new RampPortal(0, -112), new RampPortal(32, -224), new RampPortal(16, -336) };
            var shaft = new Shaft(spec, 10.0, 20.0, portals);
            Assert.That(shaft.Rooms.Count, Is.EqualTo(2));
            Assert.That(shaft.PortalSlots, Is.EqualTo(new[] { 32, 0, 64 + 32, 64 + 16 }));
            Assert.That(shaft.Rooms[0].HasFloor, Is.False);
            Assert.That(shaft.Rooms[1].HasCeiling, Is.False);
            Assert.That(shaft.Rooms[0].FloorY, Is.EqualTo(shaft.Rooms[1].FloorY + shaft.Rooms[1].Height), "bölümler birbirine değer");

            StructureCell cell = shaft.ToCell();
            Assert.That(cell.Portals.Count, Is.EqualTo(4));
            for (int i = 0; i < portals.Length; i++)
            {
                CellPortal portal = cell.Portals[cell.IndexOfSlot(shaft.PortalSlots[i])];
                cell.Rooms[portal.RoomIndex].GetOpeningHeights(portal.Edge, out double sill, out double lintel);
                Assert.That(sill, Is.EqualTo(portals[i].Y / 16.0), "eşik platformla aynı hizada");
                Assert.That(lintel, Is.LessThanOrEqualTo(cell.Rooms[portal.RoomIndex].FloorYMeters + cell.Rooms[portal.RoomIndex].HeightMeters));
            }

            // Bölünmüş şaftın alanı iki bölümün ve rampanın toplamıdır; kırpınca korunur.
            double whole = RoomMath.BuildCell(cell).Area;
            double pieces = 0.0;
            foreach (Core.Coordinates.Chunk3Coord coord in RoomMath.ChunksAround(cell.Bounds))
            {
                pieces += RoomMath.BuildCell(cell, Core.Coordinates.Chunk3Math.BoundsOf(Core.Generation.WorldSettings.Default, coord)).Area;
            }

            Assert.That(pieces, Is.EqualTo(whole).Within(1e-6 * whole));
        }
    }
}
