using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class PolygonClipperTests
    {
        private readonly PolygonClipper clipper = new PolygonClipper();

        [Test]
        public void TiltedTriangles_KeepTheirAreaAndPlane_WhenSplitIntoBoxes()
        {
            for (int i = 0; i < 300; i++)
            {
                var triangle = new[] { Point(i, 0), Point(i, 1), Point(i, 2) };
                Vec3 normal = Vec3.Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]);
                double sum = 0.0;
                for (int box = 0; box < 64; box++)
                {
                    var min = new Vec3((box % 4 - 2) * 4.0, (box / 4 % 4 - 2) * 4.0, (box / 16 - 2) * 4.0);
                    var region = new Aabb(min, min + new Vec3(4.0, 4.0, 4.0));
                    int count = clipper.Clip(triangle, 3, region);
                    for (int k = 0; k < count; k++)
                    {
                        Vec3 p = clipper.Result[k];
                        Assert.That(Vec3.Dot(p - triangle[0], normal), Is.EqualTo(0.0).Within(1e-9), "nokta düzlemden ayrıldı");
                        Assert.That(p.X >= region.Min.X && p.X <= region.Max.X && p.Y >= region.Min.Y && p.Y <= region.Max.Y &&
                                    p.Z >= region.Min.Z && p.Z <= region.Max.Z, "nokta kutunun dışında");
                    }

                    sum += Area(clipper.Result, count);
                }

                Assert.That(sum, Is.EqualTo(Area(triangle, 3)).Within(1e-6), $"üçgen {i}");
            }
        }

        [Test]
        public void FaceOnMinPlane_IsKept_OnMaxPlane_IsDropped()
        {
            var region = new Aabb(default, new Vec3(1.0, 1.0, 1.0));
            foreach (double y in new[] { 0.0, 1.0 })
            {
                var square = new[] { new Vec3(0, y, 0), new Vec3(1, y, 0), new Vec3(1, y, 1), new Vec3(0, y, 1) };
                Assert.That(clipper.Clip(square, 4, region), Is.EqualTo(y == 0.0 ? 4 : 0));
            }
        }

        [Test]
        public void FaceThatOnlyTouchesTheBox_IsDropped()
        {
            var region = new Aabb(default, new Vec3(1.0, 1.0, 1.0));
            var square = new[] { new Vec3(-1, 0.5, 0), new Vec3(0, 0.5, 0), new Vec3(0, 0.5, 1), new Vec3(-1, 0.5, 1) };
            Assert.That(clipper.Clip(square, 4, region), Is.Zero);
        }

        private static Vec3 Point(int i, int corner)
        {
            double Axis(int axis) => WorldHash.ToUnitDouble(WorldHash.Mix64((ulong)(i * 9 + corner * 3 + axis + 1))) * 16.0 - 8.0;
            return new Vec3(Axis(0), Axis(1), Axis(2));
        }

        private static double Area(Vec3[] points, int count)
        {
            Vec3 sum = default;
            for (int i = 2; i < count; i++) sum += Vec3.Cross(points[i - 1] - points[0], points[i] - points[0]);
            return Math.Sqrt(Vec3.Dot(sum, sum)) / 2.0;
        }
    }
}
