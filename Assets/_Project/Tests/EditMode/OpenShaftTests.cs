using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Ucu açık taşıyıcı ayak (DESIGN.md bölüm 19): taban ve kapak yok, rampa en alt kapıda biter ve iki ucu korkulukla
    /// kapanır; en üst ve en alt sahanlıktan bakınca görüş menzilinde taban ya da kapak yok (ışınla). Asılı küpler:
    /// rampaya, catwalk'lara ve birbirlerine uzak, köprü ve hub'ı kapatmıyor, ayak başına ortalama en az 4; catwalk'lar hâlâ
    /// ulaşılabilir; sonuç üretim sırasından bağımsız.
    /// </summary>
    public class OpenShaftTests
    {
        private const double ViewMeters = 512.0;
        private static readonly int[] LegSeeds = { 5, 12345, -7, 99, 2024 };

        [Test]
        public void OpenLeg_RampEndsAtLowestDoor_BothEndsRailed_NoFloorOrCapInView()
        {
            FacilitySupportOpening open = FacilitySupportOpening.Default;
            foreach (FacilitySupportSize size in FacilitySupportRule.Default.Sizes)
            {
                foreach (int below in FacilitySupportRule.Default.BelowSteps)
                {
                    for (int above = 1; above <= 4; above += 3)
                    {
                        FacilitySupportLayout layout = Open(size, above, below, 5, open);
                        Shaft shaft = BuildShaft(layout, out _, out _);
                        ShaftSpec spec = shaft.Spec;
                        string label = layout.ToString();
                        Assert.That(spec.HasFloor, Is.False, label);
                        Assert.That(spec.HasCeiling, Is.False, label);
                        foreach (PrismRoom room in shaft.Rooms)
                        {
                            Assert.That(room.HasFloor || room.HasCeiling, Is.False, $"{label}: bölümde taban ya da kapak");
                        }

                        // Rampa en üst kapının sahanlığında başlar, en alt kapının sahanlığında biter.
                        RampSegment first = shaft.Segments[0], last = shaft.Segments[shaft.Segments.Count - 1];
                        int top = spec.TopLandingY, lowest = spec.TopLandingY - layout.DoorY(0) + layout.LowestDoorY;
                        Assert.That(first.IsLanding && Math.Abs(first.StartY * 16 - top) < 1e-6, $"{label}: üst sahanlık");
                        Assert.That(last.IsLanding && Math.Abs(last.EndY * 16 - lowest) < 1e-6, $"{label}: rampa en alt kapıda bitmiyor");
                        Assert.That((top - spec.TopY) / -16.0, Is.EqualTo(open.TopExtensionMeters), label);
                        Assert.That((lowest - spec.FloorY) / 16.0, Is.EqualTo(open.BottomExtensionMeters), label);

                        // İki uç korkuluklu: baştaki uç korkuluğu ve sondaki alt uç korkuluğu, rampanın uçlarında.
                        double width = spec.RampWidth / 16.0;
                        shaft.GetSegmentLine(0, width * 0.5, out Vec3 start, out _);
                        shaft.GetSegmentLine(shaft.Segments.Count - 1, width * 0.5, out _, out Vec3 end);
                        AssertRailAt(shaft.Solids[shaft.Solids.Count - 2], start, first.StartY, $"{label}: üst uç korkuluğu");
                        AssertRailAt(shaft.Solids[shaft.Solids.Count - 1], end, last.EndY, $"{label}: alt uç korkuluğu");
                    }
                }
            }
        }

        [Test]
        public void FromTopAndBottomLanding_NoFloorOrCapWithinView_Raycast()
        {
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            int rays = 0;
            foreach (FacilitySupportSize size in FacilitySupportRule.Default.Sizes)
            {
                FacilitySupportLayout layout = Open(size, 4, 18, 5, FacilitySupportOpening.Default);
                Shaft shaft = BuildShaft(layout, out _, out _);
                var rooms = new List<PrismRoom>(shaft.Rooms);
                var center = new Vec3(shaft.Room.CenterXMeters, 0, shaft.Room.CenterZMeters);
                double inside = shaft.Spec.Radius / 16.0 * 0.9;
                for (int end = 0; end < 2; end++)
                {
                    int index = end == 0 ? 0 : shaft.Segments.Count - 1;
                    shaft.GetSegmentLine(index, shaft.Spec.RampWidth / 32.0, out Vec3 a, out Vec3 b);
                    double y = (end == 0 ? shaft.Segments[index].StartY : shaft.Segments[index].EndY) + 1.7;
                    var eye = new Vec3((a.X + b.X) * 0.5, y, (a.Z + b.Z) * 0.5);
                    var region = new Aabb(eye - new Vec3(ViewMeters, ViewMeters, ViewMeters), eye + new Vec3(ViewMeters, ViewMeters, ViewMeters));
                    builder.Build(rooms, region, geometry);
                    var triangles = new List<(Vec3, Vec3, Vec3)>();
                    Collect(geometry.Walls, triangles);
                    Collect(geometry.Plates, triangles);

                    // Yukarı (üst sahanlık) ya da aşağı (alt sahanlık) bakan yarım küre, 10°'lik adımlarla.
                    double sign = end == 0 ? 1.0 : -1.0;
                    for (int tilt = 0; tilt <= 80; tilt += 10)
                    {
                        for (int yaw = 0; yaw < 360; yaw += 15)
                        {
                            double t = tilt * Math.PI / 180.0, w = yaw * Math.PI / 180.0;
                            var dir = new Vec3(Math.Sin(t) * Math.Cos(w), sign * Math.Cos(t), Math.Sin(t) * Math.Sin(w));
                            rays++;
                            foreach ((Vec3 p, Vec3 q, Vec3 r) in triangles)
                            {
                                Vec3 n = Cross(q - p, r - p);
                                double len = Math.Sqrt(Vec3.Dot(n, n));
                                if (len < 1e-9 || Math.Abs(n.Y / len) < 0.5) continue; // yalnızca yatay yüzler (taban, kapak)

                                // Duvarın içindeki kapı eşiği ve lentosu sayılmaz: taban ve kapak borunun içini kaplar.
                                Vec3 c = (p + q + r) * (1.0 / 3.0);
                                if (Math.Sqrt(Sq(c.X - center.X) + Sq(c.Z - center.Z)) > inside) continue;

                                double hit = Ray(eye, dir, p, q, r);
                                Assert.That(hit < 0 || hit > ViewMeters, $"{layout}: {(end == 0 ? "üst" : "alt")} sahanlıktan {hit:F0} m'de yatay yüz (taban ya da kapak)");
                            }
                        }
                    }
                }
            }

            TestContext.WriteLine($"{rays} ışın, görüş {ViewMeters} m içinde taban ya da kapak yok");
        }

        [Test]
        public void HangingCubes_ClearOfRampCatwalksAndEachOther_BridgesAndHubsIntact_AtLeastFourPerLeg()
        {
            HangingRule rule = HangingRule.Default;
            int legs = 0, cubes = 0, bands = 0, nearest = int.MaxValue, full = 0, fullCubes = 0, sparse = 0, sparseCubes = 0;
            double rangeMeters = 0, closestRamp = double.MaxValue, closestWalk = double.MaxValue, closestCube = double.MaxValue;
            foreach (FacilitySupportSize size in FacilitySupportRule.Default.Sizes)
            {
                foreach (int below in FacilitySupportRule.Default.BelowSteps)
                {
                    foreach (int seed in LegSeeds)
                    {
                        FacilitySupportLayout layout = Open(size, 1 + Math.Abs(seed) % 4, below, seed, FacilitySupportOpening.Default);
                        Shaft shaft = BuildShaft(layout, out ShaftInterior interior, out _);
                        ShaftSpec spec = shaft.Spec;
                        string label = $"{layout} seed {seed}";
                        legs++;
                        IReadOnlyList<HangingSite> sites = interior.HangingSites;
                        cubes += sites.Count;
                        int topDoor = spec.TopLandingY, lowestDoor = topDoor - layout.DoorY(0) + layout.LowestDoorY;
                        rangeMeters += (topDoor - lowestDoor) / 16.0 + rule.AboveMeters + rule.BelowMeters;

                        double inner = spec.Radius / 16.0 * Math.Cos(Math.PI / spec.Sides) - spec.RampWidth / 16.0;
                        for (int i = 0; i < sites.Count; i++)
                        {
                            HangingSite s = sites[i];
                            Assert.That(s.Y, Is.GreaterThanOrEqualTo(lowestDoor - rule.BelowMeters * 16), $"{label}: {s} çok aşağıda");
                            Assert.That(s.Top, Is.LessThanOrEqualTo(topDoor + rule.AboveMeters * 16), $"{label}: {s} çok yukarıda");
                            Assert.That(s.Variant, Is.InRange(0, 2));
                            Assert.That(s.Turns, Is.InRange(0, 3));
                            Assert.That(s.Size % rule.GridUnits, Is.Zero);
                            double baseSize = spec.Radius * 2 / 16.0 * rule.SizePerMille / 1000.0;
                            Assert.That(s.Size / 16.0, Is.InRange(baseSize * 0.8 - 0.25, baseSize * 1.2), $"{label}: {s} ölçü");

                            // Rampanın iç kenarına (iç çember) en az 4 m.
                            double corner = Math.Sqrt(Sq(Math.Abs(s.X) + s.Half) + Sq(Math.Abs(s.Z) + s.Half)) / 16.0;
                            closestRamp = Math.Min(closestRamp, inner - corner);
                            Assert.That(inner - corner, Is.GreaterThanOrEqualTo(rule.RampClearanceMeters - 0.01), $"{label}: {s} rampaya yakın");
                            for (int j = i + 1; j < sites.Count; j++)
                            {
                                double gap = Math.Sqrt(HangingPlanner.GapSquared(s, sites[j])) / 16.0;
                                closestCube = Math.Min(closestCube, gap);
                                Assert.That(gap, Is.GreaterThanOrEqualTo(rule.SpacingMeters), $"{label}: {s} ile {sites[j]} yakın");
                            }

                            Assert.That(interior.HangingSolids[i].IsDetail, Is.False, "küp uzak halkada da çizilmeli");
                            Assert.That(interior.HangingSolids[i].Role, Is.EqualTo(SolidRole.Both), "küpün collider'ı olmalı");
                        }

                        // Her bant: bağlantı köprüsü ve hub yerinde, her yürünen parça ulaşılabilir, küplere en az 3 m.
                        for (int b = 0; b < interior.BandCount; b++)
                        {
                            InteriorBandSpec bandSpec = interior.GetBandSpec(b);
                            bool isFull = bandSpec.HasConnector && bandSpec.GetLevel() >= rule.FullLevel;
                            if (isFull) full++;
                            else sparse++;
                            if (!bandSpec.HasContent) continue;

                            InteriorBand band = interior.PlanBand(b);
                            bands++;
                            if (bandSpec.HasConnector)
                            {
                                Assert.That(band.Connector, Is.GreaterThanOrEqualTo(0), $"{label} bant {b}: bağlantı köprüsü yok");
                                Assert.That(band.Pieces.Count, Is.GreaterThanOrEqualTo(2), $"{label} bant {b}: hub yok");
                                int walkable = 0;
                                foreach (InteriorPiece p in band.Pieces) if (p.IsWalkable) walkable++;
                                Assert.That(InteriorProbe.CountReachable(band.Pieces, band.Openings, band.Connector), Is.EqualTo(walkable),
                                    $"{label} bant {b}: ada var");
                            }

                            foreach (InteriorPiece piece in band.Pieces)
                            {
                                foreach (HangingSite s in sites)
                                {
                                    double d = Distance(bandSpec, piece, s, spec.RampWidth);
                                    closestWalk = Math.Min(closestWalk, d);
                                    Assert.That(d, Is.GreaterThanOrEqualTo(rule.CatwalkClearanceMeters - 0.01), $"{label} bant {b}: {piece} küpe ({s}) yakın");
                                }
                            }
                        }

                        foreach (HangingSite s in sites)
                        {
                            int band = (topDoor - (s.Y + s.Top) / 2) / interior.BandHeight;
                            bool inFull = band >= 0 && band < interior.BandCount && interior.GetBandSpec(band).HasConnector &&
                                          interior.GetBandSpec(band).GetLevel() >= rule.FullLevel;
                            if (inFull) fullCubes++;
                            else sparseCubes++;
                        }

                        nearest = Math.Min(nearest, sites.Count);
                    }
                }
            }

            double perLeg = cubes / (double)legs;
            TestContext.WriteLine($"{legs} ayak, {cubes} küp (ayak başına {perLeg:F1}, en az {nearest}; ortalama {rangeMeters / Math.Max(1, cubes):F0} m'de bir), " +
                                  $"{bands} dolu bant; rampaya en yakın {closestRamp:F2} m, catwalk'a {closestWalk:F2} m, iki küp arası {closestCube:F2} m; " +
                                  $"dolu bantta {fullCubes} küp / {full} bant, seyrek ya da boşta {sparseCubes} / {sparse}");
            Assert.That(perLeg, Is.GreaterThanOrEqualTo(4.0), "ayak başına küp");
        }

        [Test]
        public void HangingCubes_AreAPureFunctionOfTheSeed_AndBandsIgnoreGenerationOrder()
        {
            FacilitySupportLayout layout = Open(FacilitySupportRule.Default.Sizes[0], 3, 14, 77, FacilitySupportOpening.Default);
            BuildShaft(layout, out ShaftInterior a, out _);
            var other = new FacilitySupportShape(layout, HangingRule.Default);
            ShaftInterior b = other.InteriorOf(1, new GrowthFrame(0, 0, 0), 0, 0, 0, 0);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That(Describe(b.HangingSites), Is.EqualTo(Describe(a.HangingSites)));

            // Ters sırayla planlanan bantlar ileri sırayla planlananlarla aynı.
            var forward = new List<string>();
            var backward = new List<string>();
            for (int i = 0; i < a.BandCount; i++) forward.Add(Describe(a.PlanBand(i)));
            for (int i = b.BandCount - 1; i >= 0; i--) backward.Insert(0, Describe(b.PlanBand(i)));
            Assert.That(backward, Is.EqualTo(forward));

            // Başka seed başka küpler.
            FacilitySupportLayout changed = Open(FacilitySupportRule.Default.Sizes[0], 3, 14, 78, FacilitySupportOpening.Default);
            BuildShaft(changed, out ShaftInterior c, out _);
            Assert.That(Describe(c.HangingSites), Is.Not.EqualTo(Describe(a.HangingSites)));
            TestContext.WriteLine($"{layout}: {a.HangingSites.Count} küp: {Describe(a.HangingSites)}");
        }

        [Test]
        public void OpenLayout_WritesAndParses_AndClosedTextStaysClosed()
        {
            FacilitySupportLayout open = Open(FacilitySupportRule.Default.Sizes[1], 2, 10, 9, FacilitySupportOpening.Default);
            string text = open.Write();
            Assert.That(text, Is.EqualTo("u=128,32,24,2,10,9,600,1200"));
            FacilitySupportLayout parsed = FacilitySupportLayout.Parse(text);
            Assert.That(parsed.IsOpen && parsed.TopY == open.TopY && parsed.FloorY == open.FloorY);
            Assert.That(parsed.Box.MinY, Is.EqualTo(open.LowestDoorY - 1200 * 16), "kutu bütün sütun");
            Assert.That(parsed.Box.MaxY, Is.EqualTo(600 * 16 + open.DoorY(0)));

            var closed = FacilitySupportLayout.Parse("u=128,32,24,2,10,9");
            Assert.That(closed.IsOpen, Is.False);
            Assert.That(closed.Write(), Is.EqualTo("u=128,32,24,2,10,9"));
            Assert.That(FacilityCatalog.Default.Support.Open.IsOpen, "başlangıç verisi ucu açık ayak");
        }

        private static FacilitySupportLayout Open(FacilitySupportSize size, int above, int below, int seed, FacilitySupportOpening open) =>
            new FacilitySupportLayout(size.DiameterMeters, size.Sides, size.IntervalMeters, above, below, seed, open.TopExtensionMeters,
                open.BottomExtensionMeters);

        private static Shaft BuildShaft(FacilitySupportLayout layout, out ShaftInterior interior, out FacilitySupportShape shape)
        {
            shape = new FacilitySupportShape(layout, HangingRule.Default);
            var frame = new GrowthFrame(0, 0, 0);
            interior = shape.InteriorOf(1, frame, 0, 0, 0, 0);
            return shape.ShaftOf(1, frame, 0, 0, 0, 0);
        }

        private static void AssertRailAt(ConvexSolid rail, Vec3 point, double y, string label)
        {
            Aabb box = rail.Bounds;
            Assert.That(rail.IsWalkable, Is.False, label);
            double dx = Math.Max(0, Math.Max(box.Min.X - point.X, point.X - box.Max.X));
            double dz = Math.Max(0, Math.Max(box.Min.Z - point.Z, point.Z - box.Max.Z));
            Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.LessThan(2.1), $"{label}: rampanın ucunda değil");
            Assert.That(box.Min.Y, Is.EqualTo(y).Within(0.01), label);
            Assert.That(box.Max.Y - box.Min.Y, Is.GreaterThanOrEqualTo(1.09), label);
        }

        // Parça (bant çerçevesi, dikdörtgen prizma) ile küp (dünya, eksenlere hizalı) arası en kısa uzaklık (metre).
        private static double Distance(in InteriorBandSpec band, in InteriorPiece piece, in HangingSite s, int rampWidth)
        {
            var quad = new double[4, 2];
            for (int k = 0; k < 4; k++)
            {
                double wx = (s.X + (k == 1 || k == 2 ? s.Half : -s.Half)) / 16.0;
                double wz = (s.Z + (k >= 2 ? s.Half : -s.Half)) / 16.0;
                quad[k, 0] = (wx * band.AxisX + wz * band.AxisZ) * 16.0;
                quad[k, 1] = (-wx * band.AxisZ + wz * band.AxisX) * 16.0;
            }

            double flat = QuadToRect(quad, piece.X0, piece.X1, piece.Z0, piece.Z1);
            double dy = Math.Max(0, Math.Max(s.Y - piece.Top, piece.Underside - s.Top));
            return Math.Sqrt(flat * flat + dy * dy) / 16.0;
        }

        // Dışbükey dörtgenle eksenlere hizalı dikdörtgen arası 2B uzaklık (kesişiyorsa 0).
        private static double QuadToRect(double[,] q, double x0, double x1, double z0, double z1)
        {
            var rect = new[,] { { x0, z0 }, { x1, z0 }, { x1, z1 }, { x0, z1 } };
            if (Overlap(q, rect)) return 0.0;

            double best = double.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    best = Math.Min(best, PointSegment(q[i, 0], q[i, 1], rect[j, 0], rect[j, 1], rect[(j + 1) % 4, 0], rect[(j + 1) % 4, 1]));
                    best = Math.Min(best, PointSegment(rect[i, 0], rect[i, 1], q[j, 0], q[j, 1], q[(j + 1) % 4, 0], q[(j + 1) % 4, 1]));
                }
            }

            return best;
        }

        // Ayırma ekseni: iki dışbükey dörtgenin kenar normalleri.
        private static bool Overlap(double[,] a, double[,] b)
        {
            foreach (double[,] poly in new[] { a, b })
            {
                for (int i = 0; i < 4; i++)
                {
                    double nx = -(poly[(i + 1) % 4, 1] - poly[i, 1]), nz = poly[(i + 1) % 4, 0] - poly[i, 0];
                    Project(a, nx, nz, out double amin, out double amax);
                    Project(b, nx, nz, out double bmin, out double bmax);
                    if (amax <= bmin || bmax <= amin) return false;
                }
            }

            return true;
        }

        private static void Project(double[,] p, double nx, double nz, out double min, out double max)
        {
            min = double.MaxValue;
            max = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                double v = p[i, 0] * nx + p[i, 1] * nz;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
        }

        private static double PointSegment(double px, double pz, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az;
            double t = Math.Max(0, Math.Min(1, ((px - ax) * dx + (pz - az) * dz) / (dx * dx + dz * dz)));
            return Math.Sqrt(Sq(px - ax - t * dx) + Sq(pz - az - t * dz));
        }

        private static void Collect(MeshBuffer buffer, List<(Vec3, Vec3, Vec3)> output)
        {
            for (int i = 0; i + 2 < buffer.IndexCount; i += 3)
            {
                output.Add((V(buffer.Vertices[buffer.Indices[i]]), V(buffer.Vertices[buffer.Indices[i + 1]]), V(buffer.Vertices[buffer.Indices[i + 2]])));
            }
        }

        private static Vec3 V(in MeshVertex v) => new Vec3(v.X, v.Y, v.Z);

        private static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        // Möller-Trumbore; isabet yoksa -1.
        private static double Ray(Vec3 o, Vec3 d, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 e1 = b - a, e2 = c - a, p = Cross(d, e2);
            double det = Vec3.Dot(e1, p);
            if (Math.Abs(det) < 1e-12) return -1;

            double inv = 1.0 / det;
            Vec3 t = o - a;
            double u = Vec3.Dot(t, p) * inv;
            if (u < 0 || u > 1) return -1;

            Vec3 q = Cross(t, e1);
            double v = Vec3.Dot(d, q) * inv;
            if (v < 0 || u + v > 1) return -1;

            double dist = Vec3.Dot(e2, q) * inv;
            return dist > 1e-6 ? dist : -1;
        }

        private static string Describe(IReadOnlyList<HangingSite> sites) => string.Join("; ", sites);

        private static string Describe(InteriorBand band)
        {
            var parts = new List<string>();
            foreach (InteriorPiece p in band.Pieces) parts.Add(p.ToString());
            return string.Join("|", parts);
        }

        private static double Sq(double v) => v * v;
    }
}
