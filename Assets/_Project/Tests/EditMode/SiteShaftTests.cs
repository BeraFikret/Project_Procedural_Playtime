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
                Assert.That(root.Variant, Is.EqualTo(ShaftVariant.Spiral256));
                Assert.That((root.Id, root.FloorY, root.TopY, root.HasCeiling), Is.EqualTo((TestComplex.RootShaftId, floor, 56, false)));
                Assert.That(root.DepthMeters, Is.EqualTo((double)Settings.RootShaftDepthMeters));
                Assert.That(TestComplex.RootShaftSpec.FloorY, Is.EqualTo(floor));
            }
        }

        [Test]
        public void Variants_Depths_AndCaps_HaveTheAgreedDistribution()
        {
            var variants = new int[3];
            int capped = 0, total = 0, fullDepth = 0;
            var depthByTier = new Dictionary<int, (double Sum, int Count)>();
            foreach (SiteCoord c in SiteTestKit.Square(Range))
            {
                if (c.IsRoot) continue;

                ShaftShape s = SiteShafts.ShapeOf(SiteTestKit.Seed, Settings, c);
                total++;
                variants[(int)s.Variant]++;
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

            TestContext.WriteLine($"Ø64 {variants[0]}, Ø128 {variants[1]}, Ø256 {variants[2]}; kapaklı {capped}/{total}; dibe inen {fullDepth}");
            foreach (KeyValuePair<int, (double Sum, int Count)> pair in depthByTier)
            {
                TestContext.WriteLine($"tier {pair.Key * 5}-{pair.Key * 5 + 4}: ortalama derinlik {pair.Value.Sum / pair.Value.Count:F0} m ({pair.Value.Count} şaft)");
            }

            Assert.That(variants[0] / (double)total, Is.InRange(0.25, 0.35));
            Assert.That(variants[1] / (double)total, Is.InRange(0.35, 0.45));
            Assert.That(variants[2] / (double)total, Is.InRange(0.25, 0.35));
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

        [TestCase(ShaftVariant.Spiral64, 64.0, 16)]
        [TestCase(ShaftVariant.Spiral128, 128.0, 32)]
        [TestCase(ShaftVariant.Spiral256, 256.0, 64)]
        public void Variant_HasShortEdges_AndAxisAlignedDoorEdges(ShaftVariant variant, double diameter, int sides)
        {
            var shape = new ShaftShape(1UL, variant, -1920, 56, false);
            Assert.That(shape.Radius / 16.0 * 2.0, Is.EqualTo(diameter));
            Assert.That(shape.Sides, Is.EqualTo(sides));
            double edge = 2.0 * shape.Radius / 16.0 * Math.Sin(Math.PI / sides);
            TestContext.WriteLine($"{variant}: {sides} kenar, kenar {edge:F2} m");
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
    }
}
