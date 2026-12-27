using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// M8 kabulü (kapı açılınca üretim): 10 seed'de 500'er rastgele kapı. Açılmamış kapının arkasında hiçbir şey
    /// yok; çakışma yok (sonradan üretilen iskeletle de); en küçük parça sığarken kilit yok; aynı sıra aynı dünya;
    /// tür açılış sırasından bağımsız; C düzeni; karar süresi parça sayısıyla büyümez; kayıt metne yazılıp okunur.
    /// </summary>
    public sealed class GrowthTests
    {
        private const int Openings = 500;
        private const double Tolerance = 1e-3;

        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        private static readonly WorldSettings Settings = WorldSettings.Default;

        [Test]
        public void TenSeeds_500Openings_NoVoidBehindUnopened_NoCollisions_NoNeedlessLocks() =>
            RunTenSeeds(null, "prosedürel parçalar");

        /// <summary>Aynı tur, sahnedeki gerçek modül kütüphanesiyle (hazır odalar da büyür).</summary>
        [Test]
        public void TenSeeds_500Openings_WithSceneModuleLibrary()
        {
            GrowthCatalog catalog = SceneModules.LoadGrowthCatalog(out int moduleCount);
            Assert.That(moduleCount, Is.GreaterThan(0), "sahnedeki kütüphanede modül yok");
            RunTenSeeds(catalog, $"sahnedeki kütüphane ({moduleCount} modül)");
        }

        // Kabul: 0 hata, 0 "açılmıyor ama kilitli de değil" kapı, 0 kurulamayan şablon.
        private static void RunTenSeeds(GrowthCatalog catalog, string label)
        {
            int decisions = 0, grown = 0, connected = 0, locked = 0, pieces = 0, unopened = 0;
            var reasons = new Dictionary<string, int>();
            var templates = new Dictionary<string, int>();
            var exceptions = new List<string>();
            var stuck = new List<string>();
            int failures = 0;
            foreach (int seed in Seeds)
            {
                var run = new GrowthRun(seed, catalog: catalog);
                var errors = new List<string>();
                run.Engine.ReportError = errors.Add;
                run.Open(Openings);
                exceptions.AddRange(run.Exceptions.Select(e => $"seed {seed}: {e}"));
                exceptions.AddRange(errors.Select(e => $"seed {seed}: {e}"));
                stuck.AddRange(run.Stuck.Select(s => $"seed {seed}: {s}"));
                failures += run.Engine.TemplateFailures;
                if (run.Exceptions.Count > 0) continue;
                WorldLedger ledger = run.Engine.Ledger;
                Assert.That(run.Decisions.Count, Is.EqualTo(Openings), $"seed {seed}: yeterli kapı yok");

                foreach ((GrowthDoorRef door, LedgerEntry entry) in run.Decisions)
                {
                    decisions++;
                    if (entry.Outcome == GrowthOutcome.Grown)
                    {
                        grown++;
                        templates.TryGetValue(entry.TemplateId, out int t);
                        templates[entry.TemplateId] = t + 1;
                    }
                    else if (entry.Outcome == GrowthOutcome.Connected) connected++;
                    else
                    {
                        locked++;
                        reasons.TryGetValue(entry.LockReason, out int n);
                        reasons[entry.LockReason] = n + 1;
                        AssertLockIsJustified(run, door, entry);
                    }
                }

                // Parça sayısı = büyüme kararı sayısı: hiçbir şey önceden üretilmemiş.
                Assert.That(ledger.Pieces.Count, Is.EqualTo(ledger.Entries.Count(e => e.Outcome == GrowthOutcome.Grown)));
                pieces += ledger.Pieces.Count;

                // Açılmamış kapı: kararı yok, arkasında hücre yok, kilitli görünmüyor.
                foreach (GrowthDoorRef door in run.Unopened)
                {
                    StructureCell cell = door.Resolve(run.Engine);
                    int p = cell.IndexOfSlot(door.Slot);
                    CellPortal portal = cell.Portals[p];
                    if (!run.Engine.IsUnresolved(portal)) continue; // Kural (a) ile öbür taraftan bağlandı.

                    unopened++;
                    Assert.That(run.Source.TryGetLinkedCell(seed, cell, p, out _), Is.False, $"seed {seed}: açılmamış kapının arkasında hücre var");
                    Assert.That(run.Engine.IsLocked(portal, out _), Is.False, "denenmemiş kapı kilitli");
                }

                AssertNoCollisions(run);
            }

            double lockRatio = locked / (double)Math.Max(1, decisions);
            TestContext.WriteLine($"{label}: {Seeds.Length} seed, {decisions} karar: {grown} büyüme, {connected} bağlantı (kural a), " +
                                  $"{locked} kilit (%{100.0 * lockRatio:F1}); {pieces} parça; açılmamış kapı {unopened}");
            TestContext.WriteLine($"  hata {exceptions.Count}, açılmayan ama kilitsiz kapı {stuck.Count}, kurulamayan şablon denemesi {failures}");
            foreach (KeyValuePair<string, int> pair in templates.OrderByDescending(p => p.Value))
            {
                TestContext.WriteLine($"  şablon: {pair.Key} x{pair.Value}");
            }

            foreach (KeyValuePair<string, int> pair in reasons.OrderByDescending(p => p.Value))
            {
                TestContext.WriteLine($"  kilit nedeni: {pair.Key} x{pair.Value}");
            }

            foreach (string line in exceptions.Concat(stuck).Take(20)) TestContext.WriteLine($"  ! {line}");
            Assert.That(exceptions, Is.Empty, "açılışta hata");
            Assert.That(stuck, Is.Empty, "açılmayan ama kilitli de olmayan kapı");
            Assert.That(failures, Is.Zero, "kurulamayan şablon");
            Assert.That(grown, Is.GreaterThan(decisions / 2));
        }

        // Kilit ancak en küçük parça (niş) sığmıyorsa: nişin kutusu bağımsız ölçümle bir şeye çarpmalı.
        private static void AssertLockIsJustified(GrowthRun run, GrowthDoorRef door, LedgerEntry entry)
        {
            Assert.That(entry.LockReason, Does.Not.Contain("eğik"), "eğik duvarda kapı");
            StructureCell cell = door.Resolve(run.Engine);
            Assert.That(run.Engine.TryGetSocket(cell, cell.IndexOfSlot(door.Slot), out GrowthSocket socket, out string problem), problem);
            Assert.That(run.Engine.Catalog.TryGet(GrowthTemplates.Alcove, out IGrowthTemplate alcove));
            Assert.That(run.Engine.TryPlace(socket, alcove, 0, 0, out _, out _), Is.False, $"{socket}: niş sığıyor ama kapı kilitli");

            // Bağımsız: nişin dünya kutusu bir parça hücresine, iskelet hücresine ya da tabana değiyor.
            Aabb box = AlcoveBox(socket, alcove);
            bool blocked = box.Min.Y < -Settings.MaxWorldDepthMeters - 1.0;
            foreach (GrowthPiece piece in run.Engine.Ledger.Pieces)
            {
                foreach (StructureCell c in piece.Cells) blocked |= WorldLedger.Intersect(box, c.Bounds, Tolerance);
            }

            var near = new List<StructureCell>();
            run.Source.QuerySkeleton(run.Seed, box, near);
            foreach (StructureCell c in near) blocked |= SkeletonHits(c, box);
            Assert.That(blocked, $"{socket}: kilit nedeni '{entry.LockReason}' bağımsız ölçümle doğrulanmadı");
        }

        private static Aabb AlcoveBox(in GrowthSocket socket, IGrowthTemplate alcove)
        {
            GrowthShape shape = alcove.GetVersion(0);
            Socket q = shape.Sockets[0];
            int turns = 0;
            while (Socket.Rotate(q.Facing, turns) != Socket.Opposite(socket.Facing)) turns++;
            SocketPiece.Rotate(q.X, q.Z, turns, out int qx, out int qz);
            GridBox placed = shape.Boxes[0].Placed(turns, socket.LocalX - qx, socket.LocalY - q.Y, socket.LocalZ - qz);
            return GrowthPiece.WorldBox(socket.Frame, placed);
        }

        // Parça hücreleri birbirine ve (sonradan, önbelleksiz üretilen) iskelete girmiyor.
        internal static void AssertNoCollisions(GrowthRun run)
        {
            var cells = new List<StructureCell>();
            var owner = new List<int>();
            foreach (GrowthPiece piece in run.Engine.Ledger.Pieces)
            {
                foreach (StructureCell c in piece.Cells)
                {
                    cells.Add(c);
                    owner.Add(piece.Index);
                }
            }

            for (int i = 0; i < cells.Count; i++)
            {
                for (int j = i + 1; j < cells.Count; j++)
                {
                    if (owner[i] == owner[j]) continue;
                    Assert.That(WorldLedger.Intersect(cells[i].Bounds, cells[j].Bounds, Tolerance), Is.False,
                        $"seed {run.Seed}: {cells[i]} ile {cells[j]} çakışıyor");
                }
            }

            // İskelet sonradan, önbelleksiz kaynaktan: büyümeden habersiz.
            var later = new SiteStructureSource(useCache: false);
            var skeleton = new Dictionary<SiteCoord, Site>();
            foreach (StructureCell c in cells)
            {
                Aabb b = c.Bounds;
                SiteCoord low = SiteMath.SiteOf(Settings, b.Min.X, b.Min.Z), high = SiteMath.SiteOf(Settings, b.Max.X, b.Max.Z);
                for (int z = low.Z - 1; z <= high.Z; z++)
                {
                    for (int x = low.X - 1; x <= high.X; x++)
                    {
                        var coord = new SiteCoord(x, z);
                        if (!skeleton.TryGetValue(coord, out Site site))
                        {
                            site = later.GetSite(run.Seed, coord);
                            skeleton.Add(coord, site);
                        }

                        foreach (StructureCell s in site.Cells)
                        {
                            Assert.That(SkeletonHits(s, b), Is.False, $"seed {run.Seed}: {c} iskelete giriyor: {s}");
                        }
                    }
                }
            }
        }

        // Şaft: her bölümün dış çokgeni (ayırma ekseniyle); diğer iskelet hücreleri eksene hizalı kutu.
        private static bool SkeletonHits(StructureCell skeleton, in Aabb box)
        {
            if (!WorldLedger.Intersect(skeleton.Bounds, box, Tolerance)) return false;
            if (skeleton.Kind != CellKind.Shaft) return true;

            for (int r = 0; r < skeleton.Rooms.Count; r++)
            {
                PrismRoom room = skeleton.Rooms[r];
                double bottom = room.FloorYMeters - (room.HasFloor ? PrismRoom.FloorThicknessMeters : 0.0);
                double top = room.FloorYMeters + room.HeightMeters + (room.HasCeiling ? PrismRoom.CeilingThicknessMeters : 0.0);
                if (box.Max.Y <= bottom + Tolerance || box.Min.Y >= top - Tolerance) continue;

                RoomFootprint footprint = skeleton.GetFootprint(r);
                bool separated = false;
                for (int i = 0; i < footprint.Count && !separated; i++)
                {
                    Vec3 n = footprint.Normals[i];
                    double edge = Vec3.Dot(footprint.Outer[i], n);
                    double nearest = (n.X >= 0 ? box.Min.X : box.Max.X) * n.X + (n.Z >= 0 ? box.Min.Z : box.Max.Z) * n.Z;
                    separated = nearest > edge - Tolerance;
                }

                if (!separated) return true;
            }

            return false;
        }

        [Test]
        public void SameSeedAndOrder_GiveTheSameWorld_AndTheLedgerRoundTrips()
        {
            var a = new GrowthRun(SiteTestKit.Seed);
            var b = new GrowthRun(SiteTestKit.Seed);
            a.Open(300);
            b.Open(300);
            string textA = Text(a.Engine.Ledger), textB = Text(b.Engine.Ledger);
            Assert.That(textA, Is.EqualTo(textB));

            // Diskten okunan kayıt aynı parçaları ve hücreleri kurar.
            WorldLedger read = WorldLedger.Read(new StringReader(textA), a.Engine.Catalog);
            Assert.That(Text(read), Is.EqualTo(textA));
            Assert.That(read.Pieces.Count, Is.EqualTo(a.Engine.Ledger.Pieces.Count));
            for (int i = 0; i < read.Pieces.Count; i++)
            {
                StructureCell[] x = read.Pieces[i].Cells, y = a.Engine.Ledger.Pieces[i].Cells;
                Assert.That(x.Length, Is.EqualTo(y.Length));
                for (int c = 0; c < x.Length; c++)
                {
                    Assert.That((x[c].Id, x[c].Bounds.Min, x[c].Bounds.Max, x[c].Portals.Count),
                        Is.EqualTo((y[c].Id, y[c].Bounds.Min, y[c].Bounds.Max, y[c].Portals.Count)));
                }
            }
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }

        [Test]
        public void TheSameDoor_GetsTheSameType_InADifferentOrder()
        {
            // Birbirinden en az 80 m uzak iskelet kapıları: birbirinin yerini almazlar, tür sığar.
            var probe = new GrowthRun(SiteTestKit.Seed, 1, 0);
            var picked = new List<(StructureCell Cell, int Slot)>();
            var cells = new List<StructureCell>();
            double half = Settings.SiteCellSizeMeters * 1.5;
            probe.Source.QuerySkeleton(SiteTestKit.Seed, new Aabb(new Vec3(-half, -400, -half), new Vec3(half, 10, half)), cells);
            foreach (StructureCell cell in cells)
            {
                for (int p = 0; p < cell.Portals.Count && picked.Count < 24; p++)
                {
                    CellPortal portal = cell.Portals[p];
                    if (!probe.Engine.IsUnresolved(portal) || !GrowthEngine.CanGrow(portal)) continue;

                    probe.Engine.TryGetSocket(cell, p, out GrowthSocket s, out _);
                    bool far = picked.All(o =>
                    {
                        probe.Engine.TryGetSocket(o.Cell, o.Cell.IndexOfSlot(o.Slot), out GrowthSocket t, out _);
                        return Math.Abs(t.X - s.X) + Math.Abs(t.Z - s.Z) + Math.Abs(t.Y - s.Y) / 16.0 > 80.0;
                    });
                    if (far) picked.Add((cell, portal.Slot));
                }
            }

            Assert.That(picked.Count, Is.GreaterThanOrEqualTo(12));
            Dictionary<ulong, string> forward = OpenAll(picked), backward = OpenAll(Enumerable.Reverse(picked).ToList());
            int same = 0;
            foreach (KeyValuePair<ulong, string> pair in forward)
            {
                Assert.That(backward[pair.Key], Is.EqualTo(pair.Value), $"{pair.Key:X}: tür sıraya bağlı");
                same++;
            }

            TestContext.WriteLine($"{same} kapı iki ayrı sırada aynı türü aldı");
        }

        private static Dictionary<ulong, string> OpenAll(List<(StructureCell Cell, int Slot)> doors)
        {
            var source = new SiteStructureSource();
            GrowthEngine engine = source.Growth(SiteTestKit.Seed);
            var result = new Dictionary<ulong, string>();
            foreach ((StructureCell cell, int slot) in doors)
            {
                LedgerEntry entry = engine.Open(cell, cell.IndexOfSlot(slot));
                result[entry.SocketId] = entry.Outcome == GrowthOutcome.Grown ? entry.TemplateId : entry.Outcome.ToString();
            }

            return result;
        }

        [Test]
        public void CShape_SecondEndConnects_WhenAligned_OtherwiseGrowsIntoFreeSpace()
        {
            // T kavşak (sol ve sağ çıkış); sol çıkıştan sağa dönerek kavşağın sağ çıkışının karşısına dönen halka:
            // köşe, köşe, düz (T'nin karşı çıkışı), köşe, köşe. Hepsi kapının çerçevesinde, tam hizalı. Halkanın
            // sığdığı ilk trunk yan kapısı kullanılır.
            Site root = new SiteStructureSource().GetSite(SiteTestKit.Seed, SiteCoord.Root);
            foreach (StructureCell trunk in root.Trunks)
            {
                for (int p = 0; p < trunk.Portals.Count; p++)
                {
                    if (trunk.Portals[p].IsExtraOpening() && TryRing(trunk, p)) return;
                }
            }

            Assert.Fail("Halkanın sığdığı trunk kapısı yok.");
        }

        private static bool TryRing(StructureCell trunk, int portal)
        {
            var source = new SiteStructureSource();
            GrowthEngine engine = source.Growth(SiteTestKit.Seed);
            if (!engine.TryGetSocket(trunk, portal, out GrowthSocket door, out _)) return false;

            SocketFacing heading = door.Facing;
            SocketFacing leftward = Socket.Rotate(heading, 1), rightward = Socket.Rotate(heading, 3);
            if (!TryGrow(engine, door, GrowthTemplates.Junction, 0, out GrowthPiece t1)) return false;
            GrowthSocket right = ExitFacing(t1, rightward);
            if (!TryGrow(engine, ExitFacing(t1, leftward), GrowthTemplates.Corner, 1, out GrowthPiece c1)) return false;
            if (!TryGrow(engine, ExitFacing(c1, heading), GrowthTemplates.Corner, 1, out GrowthPiece c2)) return false;
            if (!TryGrow(engine, ExitFacing(c2, rightward), GrowthTemplates.Junction, 1, out GrowthPiece straight)) return false;
            if (!TryGrow(engine, ExitFacing(straight, rightward), GrowthTemplates.Corner, 1, out GrowthPiece c3)) return false;
            if (!TryGrow(engine, ExitFacing(c3, Socket.Opposite(heading)), GrowthTemplates.Corner, 1, out GrowthPiece c4)) return false;
            GrowthSocket end = ExitFacing(c4, leftward);
            Assert.That(end.Faces(right), $"halka kapanmadı: {end} / {right}");

            // İkinci uç açılınca hizalı olduğu için bağlanır: yeni parça yok, iki taraf birbirini görür.
            int pieces = engine.Ledger.Pieces.Count;
            engine.Ledger.TryGetCell(c4.CellIds[0], out StructureCell endCell);
            LedgerEntry entry = engine.Open(endCell, endCell.IndexOfSlot(end.Slot));
            Assert.That(entry.Outcome, Is.EqualTo(GrowthOutcome.Connected));
            Assert.That(engine.Ledger.Pieces.Count, Is.EqualTo(pieces));
            engine.Ledger.TryGetCell(c4.CellIds[0], out StructureCell c4Now);
            Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, c4Now, c4Now.IndexOfSlot(end.Slot), out StructureCell behind));
            Assert.That(behind.Id, Is.EqualTo(t1.CellIds[0]));
            engine.Ledger.TryGetCell(t1.CellIds[0], out StructureCell t1Now);
            Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, t1Now, t1Now.IndexOfSlot(right.Slot), out StructureCell back));
            Assert.That(back.Id, Is.EqualTo(c4.CellIds[0]), "öbür uç da bağlı");

            // Hizasız uç (düz parçanın dışa bakan çıkışı): kalan boşluğa göre karar verir, hiçbir şeye çarpmaz.
            GrowthSocket other = ExitFacing(straight, heading);
            engine.Ledger.TryGetCell(other.CellId, out StructureCell otherCell);
            LedgerEntry free = engine.Open(otherCell, otherCell.IndexOfSlot(other.Slot));
            Assert.That(free.Outcome, Is.Not.EqualTo(GrowthOutcome.Connected));
            if (free.Outcome == GrowthOutcome.Grown)
            {
                GrowthPiece last = engine.Ledger.Pieces[engine.Ledger.Pieces.Count - 1];
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (piece == last) continue;
                    foreach (Aabb a in last.Boxes)
                    {
                        foreach (Aabb b in piece.Boxes) Assert.That(WorldLedger.Intersect(a, b, Tolerance), Is.False);
                    }
                }
            }

            TestContext.WriteLine($"C düzeni ({trunk} kapısı): ikinci uç {entry.Outcome}; hizasız uç {free}");
            return true;
        }

        // Belirli şablon ve sürümü sokete büyütür (karar motorunu atlayarak; halkanın kurulumu için).
        private static bool TryGrow(GrowthEngine engine, in GrowthSocket socket, string templateId, int version, out GrowthPiece piece)
        {
            piece = null;
            Assert.That(engine.Catalog.TryGet(templateId, out IGrowthTemplate template));
            if (!engine.TryPlace(socket, template, version, engine.Ledger.Count, out LedgerEntry entry, out _)) return false;

            engine.Ledger.Apply(entry);
            piece = engine.Ledger.Pieces[engine.Ledger.Pieces.Count - 1];
            return true;
        }

        private static GrowthSocket ExitFacing(GrowthPiece piece, SocketFacing facing)
        {
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i != piece.Entry.EntrySocket && piece.Sockets[i].Facing == facing) return piece.Sockets[i];
            }

            throw new AssertionException($"{piece}: {facing} yönünde çıkış yok");
        }

        [Test]
        public void DecisionTime_StaysUnderAMillisecond_AndDoesNotGrowAfter2000Pieces()
        {
            var run = new GrowthRun(SiteTestKit.Seed, 1, 90);
            run.Open(2600);
            List<double> ms = run.Milliseconds;
            int pieces = run.Engine.Ledger.Pieces.Count;
            Assert.That(pieces, Is.GreaterThanOrEqualTo(2000), "2000 parçaya ulaşılamadı");

            // İlk 50 karar ısınmadır (iskelet hacimleri ve site önbelleği).
            double early = ms.Skip(50).Take(300).Average();
            double late = ms.Skip(ms.Count - 300).Average();
            double p95 = ms.Skip(50).OrderBy(x => x).ElementAt((int)((ms.Count - 50) * 0.95));
            TestContext.WriteLine($"{ms.Count} karar, {pieces} parça: ortalama erken {early:F3} ms, geç {late:F3} ms, " +
                                  $"%95 {p95:F3} ms, en uzun {ms.Skip(50).Max():F3} ms; 1 ms'yi aşan {ms.Skip(50).Count(x => x > 1.0)} karar");
            for (int i = 50, shown = 0; i < ms.Count && shown < 8; i++)
            {
                if (ms[i] <= 1.0) continue;

                shown++;

                LedgerEntry e = run.Decisions[i].Entry;
                TestContext.WriteLine($"  yavaş #{i}: {ms[i]:F2} ms (kayda yazma {run.ApplyMilliseconds[i]:F2}), GC {(run.HadCollection[i] ? "var" : "yok")}, {e.Outcome} {e.TemplateId} " +
                                      $"({e.Frame.OriginX:F0}, {e.Frame.OriginY / 16.0:F0}, {e.Frame.OriginZ:F0})");
            }

            // Karşılaştırma: sabit, bellek ayırmayan ~0.1 ms'lik iş aynı sayıda ölçülür (makinenin gürültüsü).
            var noise = new System.Diagnostics.Stopwatch();
            int noisy = 0;
            double sink = 0.0;
            for (int i = 0; i < ms.Count; i++)
            {
                noise.Restart();
                for (int k = 0; k < 40000; k++) sink += Math.Sqrt(k + i);
                noise.Stop();
                if (noise.Elapsed.TotalMilliseconds > 1.0) noisy++;
            }

            TestContext.WriteLine($"  sabit iş: {ms.Count} ölçümün {noisy} tanesi 1 ms'yi aştı ({sink > 0})");

            // Aynı, ama bir parçanın kurulumu kadar bellek ayırarak (ortalama, ölçülen): yavaşlığın kaynağı GC mi?
            var again = new GrowthRun(SiteTestKit.Seed + 1, 1, 90);
            again.Open(20);
            long before = GC.GetTotalMemory(false);
            again.Open(200);
            long perDecision = Math.Max(1024, (GC.GetTotalMemory(false) - before) / 200);
            int allocNoisy = 0;
            var keep = new List<byte[]>();
            for (int i = 0; i < ms.Count; i++)
            {
                noise.Restart();
                for (long b = 0; b < perDecision; b += 256) keep.Add(new byte[256]);
                if (keep.Count > 4096) keep.Clear();
                noise.Stop();
                if (noise.Elapsed.TotalMilliseconds > 1.0) allocNoisy++;
            }

            TestContext.WriteLine($"  bellek ayıran iş (~{perDecision / 1024} KB/karar): {ms.Count} ölçümün {allocNoisy} tanesi 1 ms'yi aştı");
            Assert.That(late, Is.LessThan(1.0));
            Assert.That(p95, Is.LessThan(1.0));
            Assert.That(late, Is.LessThan(early * 2.0 + 0.1), "karar süresi parça sayısıyla büyüyor");
        }

        [Test]
        public void SkeletonDoors_AreUnresolved_UntilTried_AndTheirSocketsFaceTheFourAxes()
        {
            var source = new SiteStructureSource();
            GrowthEngine engine = source.Growth(SiteTestKit.Seed);
            int shaftDoors = 0, trunkDoors = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                foreach (StructureCell cell in source.GetSite(SiteTestKit.Seed, coord).Cells)
                {
                    for (int p = 0; p < cell.Portals.Count; p++)
                    {
                        CellPortal portal = cell.Portals[p];
                        if (portal.Kind != EdgeState.Door || portal.HasLink) continue;

                        Assert.That(engine.IsUnresolved(portal), $"{cell}: {portal.Socket}");
                        Assert.That(engine.IsLocked(portal, out _), Is.False, "denenmemiş kapı kilitli");
                        Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, cell, p, out _), Is.False);
                        Assert.That(engine.TryGetSocket(cell, p, out GrowthSocket socket, out string problem), problem);
                        Assert.That(socket.IsWall, $"{cell}: {socket}");
                        if (cell.Kind == CellKind.Shaft) shaftDoors++;
                        if (cell.Kind == CellKind.Trunk) trunkDoors++;
                    }
                }
            }

            TestContext.WriteLine($"[-1, 1]²: {shaftDoors} sahanlık kapısı, {trunkDoors} trunk yan kapısı (hepsi çözülmemiş)");
            Assert.That(shaftDoors, Is.GreaterThan(50));
            Assert.That(trunkDoors, Is.GreaterThan(50));
        }
    }
}
