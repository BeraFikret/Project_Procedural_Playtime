using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class SiteShaftTests
    {
        private const int Range = 30;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [Test]
        public void RootShaft_IsFixed_AndAsDeepAsTheSetting()
        {
            foreach (int seed in SiteTestKit.Seeds)
            {
                ShaftShape root = SiteShafts.ShapeOf(seed, Settings, SiteCoord.Root);
                int floor = -Settings.RootShaftDepthMeters * 16;
                Assert.That((root.Form, root.Size, root.Radius, root.Sides), Is.EqualTo((ShaftForm.Polygon, ShaftSize.Giant, 2048, 64)));
                Assert.That((root.Id, root.FloorY, root.TopY, root.HasCeiling), Is.EqualTo((TestComplex.RootShaftId, floor, 56, false)));
                Assert.That(root.DepthMeters, Is.EqualTo((double)Settings.RootShaftDepthMeters));
                Assert.That(TestComplex.RootShaftSpec.FloorY, Is.EqualTo(floor));
            }
        }

        [Test]
        public void FormsSizes_Depths_AndCaps_HaveTheAgreedDistribution()
        {
            int giant = 0, rectangles = 0, squares = 0;
            int capped = 0, total = 0, fullDepth = 0;
            var depthByTier = new Dictionary<int, (double Sum, int Count)>();
            foreach (SiteCoord c in SiteTestKit.Square(Range))
            {
                if (c.IsRoot) continue;

                ShaftShape s = SiteShafts.ShapeOf(SiteTestKit.Seed, Settings, c);
                total++;
                if (s.Size == ShaftSize.Giant) giant++;
                Assert.That(s.Size, Is.Not.EqualTo(ShaftSize.Human), "site merkezinde insan ölçekli şaft yok");
                double small = (s.Size == ShaftSize.Giant ? 128.0 : 32.0) * 16;
                if (s.Form == ShaftForm.Rectangle)
                {
                    rectangles++;
                    if (s.HalfWidth == s.HalfDepth) squares++;
                    Assert.That((double)s.HalfWidth * 2, Is.InRange(small, small * 2), "kenar ölçek aralığında");
                    Assert.That((double)s.HalfDepth * 2, Is.InRange(small, small * 2), "kenar ölçek aralığında");
                }
                else
                {
                    Assert.That((double)s.Radius * 2, Is.InRange(small, small * 2), "çap ölçek aralığında");
                }

                Assert.That(s.DepthMeters, Is.InRange((double)Settings.MinShaftDepthMeters, Settings.MaxWorldDepthMeters));
                Assert.That(s.FloorY, Is.GreaterThanOrEqualTo(-Settings.MaxWorldDepthMeters * 16), "harita MaxWorldDepth'ten derin değil");
                Assert.That(s.FloorY % 16, Is.Zero, "tam metre");
                Assert.That(s.TopY - s.FloorY, Is.LessThanOrEqualTo(PrismRoom.MaxShaftHeight));
                if (s.HasCeiling)
                {
                    capped++;
                    Assert.That(s.TopY, Is.LessThanOrEqualTo(-14 * 16).And.GreaterThanOrEqualTo(-28 * 16));
                    Assert.That(s.TopY % 56, Is.Zero, "kapak 3.5 m adımlı");
                }
                else
                {
                    Assert.That(s.TopY, Is.EqualTo(56), "üstü açık şaft yüzeye çıkar");
                }

                if (s.FloorY == -Settings.MaxWorldDepthMeters * 16) fullDepth++;
                int band = Math.Min(c.Tier / 5, 6);
                depthByTier.TryGetValue(band, out (double Sum, int Count) acc);
                depthByTier[band] = (acc.Sum + s.DepthMeters, acc.Count + 1);
            }

            TestContext.WriteLine($"dev {giant}/{total}, dikdörtgen {rectangles} (kare {squares}); kapaklı {capped}/{total}; dibe inen {fullDepth}");
            foreach (KeyValuePair<int, (double Sum, int Count)> pair in depthByTier)
            {
                TestContext.WriteLine($"tier {pair.Key * 5}-{pair.Key * 5 + 4}: ortalama derinlik {pair.Value.Sum / pair.Value.Count:F0} m ({pair.Value.Count} şaft)");
            }

            Assert.That(giant / (double)total, Is.InRange(0.45, 0.55), "dev ve orta yarı yarıya");
            Assert.That(rectangles / (double)total, Is.InRange(0.45, 0.55), "yaklaşık yarısı kare/dikdörtgen");
            Assert.That(squares / (double)rectangles, Is.InRange(0.4, 0.6), "dikdörtgenlerin yarısı tam kare");
            Assert.That(capped / (double)total, Is.InRange(0.45, 0.55));
            Assert.That(fullDepth, Is.GreaterThan(0), "derin katmanlarda dibe inen şaftlar var");

            // Derinlik katmanı arttıkça ortalama derinlik artar.
            double Mean(int band) => depthByTier[band].Sum / depthByTier[band].Count;
            Assert.That(Mean(0), Is.LessThan(Mean(2)));
            Assert.That(Mean(2), Is.LessThan(Mean(5)));
            Assert.That(Mean(5) - Mean(0), Is.GreaterThan(40.0));
        }

        [Test]
        public void ShallowTiers_NeverReachTheBottom()
        {
            foreach (SiteCoord c in SiteTestKit.Square(2))
            {
                if (c.Tier < 3) Assert.That(ZoneParams.For(c.Tier).FullDepthPercent, Is.Zero);
            }

            Assert.That(ZoneParams.For(10).FullDepthPercent, Is.GreaterThan(0));
            Assert.That(ZoneParams.For(1).DeepPercent, Is.LessThan(ZoneParams.For(6).DeepPercent));
        }

        [TestCase(ShaftSize.Medium, 256, 16)]
        [TestCase(ShaftSize.Medium, 512, 16)]
        [TestCase(ShaftSize.Giant, 1024, 32)]
        [TestCase(ShaftSize.Giant, 1536, 48)]
        [TestCase(ShaftSize.Giant, 2048, 64)]
        public void Polygon_HasShortEdges_AndAxisAlignedDoorEdges(ShaftSize size, int radius, int sides)
        {
            ShaftShape shape = ShaftShape.Polygon(1UL, size, radius, sides, -1920, 56, false);
            double edge = 2.0 * shape.Radius / 16.0 * Math.Sin(Math.PI / sides);
            TestContext.WriteLine($"Ø{radius / 8}: {sides} kenar, kenar {edge:F2} m");
            Assert.That(edge, Is.LessThanOrEqualTo(13.0));
            Assert.That(StructureUnits.PolygonEdge(shape.Radius, sides) / 16.0, Is.LessThanOrEqualTo(edge));

            var footprint = new RoomFootprint();
            footprint.Compute(shape.BareRoom(123.25, -77.5));
            for (int d = 0; d < 8; d++)
            {
                double angle = d * Math.PI / 4.0;
                Vec3 normal = footprint.Normals[shape.DoorEdge(d)];
                Assert.That(normal.X, Is.EqualTo(Math.Cos(angle)).Within(1e-9), $"yön {d}");
                Assert.That(normal.Z, Is.EqualTo(Math.Sin(angle)).Within(1e-9), $"yön {d}");
            }

            // Dış yüz uzaklığı tamsayıyla aşağı yuvarlanmış: gerçeğinden en çok 1/8 m kısa.
            double apothem = shape.Radius / 16.0 * Math.Cos(Math.PI / sides) + 1.0;
            Assert.That(shape.OuterApothem / 16.0, Is.LessThanOrEqualTo(apothem).And.GreaterThan(apothem - 0.125));
        }

        [Test]
        public void Rectangle_DoorsFaceTheFourSides_AndApothemFollowsTheSide()
        {
            ShaftShape shape = ShaftShape.Rectangle(1UL, ShaftSize.Medium, 400, 272, -1920, 56, false);
            var footprint = new RoomFootprint();
            footprint.Compute(shape.BareRoom(123.25, -77.5));
            for (int d = 0; d < 8; d++)
            {
                Assert.That(shape.HasDirection(d), Is.EqualTo(d % 2 == 0), $"yön {d}");
                if (d % 2 == 1)
                {
                    Assert.That(shape.DoorEdge(d), Is.EqualTo(-1));
                    continue;
                }

                double angle = d * Math.PI / 4.0;
                Vec3 normal = footprint.Normals[shape.DoorEdge(d)];
                Assert.That(normal.X, Is.EqualTo(Math.Cos(angle)).Within(1e-9), $"yön {d}");
                Assert.That(normal.Z, Is.EqualTo(Math.Sin(angle)).Within(1e-9), $"yön {d}");
                Vec3 middle = footprint.OuterMiddle(shape.DoorEdge(d));
                double reach = Math.Abs(d % 4 == 0 ? middle.X - 123.25 : middle.Z + 77.5);
                Assert.That(reach * 16, Is.EqualTo(shape.OuterApothemToward(d)).Within(0.5), $"yön {d}: dış yüz");
            }
        }
    }
}
