using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Taşıyıcı ayağın kabulü (DESIGN.md bölüm 19): her boyda rampa planı, eğim ve kapılar arası yürüme, kapıların hücre
    /// portallarıyla aynı yerde olması; 10 seed × 500 ve × 2000 açılışta ayak sayısı ve aralığı, galeriler, alanlar,
    /// ayağın hacminde parça olmaması, çarpışmasızlık; belirlenimcilik ve Write/Read.
    /// </summary>
    public class SupportShaftTests
    {
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        [Test]
        public void EverySize_PlansARamp_WithinSlopeAndWalkLimits_AndDoorsMatchPortals()
        {
            FacilitySupportRule rule = FacilitySupportRule.Default;
            double maxCenter = 0, maxInner = 0, maxWalk = 0;
            foreach (FacilitySupportSize size in rule.Sizes)
            {
                foreach (int below in rule.BelowSteps)
                {
                    for (int above = rule.AboveMin; above <= rule.AboveMax; above++)
                    {
                        var layout = new FacilitySupportLayout(size.DiameterMeters, size.Sides, size.IntervalMeters, above, below, 5);
                        var shape = new FacilitySupportShape(layout);
                        for (int turns = 0; turns < 4; turns += 3)
                        {
                            var frame = new GrowthFrame(100.0, 0, -50.0);
                            Shaft shaft = shape.ShaftOf(77, frame, turns, 32, 128, -16);
                            CheckDoors(layout, shape, shaft, frame, turns, 32, 128, -16);
                            Measure(shaft, layout, out double center, out double inner, out double walk);
                            maxCenter = Math.Max(maxCenter, center);
                            maxInner = Math.Max(maxInner, inner);
                            maxWalk = Math.Max(maxWalk, walk);
                            TestContext.WriteLine($"{layout} dönüş {turns}: eğim orta {center:F1}°, iç kenar {inner:F1}°, kapılar arası en uzun yürüme {walk:F0} m");
                        }
                    }
                }
            }

            TestContext.WriteLine($"EN ÇOK: eğim orta {maxCenter:F2}°, iç kenar {maxInner:F2}°, yürüme {maxWalk:F0} m");
            Assert.That(maxCenter, Is.LessThanOrEqualTo(16.0), "rampanın eğimi (orta çizgi)");
            Assert.That(maxWalk, Is.LessThanOrEqualTo(180.0), "ardışık kapılar arası rampa yürüyüşü");
        }

        [Test]
        public void TenSeeds_500Openings_SomeSeedsHaveALeg_NoneMoreThanTwo()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            int withLeg = 0, most = 0;
            var errors = new List<string>();
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, catalog);
                engine.ReportError = e => errors.Add($"seed {seed}: {e}");
                var explorer = new FacilityExplorer(engine);
                explorer.Open(500, false);
                errors.AddRange(explorer.Exceptions.Select(e => $"seed {seed}: {e}"));
                IReadOnlyList<FacilitySupport> legs = engine.Ledger.Facility.Supports;
                TestContext.WriteLine($"seed {seed}: ayak {legs.Count} ({string.Join("; ", legs)})");
                if (legs.Count > 0) withLeg++;
                most = Math.Max(most, legs.Count);
            }

            TestContext.WriteLine($"ayaklı seed {withLeg}/10, en çok {most}");
            Assert.That(errors, Is.Empty, "hata");
            Assert.That(withLeg, Is.GreaterThanOrEqualTo(6), "ayağı olan seed");
            Assert.That(most, Is.LessThanOrEqualTo(2), "bir seed'de en çok iki ayak");
        }

        [Test]
        public void TenSeeds_2000Openings_LegsSpacedGalleriesAndVolumeClean()
        {
            int galleries = 0, opened = 0, areaSum = 0, legsTotal = 0, collisions = 0, inside = 0, locks = 0, decisions = 0;
            int accessUp = 0;
            var errors = new List<string>();
            var counts = new List<int>();
            double minSpacing = double.MaxValue;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, null);
                engine.ReportError = e => errors.Add($"seed {seed}: {e}");
                var explorer = new FacilityExplorer(engine);
                explorer.Open(2000, false);
                errors.AddRange(explorer.Exceptions.Select(e => $"seed {seed}: {e}"));
                Assert.That(explorer.Decisions.Count, Is.EqualTo(2000), $"seed {seed}: kapı bitti");
                FacilityState state = engine.Ledger.Facility;
                FacilityMetrics m = FacilityMetrics.Measure(engine.Ledger, explorer.Decisions);
                collisions += m.Collisions;
                locks += m.Locks;
                decisions += m.Decisions;
                accessUp += m.AccessUpWithoutCheckpoint;
                IReadOnlyList<FacilitySupport> legs = state.Supports;
                counts.Add(legs.Count);
                legsTotal += legs.Count;
                for (int a = 0; a < legs.Count; a++)
                {
                    for (int b = a + 1; b < legs.Count; b++) minSpacing = Math.Min(minSpacing, Math.Sqrt(legs[a].DistanceSquared(legs[b].CenterX, legs[b].CenterZ)) / 16.0);
                }

                foreach (FacilitySupport leg in legs)
                {
                    if (!leg.IsBuilt) continue;

                    opened++;
                    GrowthPiece legPiece = engine.Ledger.Pieces[leg.PieceIndex];
                    var areas = new HashSet<string>();
                    if (state.TryGetSector(leg.Sector, out FacilitySector own)) areas.Add(own.Area.Id);
                    foreach (GrowthPiece piece in engine.Ledger.Pieces)
                    {
                        if (piece == legPiece) continue;

                        foreach (Aabb box in piece.Boxes)
                        {
                            if (WorldLedger.Intersect(box, legPiece.Boxes[0], GrowthEngine.Tolerance)) inside++;
                        }

                        if (leg.DoorIndex(piece.Entry.SocketId) < 0 || !state.TryGetPiece(piece.Index, out FacilityPieceInfo info) ||
                            info.Kind != FacilityPieceKind.Gallery)
                        {
                            continue;
                        }

                        galleries++;
                        if (state.TryGetSector(info.Sector, out FacilitySector sector)) areas.Add(sector.Area.Id);
                    }

                    areaSum += areas.Count;
                    TestContext.WriteLine($"seed {seed}: {leg}: alanlar {string.Join(", ", areas)}");
                }

                TestContext.WriteLine($"seed {seed}: ayak {legs.Count}; {m}");
            }

            double perLeg = opened > 0 ? (double)galleries / opened : 0, areasPerLeg = opened > 0 ? (double)areaSum / opened : 0;
            TestContext.WriteLine($"ayak sayıları {string.Join(", ", counts)}; en yakın iki ayak {minSpacing:F0} m; kurulu ayak {opened}, " +
                $"galeri/ayak {perLeg:F2}, alan/ayak {areasPerLeg:F2}; hacimde parça {inside}; çarpışma {collisions}; kilit %{100.0 * locks / Math.Max(1, decisions):F2}");
            Assert.That(errors, Is.Empty, "hata");
            Assert.That(collisions, Is.Zero, "çarpışma");
            Assert.That(inside, Is.Zero, "ayağın hacminde parça");
            Assert.That(accessUp, Is.Zero, "kontrol noktasız erişim artışı");
            Assert.That(counts, Has.All.InRange(1, 6), "seed başına ayak");
            if (legsTotal > 1) Assert.That(minSpacing, Is.GreaterThanOrEqualTo(700.0), "iki ayak arası");
            Assert.That(perLeg, Is.GreaterThanOrEqualTo(3.0), "açılmış ayak başına galeri");
            Assert.That(areasPerLeg, Is.GreaterThanOrEqualTo(2.0), "ayağın çevresindeki farklı alan");
        }

        [Test]
        public void SameSeedAndOrder_SameLegs_AndWriteReadKeepsLegsAndGalleries()
        {
            GrowthEngine a = Engine(12345, null), b = Engine(12345, null);
            new FacilityExplorer(a).Open(2000, false);
            new FacilityExplorer(b).Open(2000, false);
            string text = Text(a.Ledger);
            Assert.That(Text(b.Ledger), Is.EqualTo(text));
            Assert.That(a.Ledger.Facility.Supports, Is.Not.Empty, "bu seed'de ayak olmalı");

            WorldLedger read = WorldLedger.Read(new StringReader(text), a.Catalog, a.Ledger.Facility.Catalog);
            Assert.That(Text(read), Is.EqualTo(text));
            Assert.That(read.Facility.Supports.Select(s => s.ToString()), Is.EqualTo(a.Ledger.Facility.Supports.Select(s => s.ToString())));
            Assert.That(read.Facility.Supports.Select(s => string.Join(",", s.Doors)), Is.EqualTo(a.Ledger.Facility.Supports.Select(s => string.Join(",", s.Doors))));
            Assert.That(Galleries(read), Is.EqualTo(Galleries(a.Ledger)));
        }

        // Kapı k'nın soketi, hücrenin aynı numaralı portalının ek açıklığıyla aynı yerde ve yöndedir.
        private static void CheckDoors(FacilitySupportLayout layout, FacilitySupportShape shape, Shaft shaft, in GrowthFrame frame, int turns,
            int dx, int dy, int dz)
        {
            StructureCell cell = shaft.ToCell();
            for (int k = 0; k < layout.DoorCount; k++)
            {
                int slot = shape.SlotOf(k);
                int index = cell.IndexOfSlot(slot);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{layout}: kapı {k} portalı yok");
                CellPortal portal = cell.Portals[index];
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                RoomOpening opening = room.ExtraOpenings[portal.Socket.OpeningIndex];
                Vec3 middle = cell.GetFootprint(portal.RoomIndex).OuterMiddle(opening.Edge);
                Socket q = shape.Sockets[k];
                SocketPiece.Rotate(q.X, q.Z, turns, out int x, out int z);
                Assert.That(middle.X, Is.EqualTo(frame.WorldX(x + dx)).Within(0.1), $"{layout}: kapı {k} X");
                Assert.That(middle.Z, Is.EqualTo(frame.WorldZ(z + dz)).Within(0.1), $"{layout}: kapı {k} Z");
                Assert.That(room.FloorY + opening.Sill, Is.EqualTo(frame.OriginY + q.Y + dy), $"{layout}: kapı {k} eşik");
                Assert.That(opening.Width, Is.EqualTo(FacilitySupportLayout.DoorWidthCentimeters));
            }
        }

        // Eğim (rampa orta çizgisi ve iç kenarı) ve ardışık kapı sahanlıkları arası yürüme.
        private static void Measure(Shaft shaft, FacilitySupportLayout layout, out double center, out double inner, out double walk)
        {
            var doorYs = new HashSet<int>();
            for (int k = 0; k < layout.DoorCount; k++) doorYs.Add(shaft.Spec.TopLandingY - layout.DoorY(0) + layout.DoorY(k));
            double half = StructureUnits.ToMeters(shaft.Spec.RampWidth) * 0.5;
            center = inner = walk = 0;
            double walked = 0;
            bool started = false;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment segment = shaft.Segments[i];
                if (segment.IsLanding && doorYs.Contains((int)Math.Round(segment.StartY * 16.0)))
                {
                    if (started) walk = Math.Max(walk, walked);
                    started = true;
                    walked = 0;
                    continue;
                }

                double dy = segment.StartY - segment.EndY;
                shaft.GetSegmentLine(i, half, out Vec3 a, out Vec3 b);
                double xz = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                shaft.GetSegmentLine(i, 2.0 * half, out Vec3 c, out Vec3 d);
                double xzInner = Math.Sqrt((d.X - c.X) * (d.X - c.X) + (d.Z - c.Z) * (d.Z - c.Z));
                walked += Math.Sqrt(xz * xz + dy * dy);
                if (!segment.IsLanding && dy > 0)
                {
                    center = Math.Max(center, Math.Atan2(dy, xz) * 180.0 / Math.PI);
                    inner = Math.Max(inner, Math.Atan2(dy, xzInner) * 180.0 / Math.PI);
                }
            }
        }

        private static List<string> Galleries(WorldLedger ledger)
        {
            var list = new List<string>();
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) && info.Kind == FacilityPieceKind.Gallery)
                {
                    list.Add($"{piece.Entry.SocketId}:{info.Sector}:{piece.Bounds.Min.X:F1},{piece.Bounds.Min.Y:F1},{piece.Bounds.Min.Z:F1}");
                }
            }

            return list;
        }

        private static GrowthEngine Engine(int seed, GrowthCatalog catalog)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            if (catalog != null) source.UseGrowth(catalog);
            return source.Growth(seed);
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }
    }
}
