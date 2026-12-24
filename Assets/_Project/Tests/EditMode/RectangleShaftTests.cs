using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class RectangleShaftTests
    {
        // 40 x 34 m'lik orta şaft, 200 m derin, dört yanda kapı.
        private static Shaft CreateShaft(bool counterClockwise)
        {
            var portals = new List<RampPortal>
            {
                new RampPortal(1, -112), new RampPortal(2, -560), new RampPortal(3, -1120), new RampPortal(0, -2240),
            };
            ShaftSpec spec = ShaftSpec.CreateRectangle(
                7UL, 320, 272, 100, -3200, 56, -112, 1, sectionHeight: ShaftShape.SectionHeight,
                turnsCounterClockwise: counterClockwise);
            return new Shaft(spec, 41.5, -17.25, portals);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Corners_AreFlatSquares_AndTheWalkwayIsContinuous(bool counterClockwise)
        {
            Shaft shaft = CreateShaft(counterClockwise);
            ShaftSpec spec = shaft.Spec;
            double width = spec.RampWidth / 16.0;
            int corners = 0;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment s = shaft.Segments[i];
                List<Vec3> top = TopCorners(shaft.Solids[i]);
                if (spec.IsCornerPathEdge(s.Edge))
                {
                    corners++;
                    Assert.That(top.Count, Is.EqualTo(4));
                    foreach (Vec3 p in top) Assert.That(p.Y, Is.EqualTo(s.StartY).Within(1e-9), "köşe düz");
                    Assert.That(Area(shaft.Solids[i]), Is.EqualTo(width * width).Within(1e-6), "köşe rampa genişliğinde kare");
                }

                if (i == 0) continue;

                // Ardışık iki dilimin üst yüzleri bir kenarı paylaşır (iki ortak köşe).
                int shared = 0;
                foreach (Vec3 p in TopCorners(shaft.Solids[i - 1]))
                {
                    foreach (Vec3 q in top)
                    {
                        if (Vec3.Dot(p - q, p - q) < 1e-10) shared++;
                    }
                }

                Assert.That(shared, Is.GreaterThanOrEqualTo(2), $"dilim {i - 1} → {i} kopuk");
            }

            Assert.That(corners, Is.GreaterThan(10));
        }

        [Test]
        public void Doors_AreOnArmLandings_InTheMiddleOfTheSides()
        {
            Shaft shaft = CreateShaft(true);
            var footprint = new RoomFootprint();
            foreach (PrismRoom room in shaft.Rooms)
            {
                footprint.Compute(room);
                for (int e = 0; e < 4; e++)
                {
                    if (room.GetEdge(e) != EdgeState.Door) continue;

                    room.GetOpeningHeights(e, out double sill, out _);
                    int path = shaft.Spec.PathEdgeOfRoomEdge(e);
                    int index = -1;
                    for (int i = 0; i < shaft.Segments.Count; i++)
                    {
                        if (shaft.Segments[i].IsLanding && shaft.Segments[i].Edge == path && shaft.Segments[i].StartY == sill) index = i;
                    }

                    Assert.That(index, Is.GreaterThanOrEqualTo(0), $"kenar {e}, {sill} m: kolda sahanlık yok");

                    // Kapı kolun ortasında; kol kapıdan geniş.
                    shaft.GetSegmentLine(index, 0.0, out Vec3 a, out Vec3 b);
                    footprint.GetOpening(e, PrismRoom.DoorWidthMeters, out Vec3 left, out Vec3 right, out _, out _);
                    Vec3 door = (left + right) * 0.5;
                    Vec3 arm = (a + b) * 0.5;
                    Assert.That(Math.Sqrt(Sq(door.X - arm.X) + Sq(door.Z - arm.Z)), Is.LessThan(1e-6));
                    Assert.That(Math.Sqrt(Sq(b.X - a.X) + Sq(b.Z - a.Z)), Is.GreaterThan(PrismRoom.DoorWidthMeters + 1.0));
                }
            }
        }

        [Test]
        public void Sites_WithRectangleShafts_OnlyOpenDoorsOnTheFourSides()
        {
            int rectangles = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(3))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, WorldSettings.Default, coord);
                if (site.Shape.Form != ShaftForm.Rectangle) continue;

                rectangles++;
                Assert.That(site.Shaft.Spec.PathEdgeCount, Is.EqualTo(8));
                foreach (ChamberChain chain in site.Chambers) Assert.That(chain.Direction8 % 2, Is.Zero, $"{site}");
                foreach (StairwellChain chain in site.Stairwells) Assert.That(chain.Direction8 % 2, Is.Zero, $"{site}");
                foreach (PrismRoom room in site.Shaft.Rooms) Assert.That(room.SideCount, Is.EqualTo(4));
            }

            Assert.That(rectangles, Is.GreaterThan(10));
        }

        private static List<Vec3> TopCorners(ConvexSolid solid)
        {
            var result = new List<Vec3>();
            foreach (ConvexFace face in solid.Faces)
            {
                if (face.Normal.Y <= 0.5) continue;
                for (int k = 0; k < face.Count; k++)
                {
                    Vec3 p = face.Corner(k);
                    if (!result.Exists(q => Vec3.Dot(p - q, p - q) < 1e-12)) result.Add(p);
                }
            }

            return result;
        }

        private static double Area(ConvexSolid solid)
        {
            double area = 0.0;
            foreach (ConvexFace face in solid.Faces)
            {
                if (face.Normal.Y <= 0.5) continue;
                for (int k = 1; k + 1 < face.Count; k++)
                {
                    Vec3 cross = Vec3.Cross(face.Corner(k) - face.Corner(0), face.Corner(k + 1) - face.Corner(0));
                    area += Math.Sqrt(Vec3.Dot(cross, cross)) / 2.0;
                }
            }

            return area;
        }

        private static double Sq(double v) => v * v;
    }
}
