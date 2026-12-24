using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Site testlerinin ortak yardımcıları.</summary>
    internal static class SiteTestKit
    {
        public const int Seed = 12345;

        public static readonly int[] Seeds = { 12345, 0, -7, 99 };

        private static readonly SiteStructureSource Shared = new SiteStructureSource();

        /// <summary>Seed 12345'in kök sitesi (paylaşılan kaynaktan).</summary>
        public static Site RootSite => Shared.GetSite(Seed, SiteCoord.Root);

        public static StructureCell RootShaftCell => RootSite.ShaftCell;

        /// <summary>[-radius, radius]² site hücreleri, Z sonra X artan.</summary>
        public static IEnumerable<SiteCoord> Square(int radius)
        {
            for (int z = -radius; z <= radius; z++)
            {
                for (int x = -radius; x <= radius; x++) yield return new SiteCoord(x, z);
            }
        }

        /// <summary>Portalın karşısındaki hücre ve portal.</summary>
        public static CellPortal Partner(SiteStructureSource source, int seed, StructureCell a, int portalIndex, out StructureCell b)
        {
            Assert.That(source.TryGetLinkedCell(seed, a, portalIndex, out b), $"{a}: portal {portalIndex} bağlı hücreyi bulamadı");
            CellPortal portal = a.Portals[portalIndex];
            foreach (CellPortal other in b.Portals)
            {
                if (other.LinkedCellId == a.Id && other.DoorId == portal.DoorId) return other;
            }

            throw new AssertionException($"{b}: {a} hücresine dönen portal yok.");
        }

        /// <summary>Bağlı iki portal hizalı mı: dış yüz ortası, zıt normal, açıklığın iki ucu, eşik ve üst kenar.</summary>
        public static void AssertAligned(StructureCell a, CellPortal pa, StructureCell b, CellPortal pb)
        {
            Assert.That(pb.Kind, Is.EqualTo(pa.Kind));
            Assert.That(pb.OwnsDoor, Is.Not.EqualTo(pa.OwnsDoor), "kapının tek sahibi olur");
            Assert.That((pb.DoorId, pb.DefaultDoorState), Is.EqualTo((pa.DoorId, pa.DefaultDoorState)));

            RoomFootprint fa = a.GetFootprint(pa.RoomIndex), fb = b.GetFootprint(pb.RoomIndex);
            AssertSame(fa.OuterMiddle(pa.Edge), fb.OuterMiddle(pb.Edge), $"{a} / {b}: dış yüz ortası");
            Assert.That(Vec3.Dot(fa.Normals[pa.Edge], fb.Normals[pb.Edge]), Is.EqualTo(-1.0).Within(1e-9), "normaller zıt");

            double width = PrismRoom.OpeningWidth(pa.Kind);
            fa.GetOpening(pa.Edge, width, out _, out _, out Vec3 leftA, out Vec3 rightA);
            fb.GetOpening(pb.Edge, width, out _, out _, out Vec3 leftB, out Vec3 rightB);
            AssertSame(leftA, rightB, "açıklığın ucu");
            AssertSame(rightA, leftB, "açıklığın ucu");

            a.Rooms[pa.RoomIndex].GetOpeningHeights(pa.Edge, out double sillA, out double lintelA);
            b.Rooms[pb.RoomIndex].GetOpeningHeights(pb.Edge, out double sillB, out double lintelB);
            Assert.That((sillA, lintelA), Is.EqualTo((sillB, lintelB)), "eşik ve üst kenar aynı");
        }

        public static void AssertSame(Vec3 a, Vec3 b, string message = null)
        {
            Assert.That(a.X, Is.EqualTo(b.X).Within(1e-3), message);
            Assert.That(a.Z, Is.EqualTo(b.Z).Within(1e-3), message);
        }

        /// <summary>Hücrenin ilk odasının dış çokgeni (kopya).</summary>
        public static Vec3[] OuterPolygon(StructureCell cell)
        {
            RoomFootprint footprint = cell.GetFootprint(0);
            var corners = new Vec3[footprint.Count];
            Array.Copy(footprint.Outer, corners, corners.Length);
            return corners;
        }

        /// <summary>Ayıran eksenlerdeki en büyük boşluk (16 yön): gerçek uzaklığın alt sınırı, çakışmada negatif.</summary>
        public static double Separation(Vec3[] a, Vec3[] b)
        {
            double best = double.NegativeInfinity;
            for (int i = 0; i < 16; i++)
            {
                double angle = Math.PI * i / 16.0;
                var axis = new Vec3(Math.Cos(angle), 0.0, Math.Sin(angle));
                Project(a, axis, out double minA, out double maxA);
                Project(b, axis, out double minB, out double maxB);
                best = Math.Max(best, Math.Max(minA - maxB, minB - maxA));
            }

            // Çokgenlerin kendi kenar normalleri de ayıran eksen olabilir.
            foreach (Vec3[] polygon in new[] { a, b })
            {
                for (int i = 0; i < polygon.Length; i++)
                {
                    Vec3 edge = polygon[(i + 1) % polygon.Length] - polygon[i];
                    double length = Math.Sqrt(Vec3.Dot(edge, edge));
                    var axis = new Vec3(edge.Z / length, 0.0, -edge.X / length);
                    Project(a, axis, out double minA, out double maxA);
                    Project(b, axis, out double minB, out double maxB);
                    best = Math.Max(best, Math.Max(minA - maxB, minB - maxA));
                }
            }

            return best;
        }

        private static void Project(Vec3[] points, Vec3 axis, out double min, out double max)
        {
            min = double.MaxValue;
            max = double.MinValue;
            foreach (Vec3 point in points)
            {
                double d = Vec3.Dot(point, axis);
                min = Math.Min(min, d);
                max = Math.Max(max, d);
            }
        }

        /// <summary>Bütün hücreler arasında bağlı mı (portal ile doğrudan komşu)?</summary>
        public static bool AreLinked(StructureCell a, StructureCell b)
        {
            foreach (CellPortal portal in a.Portals) if (portal.HasLink && portal.LinkedCellId == b.Id) return true;
            return false;
        }
    }
}
