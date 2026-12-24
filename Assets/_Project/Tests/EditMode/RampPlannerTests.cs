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

            int kind = Next(5);
            int depth = 60 + Next(301);
            bool cap = Next(2) == 1;
            int topY = cap ? -224 - 56 * Next(5) : 56;

            // Üç çokgen (Ø64, Ø128, Ø256) ve iki dikdörtgen (orta 40x34 m, dev 200x144 m).
            ShaftShape shape = kind < 3
                ? ShaftShape.Polygon(1UL, kind == 2 ? ShaftSize.Giant : ShaftSize.Medium, 512 << kind, 16 << kind, -depth * 16, topY, cap)
                : kind == 3
                    ? ShaftShape.Rectangle(1UL, ShaftSize.Medium, 320, 272, -depth * 16, topY, cap)
                    : ShaftShape.Rectangle(1UL, ShaftSize.Giant, 1600, 1152, -depth * 16, topY, cap);
            int minSteps = Math.Max(0, -FloorSteps(shape.MaxPortalY));
            int maxSteps = (-shape.MinPortalY) / 56;
            var portals = new List<RampPortal>();
            var used = new bool[8];
            int count = 1 + Next(5);
            for (int tries = 0; portals.Count < count && tries < 50; tries++)
            {
                int d = Next(8);
                int y = -56 * (minSteps + Next(maxSteps - minSteps + 1));
                if (!shape.HasDirection(d) || used[d] || portals.Exists(p => Math.Abs(p.Y - y) < 112)) continue;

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
                if (spec.IsCornerPathEdge(s.Edge))
                {
                    Assert.That(s.StartY, Is.EqualTo(s.EndY), $"{name}: köşe sahanlığı düz");
                    Assert.That(s.IsLanding, Is.False, $"{name}: köşe kat sahanlığı sayılmaz (kapı yalnızca kollarda)");
                }

                if (i == 0) continue;

                Assert.That(s.StartY, Is.EqualTo(plan[i - 1].EndY), $"{name}: dilim {i} kesintisiz");
                Assert.That(s.Edge, Is.EqualTo(spec.NextEdge(plan[i - 1].Edge)), $"{name}: her dilim bir sonraki kenarda");
            }

            Assert.That(plan[plan.Length - 1].EndY, Is.EqualTo(spec.FloorY / 16.0), $"{name}: zeminde biter");

            // Her kapının önünde tam o yükseklikte düz platform.
            foreach (RampPortal p in portals)
            {
                int edge = spec.PathEdgeOfRoomEdge(p.Edge);
                bool found = Array.Exists(plan, s => s.IsLanding && s.Edge == edge && s.StartY == p.Y / 16.0);
                Assert.That(found, $"{name}: {p} için platform yok");
            }

            // Ardışık iki sahanlık arası en çok bir kat (14 m). Daha uzun ara yalnızca iki durumda: eğim M4b ritmini
            // (kat / 4 kenar) aşmıyor, ya da iki portal arasında hiç ara sahanlık yok (konsa eğim ritmi aşardı).
            double rhythm = spec.LevelRise / 16.0 / spec.SlopedEdgesFor(spec.LevelRise);
            bool IsPortal(int index)
            {
                if (index == 0) return true;
                foreach (RampPortal p in portals)
                {
                    if (spec.PathEdgeOfRoomEdge(p.Edge) == plan[index].Edge && p.Y / 16.0 == plan[index].StartY) return true;
                }

                return false;
            }

            int previous = 0;
            for (int i = 1; i < plan.Length; i++)
            {
                if (!plan[i].IsLanding) continue;

                double rise = plan[previous].StartY - plan[i].StartY;
                bool gentle = true;
                for (int k = previous + 1; k < i; k++) gentle &= plan[k].StartY - plan[k].EndY <= rhythm + 1e-9;
                bool single = IsPortal(previous) && IsPortal(i);
                Assert.That(rise <= spec.LevelRise / 16.0 + 1e-9 || gentle || single, $"{name}: {plan[previous].StartY} -> {plan[i].StartY} m");
                previous = i;
            }

            Assert.That(plan[previous].StartY - spec.FloorY / 16.0, Is.LessThanOrEqualTo(spec.LevelRise / 16.0 + 1e-9), $"{name}: son sahanlık zemine yakın");

            // Ara sahanlıklı bir aralıkta eğim ritmi aşmaz (yürürken rampadan ayrılmamak için).
            for (int i = 0, from = 0; i < plan.Length; i++)
            {
                if (!plan[i].IsLanding || i == 0) continue;
                if (!IsPortal(i)) continue;

                bool hasMiddle = false;
                for (int k = from + 1; k < i; k++) hasMiddle |= plan[k].IsLanding;
                if (hasMiddle)
                {
                    for (int k = from + 1; k < i; k++)
                    {
                        Assert.That(plan[k].StartY - plan[k].EndY, Is.LessThanOrEqualTo(rhythm + 1e-9), $"{name}: dilim {k} ritimden dik");
                    }
                }

                from = i;
            }

            // Bir tur alttaki dilimle arada en az 4 m net boşluk (+ 0.4 m rampa kalınlığı).
            int turn = spec.PathEdgeCount;
            for (int i = 0; i + turn < plan.Length; i++)
            {
                Assert.That(plan[i].StartY - plan[i + turn].StartY, Is.GreaterThanOrEqualTo(4.4 - 1e-9), $"{name}: dilim {i}");
                Assert.That(plan[i].EndY - plan[i + turn].EndY, Is.GreaterThanOrEqualTo(4.4 - 1e-9), $"{name}: dilim {i}");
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
            int landing = Array.FindIndex(plan, 1, s => s.IsLanding && s.StartY == -21.0);
            Assert.That(plan[landing].Edge, Is.EqualTo(33));
            Assert.That(landing, Is.EqualTo(1 + spec.Sides), "tam bir tur: eğimli dilimler ve 10.5 m'de bir ara sahanlık");
            Assert.That(Array.FindAll(plan, s => s.IsLanding && s.StartY == -10.5).Length, Is.EqualTo(1), "21 m iki kata bölünür");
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
