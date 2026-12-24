using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class ShaftInteriorTests
    {
        private static readonly WorldSettings Settings = WorldSettings.Default;

        // Dolgulu şaftların bantları (kök çevresi; her türden şaft çıkar).
        private static IEnumerable<(Site Site, InteriorBand Band)> Bands(int radius, int every = 1)
        {
            foreach (SiteCoord coord in SiteTestKit.Square(radius))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                ShaftInterior interior = site.Interior;
                for (int b = 0; b < interior.BandCount; b += every) yield return (site, interior.PlanBand(b));
            }
        }

        [Test]
        public void Layouts_FormsAndSizes_HaveTheAgreedDistribution()
        {
            var counts = new Dictionary<(ShaftForm, ShaftSize, InteriorLayout), int>();
            int total = 0, empty = 0, giantRectangles = 0, cores = 0, medium = 0, mazes = 0, giantPolygons = 0, catwalks = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(30))
            {
                ShaftShape shape = SiteShafts.ShapeOf(SiteTestKit.Seed, Settings, coord);
                InteriorLayout layout = SiteShafts.LayoutOf(SiteTestKit.Seed, coord, shape);
                total++;
                counts.TryGetValue((shape.Form, shape.Size, layout), out int n);
                counts[(shape.Form, shape.Size, layout)] = n + 1;
                if (layout == InteriorLayout.Empty) empty++;
                if (layout == InteriorLayout.CentralCore)
                {
                    Assert.That((shape.Form, shape.Size), Is.EqualTo((ShaftForm.Rectangle, ShaftSize.Giant)), $"{coord}: kule yalnızca dev dikdörtgende");
                }

                if (shape.Size == ShaftSize.Giant && shape.Form == ShaftForm.Rectangle)
                {
                    giantRectangles++;
                    if (layout == InteriorLayout.CentralCore) cores++;
                }

                if (shape.Size == ShaftSize.Giant && shape.Form == ShaftForm.Polygon)
                {
                    giantPolygons++;
                    if (layout == InteriorLayout.Catwalks) catwalks++;
                }

                if (shape.Size == ShaftSize.Medium)
                {
                    medium++;
                    if (layout == InteriorLayout.StairMaze) mazes++;
                }
            }

            foreach (KeyValuePair<(ShaftForm, ShaftSize, InteriorLayout), int> pair in counts)
            {
                TestContext.WriteLine($"{pair.Key.Item1} {pair.Key.Item2} {pair.Key.Item3}: {pair.Value}");
            }

            Assert.That(empty / (double)total, Is.InRange(0.11, 0.19), "yaklaşık %15 bilinçli boş");
            Assert.That(cores / (double)giantRectangles, Is.InRange(0.45, 0.65), "dev dikdörtgenlerin çoğu merkez kule");
            Assert.That(mazes / (double)medium, Is.InRange(0.45, 0.65), "labirent orta şafta ağırlıklı");
            Assert.That(catwalks / (double)giantPolygons, Is.InRange(0.55, 0.75), "dev çokgende köprüler");
        }

        [Test]
        public void Bands_AreDeterministic_AndIndependentOfGenerationOrder()
        {
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site first = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Site second = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                ShaftInterior a = first.Interior;
                ShaftInterior b = second.Interior;
                Assert.That(b.BandCount, Is.EqualTo(a.BandCount));

                // a yukarıdan aşağı, b aşağıdan yukarı sorgulanır; bantlar yine aynı çıkar.
                var solidsA = new List<ConvexSolid>();
                var solidsB = new List<ConvexSolid>();
                for (int i = 0; i < a.BandCount; i++)
                {
                    int band = a.BandCount - 1 - i;
                    solidsB.Clear();
                    b.AddSolids(BandRegion(second, band), solidsB);
                }

                for (int band = 0; band < a.BandCount; band++)
                {
                    InteriorBand pa = a.PlanBand(band);
                    InteriorBand pb = b.PlanBand(band);
                    Assert.That(pb.Pieces, Is.EqualTo(pa.Pieces), $"{coord} bant {band}: parçalar");
                    Assert.That(pb.Openings, Is.EqualTo(pa.Openings), $"{coord} bant {band}: açıklıklar");

                    solidsA.Clear();
                    solidsB.Clear();
                    a.AddSolids(BandRegion(first, band), solidsA);
                    b.AddSolids(BandRegion(second, band), solidsB);
                    Assert.That(solidsB.Count, Is.EqualTo(solidsA.Count), $"{coord} bant {band}: katı sayısı");
                    for (int k = 0; k < solidsA.Count; k++)
                    {
                        Assert.That(solidsB[k].Bounds.Min, Is.EqualTo(solidsA[k].Bounds.Min));
                        Assert.That(solidsB[k].Bounds.Max, Is.EqualTo(solidsA[k].Bounds.Max));
                    }
                }
            }
        }

        [Test]
        public void PrefetchedBands_AreIdenticalToSynchronousOnes_AndNeedNoMainThreadWork()
        {
            int checkedBands = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site first = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Site second = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                ShaftInterior sync = first.Interior;
                ShaftInterior prefetched = second.Interior;
                int count = Math.Min(prefetched.BandCount, 40);
                if (count == 0) continue;

                // Önbelleğe sığan bir pencere (40 bant < 64): arka planda üretilir, bitince hazırdır.
                var window = new Aabb(BandRegion(second, count - 1).Min, BandRegion(second, 0).Max);
                prefetched.Prefetch(window);
                var watch = Stopwatch.StartNew();
                while (!prefetched.IsReady(window))
                {
                    Assert.Less(watch.Elapsed.TotalSeconds, 60.0, $"{coord}: arka plan üretimi bitmedi");
                    System.Threading.Thread.Sleep(5);
                }

                Assert.That(prefetched.PendingBandCount, Is.EqualTo(0));
                int generated = prefetched.GeneratedBandCount;
                var a = new List<ConvexSolid>();
                var b = new List<ConvexSolid>();
                for (int band = 0; band < count; band++)
                {
                    a.Clear();
                    b.Clear();
                    sync.AddSolids(BandRegion(first, band), a);
                    prefetched.AddSolids(BandRegion(second, band), b);
                    Assert.That(b.Count, Is.EqualTo(a.Count), $"{coord} bant {band}: katı sayısı");
                    for (int k = 0; k < a.Count; k++)
                    {
                        Assert.That(b[k].Bounds.Min, Is.EqualTo(a[k].Bounds.Min), $"{coord} bant {band} katı {k}");
                        Assert.That(b[k].Bounds.Max, Is.EqualTo(a[k].Bounds.Max), $"{coord} bant {band} katı {k}");
                        Assert.That(b[k].Faces.Count, Is.EqualTo(a[k].Faces.Count));
                        Assert.That(b[k].Role, Is.EqualTo(a[k].Role));
                    }

                    checkedBands++;
                }

                // Hazır pencerede sorgu üretim yapmaz.
                Assert.That(prefetched.GeneratedBandCount, Is.EqualTo(generated), $"{coord}: ana iş parçacığı yeniden üretti");
            }

            Assert.Greater(checkedBands, 0);
            TestContext.WriteLine($"{checkedBands} bant arka planda üretildi, senkron üretimle aynı");
        }

        [Test]
        public void BandsLeftEmptyForLackOfALanding_AreAtMost10PercentPerLayout()
        {
            var budgeted = new Dictionary<InteriorLayout, int>();
            var noLanding = new Dictionary<InteriorLayout, int>();
            var hubMiss = new Dictionary<InteriorLayout, int>();
            foreach (SiteCoord coord in SiteTestKit.Square(6))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                ShaftInterior interior = site.Interior;
                if (interior.Layout == InteriorLayout.Empty) continue;

                InteriorLayout layout = interior.Layout;
                budgeted[layout] = (budgeted.TryGetValue(layout, out int b) ? b : 0) + interior.BudgetedBandCount;
                noLanding[layout] = (noLanding.TryGetValue(layout, out int n) ? n : 0) + interior.NoLandingBandCount;
                hubMiss[layout] = (hubMiss.TryGetValue(layout, out int h) ? h : 0) + interior.HubMissBandCount;
            }

            foreach (KeyValuePair<InteriorLayout, int> pair in budgeted)
            {
                InteriorLayout layout = pair.Key;
                double ratio = (noLanding[layout] + hubMiss[layout]) / (double)Math.Max(1, pair.Value);
                TestContext.WriteLine($"{layout}: {pair.Value} bütçeli bant, sahanlıksız {noLanding[layout]}, hub sığmayan {hubMiss[layout]} -> boş %{ratio * 100.0:F1}");
            }

            foreach (KeyValuePair<InteriorLayout, int> pair in budgeted)
            {
                double ratio = (noLanding[pair.Key] + hubMiss[pair.Key]) / (double)Math.Max(1, pair.Value);
                Assert.LessOrEqual(ratio, 0.10, $"{pair.Key}: sahanlık yüzünden boş kalan bant oranı");
            }
        }

        [Test]
        public void EveryPiece_ReachesAWallLanding_AndBandsVaryInDensity()
        {
            int bands = 0, filled = 0, pieces = 0;
            foreach ((Site site, InteriorBand band) in Bands(3))
            {
                bands++;
                InteriorBandSpec spec = band.Spec;
                if (band.Connector < 0)
                {
                    foreach (InteriorPiece p in band.Pieces)
                    {
                        Assert.That(p.Kind, Is.EqualTo(InteriorPieceKind.Tower), $"{site} bant {spec.Band}: bağlantısız bantta yürünen parça");
                    }

                    Assert.That(site.Interior.OpenRails.Contains(spec.ConnectorSegment), Is.False);
                    continue;
                }

                filled++;
                int walkable = 0;
                foreach (InteriorPiece p in band.Pieces) if (p.IsWalkable) walkable++;
                pieces += walkable;
                int reached = InteriorProbe.CountReachable(band.Pieces, band.Openings, band.Connector);
                Assert.That(reached, Is.EqualTo(walkable), $"{site} bant {spec.Band}: ada var ({reached}/{walkable})");

                // Bağlantı köprüsü: rampanın düz bir sahanlığında, aynı yükseklikte, korkuluğu açık.
                RampSegment landing = site.Shaft.Segments[spec.ConnectorSegment];
                Assert.That(landing.IsLanding, $"{site} bant {spec.Band}");
                Assert.That(landing.StartY * 16, Is.EqualTo(band.Pieces[band.Connector].YStart));
                Assert.That(site.Interior.OpenRails.Contains(spec.ConnectorSegment));

                site.Shaft.GetSegmentLine(spec.ConnectorSegment, 4.0, out Vec3 a, out Vec3 c);
                Vec3 middle = (a + c) * 0.5;
                Vec3 end = InteriorProbe.ToWorld(spec, spec.LandingEdge, 0.0, 0.0);
                Assert.That(Math.Sqrt(Sq(end.X - middle.X) + Sq(end.Z - middle.Z)), Is.LessThan(1e-6),
                    $"{site} bant {spec.Band}: köprü sahanlığın iç kenarının ortasında biter");
            }

            TestContext.WriteLine($"{bands} bant, {filled} dolu, {pieces} yürünen parça (dolu bant başına {pieces / (double)Math.Max(1, filled):F1})");
            Assert.That(filled / (double)bands, Is.InRange(0.3, 0.9), "yoğun ve seyrek bölgeler");
        }

        [Test]
        public void Stairs_AreAtMost32Degrees_HeadroomIs2_5m_AndPiecesStayInsideTheBand()
        {
            int stairs = 0;
            double steepest = 0.0;
            foreach ((Site site, InteriorBand band) in Bands(2))
            {
                InteriorBandSpec spec = band.Spec;
                foreach (InteriorPiece p in band.Pieces)
                {
                    if (p.Kind == InteriorPieceKind.Stair)
                    {
                        stairs++;
                        double angle = Math.Atan2(Math.Abs(p.Rise), InteriorPlanner.Length(p)) * 180.0 / Math.PI;
                        steepest = Math.Max(steepest, angle);
                        Assert.That(angle, Is.LessThanOrEqualTo(32.0), $"{site} bant {spec.Band}: {p}");
                        double step = Math.Abs(p.Rise) / 16.0 / InteriorPlanner.StepCount(p.Rise);
                        Assert.That(step, Is.InRange(0.15, 0.21), "basamak ~0.18 m");
                    }

                    if (p.Kind == InteriorPieceKind.Tower) continue;

                    Assert.That(p.Underside, Is.GreaterThanOrEqualTo(spec.Bottom), $"{site} bant {spec.Band}: {p}");
                    Assert.That(p.Top, Is.LessThanOrEqualTo(spec.Top), $"{site} bant {spec.Band}: {p}");
                }

                string problem = InteriorProbe.FindHeadroomProblem(band.Pieces);
                Assert.That(problem, Is.Null, $"{site} bant {spec.Band}");
            }

            TestContext.WriteLine($"{stairs} merdiven, en dik {steepest:F1} derece");
            Assert.That(stairs, Is.GreaterThan(100));
        }

        [Test]
        public void Pieces_StayClearOfTheWallRamp_DoorsAndTrunkMouths()
        {
            var footprint = new RoomFootprint();
            foreach (SiteCoord coord in SiteTestKit.Square(3))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                footprint.Compute(Shaft.BareRoom(site.Shaft.Spec, site.Shaft.Room.CenterXMeters, site.Shaft.Room.CenterZMeters));
                double limit = site.Shaft.Spec.RampWidth / 16.0 + InteriorPlanner.WallMargin / 16.0;
                ShaftInterior interior = site.Interior;
                for (int b = 0; b < interior.BandCount; b++)
                {
                    InteriorBand band = interior.PlanBand(b);
                    foreach (InteriorPiece p in band.Pieces)
                    {
                        if (p.Kind == InteriorPieceKind.Connector) continue;

                        // Dört köşe, her duvar kenarının iç yüzünden en az rampa + 1 m içeride (bağımsız, dünyada).
                        foreach ((int x, int z) in new[] { (p.X0, p.Z0), (p.X1, p.Z0), (p.X0, p.Z1), (p.X1, p.Z1) })
                        {
                            Vec3 corner = InteriorProbe.ToWorld(band.Spec, x, z, 0.0);
                            for (int e = 0; e < footprint.Count; e++)
                            {
                                Vec3 wall = (footprint.Inner[e] + footprint.Inner[footprint.Next(e)]) * 0.5;
                                double inside = Vec3.Dot(wall - corner, footprint.Normals[e]);
                                Assert.That(inside, Is.GreaterThanOrEqualTo(limit - 1e-3), $"{site} bant {b}: {p} kenar {e}");
                            }
                        }
                    }
                }

                // Kapı önleri: duvardan rampa genişliği kadar, kapı genişliği + 0.5 m, 2.5 m yüksekliğe katı girmez.
                var solids = new List<ConvexSolid>();
                foreach (PrismRoom room in site.Shaft.Rooms)
                {
                    footprint.Compute(room);
                    for (int e = 0; e < room.SideCount; e++)
                    {
                        if (room.GetEdge(e) != EdgeState.Door) continue;

                        room.GetOpeningHeights(e, out double sill, out _);
                        footprint.GetOpening(e, PrismRoom.DoorWidthMeters + 0.5, out Vec3 left, out Vec3 right, out _, out _);
                        Vec3 inward = footprint.Normals[e] * -(site.Shaft.Spec.RampWidth / 16.0 - 0.05);
                        var front = new[] { left, right, left + inward, right + inward };
                        var box = new Aabb(Min(front, sill + 0.05), Max(front, sill + 2.5));
                        solids.Clear();
                        interior.AddSolids(box, solids);
                        foreach (ConvexSolid solid in solids)
                        {
                            if (!solid.Bounds.TouchesRegion(box)) continue;

                            foreach (Vec3 probe in Samples(front, sill + 0.1, sill + 2.45))
                            {
                                Assert.That(InteriorProbe.Contains(solid, probe), Is.False, $"{site}: kapı önü ({e}, {sill} m) dolu");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void Rails_AreOpenExactlyAtConnections()
        {
            int checkedSides = 0;
            foreach ((Site site, InteriorBand band) in Bands(2, 2))
            {
                if (band.Connector < 0) continue;

                ConvexSolid[] solids = InteriorSolids.Create(band);
                var rails = new List<ConvexSolid>();
                foreach (ConvexSolid s in solids) if (s.IsDetail && s.Role == SolidRole.Both) rails.Add(s);

                // Her açıklık, karşısında aynı yükseklikte bağlanan parçalarla (ya da kuleyle) baştan sona örtülü.
                foreach (InteriorOpening o in band.Openings)
                {
                    InteriorPiece deck = band.Pieces[o.Piece];
                    var covered = new List<(double From, double To)>();
                    for (int k = 0; k < band.Pieces.Count; k++)
                    {
                        if (k == o.Piece || !InteriorProbe.Touch(deck, band.Pieces[k], o.Side, out double from, out double to)) continue;
                        bool tower = band.Pieces[k].Kind == InteriorPieceKind.Tower;
                        if (tower || InteriorProbe.AreJoined(band.Pieces, band.Openings, o.Piece, k)) covered.Add((from, to));
                    }

                    covered.Sort((p, q) => p.From.CompareTo(q.From));
                    double reach = o.From;
                    foreach ((double from, double to) in covered) if (from <= reach) reach = Math.Max(reach, to);
                    Assert.That(reach, Is.GreaterThanOrEqualTo(o.To), $"{site} bant {band.Spec.Band}: {deck} kenar {o.Side} [{o.From}, {o.To}] boşluğa açılıyor");
                }

                // Plaka kenarının açıklık olmayan her yerinde korkuluk, açıklıkta korkuluk yok (0.6 m yükseklikte).
                for (int i = 0; i < band.Pieces.Count; i++)
                {
                    InteriorPiece p = band.Pieces[i];
                    if (p.Kind != InteriorPieceKind.Deck) continue;

                    for (int side = 0; side < 4; side++)
                    {
                        p.GetSide(side, out int from, out int to);
                        double line = InteriorProbe.SideLine(p, side) + (side < 2 ? -1.0 : 1.0);
                        for (double t = from + 6; t <= to - 6; t += 8)
                        {
                            bool open = false;
                            foreach (InteriorOpening o in band.Openings) open |= o.Piece == i && o.Side == side && t > o.From && t < o.To;
                            bool nearOpening = false;
                            foreach (InteriorOpening o in band.Openings)
                            {
                                nearOpening |= o.Piece == i && o.Side == side && Math.Abs(t - o.From) < 6 || o.Piece == i && o.Side == side && Math.Abs(t - o.To) < 6;
                            }

                            if (nearOpening) continue;

                            Vec3 probe = side % 2 == 0
                                ? InteriorProbe.ToWorld(band.Spec, line, t, p.YStart + 10)
                                : InteriorProbe.ToWorld(band.Spec, t, line, p.YStart + 10);
                            bool railed = false;
                            foreach (ConvexSolid rail in rails) railed |= InteriorProbe.Contains(rail, probe);
                            Assert.That(railed, Is.EqualTo(!open), $"{site} bant {band.Spec.Band}: {p} kenar {side} t {t}");
                            checkedSides++;
                        }
                    }
                }
            }

            Assert.That(checkedSides, Is.GreaterThan(1000));
        }

        [Test]
        public void WallLandingRail_IsOpenOnlyWhereAConnectorArrives()
        {
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Shaft shaft = site.Shaft;
                var rails = new List<ConvexSolid>();
                for (int i = shaft.Segments.Count; i < shaft.Solids.Count; i++) rails.Add(shaft.Solids[i]);

                for (int i = 0; i < shaft.Segments.Count; i++)
                {
                    RampSegment s = shaft.Segments[i];
                    if (!s.IsLanding) continue;

                    shaft.GetSegmentLine(i, 3.9, out Vec3 a, out Vec3 b);
                    Vec3 middle = (a + b) * 0.5 + new Vec3(0.0, s.StartY + 0.6, 0.0);
                    bool railed = false;
                    foreach (ConvexSolid rail in rails) railed |= InteriorProbe.Contains(rail, middle);
                    Assert.That(railed, Is.EqualTo(!site.Interior.OpenRails.Contains(i)), $"{site}: sahanlık {i} ({s.StartY} m)");
                }
            }
        }

        [Test]
        public void ClippedChunks_ConserveTheWalkableArea()
        {
            Site site = FindSite(InteriorLayout.StairMaze, ShaftSize.Medium);
            ShaftInterior interior = site.Interior;
            int band = FirstFilledBand(interior, 2);
            InteriorBand plan = interior.PlanBand(band);
            double expected = 0.0;
            foreach (InteriorPiece p in plan.Pieces)
            {
                if (!p.IsWalkable) continue;

                double width = (p.Direction % 2 == 0 ? p.Z1 - p.Z0 : p.X1 - p.X0) / 16.0;
                double length = InteriorPlanner.Length(p) / 16.0;
                if (p.Kind == InteriorPieceKind.Connector) length = (plan.Spec.LandingEdge - p.X0) / 16.0;
                expected += width * Math.Sqrt(length * length + Sq(p.Rise / 16.0));
            }

            // Bandı chunk'lara bölerek kur; aynı bölgeyi dolgusuz hücreyle de kurup farkı al.
            Aabb region = BandRegion(site, band);
            StructureCell with = site.ShaftCell;
            StructureCell without = site.Shaft.ToCell();
            double whole = UpArea(with, region) - UpArea(without, region);
            double pieces = 0.0;
            foreach (Aabb chunk in Split(region, 3))
            {
                pieces += UpArea(with, chunk) - UpArea(without, chunk);
            }

            TestContext.WriteLine($"{site} bant {band}: beklenen {expected:F3} m², tek bölge {whole:F3}, parçalı {pieces:F3}");
            Assert.That(whole, Is.EqualTo(expected).Within(1e-3 * expected));
            Assert.That(pieces, Is.EqualTo(whole).Within(1e-6 * whole));
        }

        [Test]
        public void QueryInADeepShaft_DoesNotDependOnDepth_AndHitsDoNotAllocate()
        {
            Site site = FindDeepSite();
            ShaftInterior interior = site.Interior;
            int top = FirstFilledBand(interior, 1);
            int bottom = interior.BandCount - 2;
            while (bottom > top && !interior.GetBandSpec(bottom).HasConnector) bottom--;

            // Tek bir chunk (64 x 32 x 64 m) sorgusu, şaftın dibinde: yalnızca değen bantlar üretilir.
            int before = interior.GeneratedBandCount;
            var output = new List<ConvexSolid>(4096);
            Aabb deep = ChunkAt(site, interior.GetBandSpec(bottom).LandingY / 16.0);
            interior.AddSolids(deep, output);
            Assert.That(interior.GeneratedBandCount - before, Is.LessThanOrEqualTo(2), "3000 m'lik şaftın tamamı üretilmez");

            double topMs = MeasureColdBand(interior, top);
            double bottomMs = MeasureColdBand(interior, bottom);
            TestContext.WriteLine($"{site}: üst bant {topMs:F3} ms, dip bant {bottomMs:F3} ms");
            Assert.That(bottomMs, Is.LessThan(topMs * 3.0 + 0.5), "bant üretimi derinlikten bağımsız");

            // Önbellekteki bandın sorgusu bellek ayırmaz.
            output.Clear();
            interior.AddSolids(deep, output);
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++)
            {
                output.Clear();
                interior.AddSolids(deep, output);
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - allocated, Is.Zero);
        }

        [Test]
        public void Ascii_CatwalksPlan_AndStairMazeSection()
        {
            Site catwalks = FindSite(InteriorLayout.Catwalks, ShaftSize.Giant);
            InteriorBand plan = RichestBand(catwalks.Interior);
            TestContext.WriteLine($"{catwalks}: Catwalks bandı {plan.Spec.Band} (y {plan.Spec.Bottom / 16.0}..{plan.Spec.Top / 16.0} m), " +
                                  $"{plan.Pieces.Count} parça; harf = 2 m kat, oklar merdivenin çıktığı yön, C bağlantı köprüsü, 4 m/karakter");
            TestContext.WriteLine(InteriorProbe.PlanView(plan, 64));

            Site maze = FindSite(InteriorLayout.StairMaze, ShaftSize.Medium);
            InteriorBand section = RichestBand(maze.Interior);
            InteriorBandSpec s = section.Spec;
            int reach = Math.Max(s.LandingX, s.IsRound ? s.Radius : s.HalfX);
            TestContext.WriteLine($"{maze}: StairMaze bandı {s.Band} yandan (X yatay 1 m, Y dikey 0.5 m); = plaka, / \\ merdiven, C bağlantı");
            TestContext.WriteLine(InteriorProbe.SectionView(section.Pieces, -reach, reach, s.Bottom, s.Top, 16, 8));
            TestContext.WriteLine("Üstten:");
            TestContext.WriteLine(InteriorProbe.PlanView(section, 16));

            Site core = FindSite(InteriorLayout.CentralCore, ShaftSize.Giant);
            TestContext.WriteLine($"{core}: CentralCore bandı, üstten (4 m/karakter, # kule)");
            TestContext.WriteLine(InteriorProbe.PlanView(RichestBand(core.Interior), 64));
        }

        private static double MeasureColdBand(ShaftInterior interior, int band)
        {
            InteriorSolids.Create(interior.PlanBand(band));
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) InteriorSolids.Create(interior.PlanBand(band));
            return watch.Elapsed.TotalMilliseconds / 20.0;
        }

        private static Site FindSite(InteriorLayout layout, ShaftSize size)
        {
            foreach (SiteCoord coord in SiteTestKit.Square(6))
            {
                ShaftShape shape = SiteShafts.ShapeOf(SiteTestKit.Seed, Settings, coord);
                if (shape.Size != size || SiteShafts.LayoutOf(SiteTestKit.Seed, coord, shape) != layout) continue;
                return SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
            }

            throw new InvalidOperationException($"{layout} {size} şaft bulunamadı.");
        }

        private static Site FindDeepSite()
        {
            foreach (SiteCoord coord in SiteTestKit.Square(12))
            {
                ShaftShape shape = SiteShafts.ShapeOf(SiteTestKit.Seed, Settings, coord);
                if (shape.DepthMeters < Settings.MaxWorldDepthMeters || SiteShafts.LayoutOf(SiteTestKit.Seed, coord, shape) == InteriorLayout.Empty) continue;
                return SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
            }

            throw new InvalidOperationException("3000 m'lik dolgulu şaft bulunamadı.");
        }

        private static int FirstFilledBand(ShaftInterior interior, int from)
        {
            for (int b = from; b < interior.BandCount; b++) if (interior.GetBandSpec(b).HasConnector) return b;
            throw new InvalidOperationException("Dolu bant yok.");
        }

        private static InteriorBand RichestBand(ShaftInterior interior)
        {
            InteriorBand best = null;
            for (int b = 0; b < Math.Min(interior.BandCount, 40); b++)
            {
                InteriorBand band = interior.PlanBand(b);
                if (best == null || band.Pieces.Count > best.Pieces.Count) best = band;
            }

            return best;
        }

        // Bandın şaft genişliğindeki kutusu (metre).
        private static Aabb BandRegion(Site site, int band)
        {
            InteriorBandSpec spec = site.Interior.GetBandSpec(band);
            Aabb cell = site.ShaftCell.Bounds;
            return new Aabb(new Vec3(cell.Min.X, spec.Bottom / 16.0 + 0.01, cell.Min.Z), new Vec3(cell.Max.X, spec.Top / 16.0 - 0.01, cell.Max.Z));
        }

        private static Aabb ChunkAt(Site site, double y)
        {
            double size = Settings.ChunkWorldSizeMeters;
            double x = Math.Floor(site.Shaft.Room.CenterXMeters / size) * size;
            double z = Math.Floor(site.Shaft.Room.CenterZMeters / size) * size;
            double h = Settings.ChunkHeightMeters;
            double bottom = Math.Floor(y / h) * h;
            return new Aabb(new Vec3(x, bottom, z), new Vec3(x + size, bottom + h, z + size));
        }

        private static IEnumerable<Aabb> Split(Aabb box, int n)
        {
            Vec3 size = box.Max - box.Min;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    for (int k = 0; k < n; k++)
                    {
                        var min = new Vec3(box.Min.X + size.X * i / n, box.Min.Y + size.Y * j / n, box.Min.Z + size.Z * k / n);
                        var max = new Vec3(box.Min.X + size.X * (i + 1) / n, box.Min.Y + size.Y * (j + 1) / n, box.Min.Z + size.Z * (k + 1) / n);
                        yield return new Aabb(min, max);
                    }
                }
            }
        }

        // Yürünen (Ground) yukarı bakan yüzlerin alanı: plakalar ve yalnızca çarpışan eğik yüzeyler.
        private static double UpArea(StructureCell cell, Aabb region)
        {
            var geometry = new StructureGeometry();
            new StructureGeometryBuilder().Build(cell, region, geometry);
            var soup = new TriangleSoup();
            soup.Add(geometry.Plates, region.Min);
            soup.Add(geometry.CollisionOnly, region.Min);
            double area = 0.0;
            foreach (TriangleSoup.Triangle t in soup.Triangles) if (t.Normal.Y > 0.5) area += t.Area;
            return area;
        }

        private static IEnumerable<Vec3> Samples(Vec3[] quad, double low, double high)
        {
            for (int i = 0; i <= 4; i++)
            {
                for (int j = 0; j <= 4; j++)
                {
                    Vec3 a = quad[0] + (quad[1] - quad[0]) * (i / 4.0);
                    Vec3 p = a + (quad[2] - quad[0]) * (j / 4.0);
                    for (double y = low; y <= high; y += 0.5) yield return new Vec3(p.X, y, p.Z);
                }
            }
        }

        private static Vec3 Min(Vec3[] points, double y)
        {
            double x = double.MaxValue, z = double.MaxValue;
            foreach (Vec3 p in points) (x, z) = (Math.Min(x, p.X), Math.Min(z, p.Z));
            return new Vec3(x, y, z);
        }

        private static Vec3 Max(Vec3[] points, double y)
        {
            double x = double.MinValue, z = double.MinValue;
            foreach (Vec3 p in points) (x, z) = (Math.Max(x, p.X), Math.Max(z, p.Z));
            return new Vec3(x, y, z);
        }

        private static double Sq(double v) => v * v;
    }
}
