using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Tesis yerleşiminin kabulü (DESIGN.md bölüm 18): 10 seed × 500 açılış sahnenin gerçek modül kütüphanesiyle;
    /// iniş kuralları, belirlenimcilik, Write/Read, dünyanın bitmemesi ve karar süresi.
    /// </summary>
    public class FacilityAcceptanceTests
    {
        private const int Openings = 500;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        [Test]
        public void TenSeeds_500Openings_LayoutCriteriaHold()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out int moduleCount);
            var total = new FacilityMetrics();
            var errors = new List<string>();
            int failures = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, catalog);
                engine.ReportError = e => errors.Add($"seed {seed}: {e}");
                var explorer = new FacilityExplorer(engine);
                explorer.Open(Openings, false);
                errors.AddRange(explorer.Exceptions.Select(e => $"seed {seed}: {e}"));
                failures += engine.TemplateFailures;
                FacilityMetrics m = FacilityMetrics.Measure(engine.Ledger, explorer.Decisions);
                TestContext.WriteLine($"seed {seed}: {m}");
                Add(total, m);
            }

            TestContext.WriteLine($"TOPLAM ({moduleCount} modül kütüphanede): {total}");
            foreach (KeyValuePair<string, int> r in total.LockReasons.OrderByDescending(r => r.Value).Take(8)) TestContext.WriteLine($"  kilit {r.Value}: {r.Key}");
            Assert.That(errors, Is.Empty, "hata");
            Assert.That(failures, Is.Zero, "kurulamayan şablon");
            Assert.That(total.Collisions, Is.Zero, "çarpışma");
            Assert.That(total.LockPercent, Is.LessThanOrEqualTo(3.0), "kilit oranı");
            Assert.That(total.SingleDoorPercent, Is.GreaterThanOrEqualTo(75.0), "tek kapılı oda payı");
            Assert.That(total.SmallRoomsOnMain, Is.Zero, "ana koridora doğrudan açılan küçük oda");
            Assert.That(total.EmptyEndPercent, Is.LessThanOrEqualTo(5.0), "boş biten koridor ucu");
            Assert.That(total.AccessUpWithoutCheckpoint, Is.Zero, "kontrol noktasız erişim artışı");
            Assert.That(total.ModulesWrongArea, Is.Zero, "yanlış alanda modül");
            Assert.That(total.ModulesWrongRole, Is.Zero, "yanlış rolde modül");
            Assert.That(total.ModulesOverSectorLimit, Is.Zero, "sektör sınırı (maxPerSite)");
        }

        // Dünya hiç bitmez: 2000 açılıştan sonra açılabilir bir sektör bağlantısı (ya da ucundaki sektör girişi) vardır.
        [Test]
        public void After2000Openings_AnOpenableSectorLinkRemains()
        {
            foreach (int seed in new[] { 12345, 0 })
            {
                var explorer = new FacilityExplorer(Engine(seed, null));
                explorer.Open(2000, true);
                Assert.That(explorer.Decisions.Count, Is.EqualTo(2000), $"seed {seed}: kapı bitti");
                Assert.That(explorer.AnyUnopened(DoorRole.SectorLink) || explorer.AnyUnopened(DoorRole.SectorEntrance), $"seed {seed}");
            }
        }

        // Kabul: 20+ odalı laboratuvar kare şaft, 20+ odalı yetimhane merdiven alır (kayıttaki sektörler ve merdivenler).
        [Test]
        public void BigLaboratoriesGetASquareShaft_BigOrphanagesGetStairs()
        {
            int labs = 0, orphanages = 0, shafts = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, null);
                new FacilityExplorer(engine).Open(Openings, false);
                FacilityState state = engine.Ledger.Facility;
                foreach (FacilitySector s in state.Sectors)
                {
                    LandingKind want = state.Catalog.LandingFor(s.Area.Id, s.Plan.Rooms, 0, out _);
                    Assert.That(s.Plan.Landing, Is.EqualTo(want), s.ToString());
                    if (s.Plan.Rooms < 20) continue;
                    if (s.Area.Id == FacilityCatalog.Laboratuvar) { labs++; Assert.That(s.Plan.Landing, Is.EqualTo(LandingKind.SquareShaft)); }
                    if (s.Area.Id == FacilityCatalog.Yetimhane) { orphanages++; Assert.That(s.Plan.Landing, Is.EqualTo(LandingKind.Stairs)); }
                }

                // Kurulan merdivenler: kare şaftın genişliği boyuna eşittir ve her kata iner.
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != FacilityPieceKind.Stair) continue;
                    if (!state.TryGetSector(info.Sector, out FacilitySector sector) || piece.Shape is not StairwellGrowthShape stair) continue;

                    bool square = sector.Plan.Landing == LandingKind.SquareShaft && info.GrownFrom == DoorRole.Stair;
                    if (square)
                    {
                        shafts++;
                        Assert.That(stair.Width, Is.EqualTo(stair.Length), "kare şaft");
                        Assert.That(stair.Flights, Is.EqualTo(2 * (sector.Plan.Floors - 1)), "her kata iner");
                    }
                }
            }

            TestContext.WriteLine($"20+ odalı laboratuvar {labs}, yetimhane {orphanages}; kurulan kare şaft {shafts}");
            Assert.That(labs, Is.GreaterThan(0));
            Assert.That(orphanages, Is.GreaterThan(0));
        }

        [Test]
        public void SameSeedAndOrder_GiveTheSameLedger_AndWriteReadGivesTheSameWorld()
        {
            GrowthEngine a = Engine(2024, null), b = Engine(2024, null);
            new FacilityExplorer(a).Open(400, false);
            new FacilityExplorer(b).Open(400, false);
            string text = Text(a.Ledger);
            Assert.That(Text(b.Ledger), Is.EqualTo(text));

            WorldLedger read = WorldLedger.Read(new StringReader(text), a.Catalog, a.Ledger.Facility.Catalog);
            Assert.That(Text(read), Is.EqualTo(text));
            Assert.That(read.Pieces.Select(p => (p.Template.Id, p.Bounds.Min.X, p.Bounds.Min.Y, p.Bounds.Min.Z)),
                Is.EqualTo(a.Ledger.Pieces.Select(p => (p.Template.Id, p.Bounds.Min.X, p.Bounds.Min.Y, p.Bounds.Min.Z))));
            Assert.That(read.Facility.Sectors.Select(s => s.Plan.ToText()), Is.EqualTo(a.Ledger.Facility.Sectors.Select(s => s.Plan.ToText())));
            Assert.That(read.Facility.ParcelCount, Is.EqualTo(a.Ledger.Facility.ParcelCount));

            // Okunan kayıtla devam etmek aynı kararları verir.
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            var resumed = new GrowthEngine(2024, source, a.Catalog, ledger: read);
            new FacilityExplorer(resumed).Open(100, true);
            new FacilityExplorer(a).Open(100, true);
            Assert.That(Text(resumed.Ledger), Is.EqualTo(Text(a.Ledger)));
        }

        [Test]
        public void DecisionTime_AverageAndOpeningFrame()
        {
            var times = new List<double>();
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, null);
                engine.WarmUp();
                var explorer = new FacilityExplorer(engine);
                explorer.Open(Openings, false);
                times.AddRange(explorer.Decisions.Skip(20).Select(d => d.Milliseconds));
            }

            times.Sort();
            double average = times.Average(), p99 = times[(int)(times.Count * 0.99)], max = times[times.Count - 1];
            TestContext.WriteLine($"{times.Count} karar: ortalama {average:F3} ms, %99 {p99:F3} ms, en uzun {max:F2} ms, 2 ms'yi aşan {times.Count(t => t > 2.0)}");
            Assert.That(average, Is.LessThanOrEqualTo(0.15), "ortalama karar");
            Assert.That(p99, Is.LessThanOrEqualTo(2.0), "açılış karesi (%99)");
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

        private static void Add(FacilityMetrics t, FacilityMetrics m)
        {
            t.Decisions += m.Decisions; t.Locks += m.Locks; t.Rooms += m.Rooms; t.SingleDoorRooms += m.SingleDoorRooms;
            t.SmallRoomsOnMain += m.SmallRoomsOnMain; t.CorridorEnds += m.CorridorEnds; t.EmptyCorridorEnds += m.EmptyCorridorEnds;
            t.Sectors += m.Sectors; t.LoopSectors += m.LoopSectors; t.AccessUpWithoutCheckpoint += m.AccessUpWithoutCheckpoint;
            t.Checkpoints += m.Checkpoints; t.ModulesWrongArea += m.ModulesWrongArea; t.ModulesWrongRole += m.ModulesWrongRole;
            t.ModulesOverSectorLimit += m.ModulesOverSectorLimit; t.Modules += m.Modules; t.Collisions += m.Collisions;
            foreach (KeyValuePair<string, int> r in m.LockReasons)
            {
                t.LockReasons.TryGetValue(r.Key, out int n);
                t.LockReasons[r.Key] = n + r.Value;
            }
        }
    }
}
