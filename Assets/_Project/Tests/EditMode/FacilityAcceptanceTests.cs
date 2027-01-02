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
    /// Tesis büyümesinin kabulü (DESIGN.md bölüm 18): 10 seed × 500 açılış sahnenin gerçek modül kütüphanesiyle;
    /// katmanlar, dikey bağlantılar, bağlantı kapısının üç sonucu, alan payları, yasak komşuluk, en-boy oranı;
    /// 2000 açılışta tıkanmama, belirlenimcilik, Write/Read ve karar süresi.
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
            var building = new FacilityBuildingMetrics();
            var errors = new List<string>();
            int failures = 0, layeredSeeds = 0, compactSeeds = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, catalog);
                engine.ReportError = e => errors.Add($"seed {seed}: {e}");
                var explorer = new FacilityExplorer(engine);
                explorer.Open(Openings, false);
                errors.AddRange(explorer.Exceptions.Select(e => $"seed {seed}: {e}"));
                failures += engine.TemplateFailures;
                FacilityMetrics m = FacilityMetrics.Measure(engine.Ledger, explorer.Decisions);
                TestContext.WriteLine($"seed {seed}: {m}\n   {m.LayoutText()}");
                if (m.DistinctFloors >= 5 && m.MaxFloorPercent <= 40.0) layeredSeeds++;
                if (m.AspectRatio <= 3.0) compactSeeds++;
                total.Add(m);
                building.Add(FacilityBuildingMetrics.Measure(engine.Ledger));
            }

            TestContext.WriteLine($"TOPLAM ({moduleCount} modül kütüphanede): {total}\n   {total.LayoutText()}");
            TestContext.WriteLine($"   ≥5 kat ve hiçbir kat %40'ı geçmiyor: {layeredSeeds}/10; en-boy ≤ 3: {compactSeeds}/10");
            foreach (KeyValuePair<string, int> r in total.LockReasons.OrderByDescending(r => r.Value).Take(8)) TestContext.WriteLine($"  kilit {r.Value}: {r.Key}");
            TestContext.WriteLine($"   bina: {building}");
            Assert.That(errors, Is.Empty, "hata");
            Assert.That(building.StairToRoom, Is.Zero, "merdiven/şaft kapısının arkasında oda, destek ya da niş");
            Assert.That(building.StairToOther, Is.Zero, "merdiven/şaft kapısının arkasında koridor olmayan parça");
            Assert.That(building.WeakFloorCorridors, Is.Zero, "kesiti, boyu ya da oda yuvası yetmeyen kat koridoru");
            Assert.That(building.NichesOffMain, Is.Zero, "yan koridor ya da oda dışından açılan niş/destek");
            Assert.That(building.LongDeadEnds, Is.Zero, "15 m'den uzun boş çıkmaz");
            Assert.That(building.NarrowFeedsWide, Is.Zero, "dar koridorun beslediği geniş koridor");
            Assert.That(building.SingleExitSectors, Is.Zero, "tek çıkışlı 7+ odalı sektör");
            Assert.That(failures, Is.Zero, "kurulamayan şablon");
            Assert.That(total.Collisions, Is.Zero, "çarpışma");
            Assert.That(total.LockPercent, Is.LessThanOrEqualTo(3.0), "kilit oranı");
            Assert.That(total.SingleDoorPercent, Is.GreaterThanOrEqualTo(70.0), "tek kapılı oda payı");
            Assert.That(total.SmallRoomsOnMain, Is.Zero, "ana koridora doğrudan açılan küçük oda");
            Assert.That(total.EmptyEndPercent, Is.LessThanOrEqualTo(5.0), "boş biten koridor ucu");
            Assert.That(total.AccessUpWithoutCheckpoint, Is.Zero, "kontrol noktasız erişim artışı");
            Assert.That(total.ModulesWrongArea, Is.Zero, "yanlış alanda modül");
            Assert.That(total.ModulesWrongRole, Is.Zero, "yanlış rolde modül");
            Assert.That(total.ModulesOverSectorLimit, Is.Zero, "sektör sınırı (maxPerSite)");

            // Katmanlar ve bağlantılar.
            Assert.That(layeredSeeds, Is.GreaterThanOrEqualTo(8), "≥5 farklı kat ve hiçbir katta sektörlerin %40'ından fazlası yok");
            Assert.That(compactSeeds, Is.GreaterThanOrEqualTo(8), "kuşbakışı en-boy oranı ≤ 3");
            Assert.That(total.VerticalPercent, Is.GreaterThanOrEqualTo(35.0), "dikey sektör bağlantısı payı");
            Assert.That(total.ReconnectPercent, Is.GreaterThanOrEqualTo(10.0), "bağlantı kapısı: geri bağlanma");
            Assert.That(total.DeadEndPercent, Is.InRange(10.0, 25.0), "bağlantı kapısı: çıkmaz");
            Assert.That(total.ForbiddenLinks, Is.Zero, "yasak komşuya bağlantı");
            Assert.That(total.ForbiddenTouching, Is.Zero, "yasak komşuyla değen sektör");
            Assert.That(total.TransitionsNotInTable, Is.Zero, "tabloda olmayan geçiş");

            // Alan payları (bütün seed'ler): her alan %4-45, Eski Tesis en az %0.5. Eski Tesis 500 açılışta her seed'de çıkmaz:
            // payı ardışık 10 seed daha katılarak ölçülür.
            var wide = new FacilityMetrics();
            wide.Add(total);
            for (int seed = 1000; seed < 1010; seed++)
            {
                GrowthEngine engine = Engine(seed, catalog);
                var explorer = new FacilityExplorer(engine);
                explorer.Open(Openings, false);
                wide.Add(FacilityMetrics.Measure(engine.Ledger, explorer.Decisions));
            }

            foreach (FacilityArea area in FacilityCatalog.Default.Areas)
            {
                double share = (area.Id == FacilityCatalog.EskiTesis ? wide : total).AreaPercent(area.Id);
                if (area.Id == FacilityCatalog.EskiTesis) Assert.That(share, Is.GreaterThanOrEqualTo(0.5), area.Name);
                else Assert.That(share, Is.InRange(4.0, 45.0), area.Name);
            }
        }

        // Dünya hiç tıkanmaz: 10 seed'in hiçbirinde 2000 açılıştan önce kapı bitmez; sonunda açılabilir bir bağlantı kalır.
        [Test]
        public void TenSeeds_2000Openings_NeverBlock()
        {
            foreach (int seed in Seeds)
            {
                var explorer = new FacilityExplorer(Engine(seed, null));
                explorer.Open(2000, true);
                Assert.That(explorer.Decisions.Count, Is.EqualTo(2000), $"seed {seed}: kapı bitti");
                Assert.That(explorer.AnyUnopened(DoorRole.SectorLink) || explorer.AnyUnopened(DoorRole.SectorEntrance) ||
                    explorer.AnyUnopened(DoorRole.LinkStair), $"seed {seed}: açılabilir bağlantı kalmadı");
            }
        }

        // Sektörler 8 m'lik kat ızgarasında; iniş verisi uyar; dikey bağlantılarda merdiven 1-3, kare şaft 4-8 kat ve kare.
        [Test]
        public void SectorsSitOnTheFloorGrid_AndVerticalLinksFollowTheirTypes()
        {
            int stairs = 0, shafts = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Engine(seed, null);
                new FacilityExplorer(engine).Open(Openings, false);
                FacilityState state = engine.Ledger.Facility;
                foreach (FacilitySector s in state.Sectors)
                {
                    Assert.That(s.Plan.OriginY % 128, Is.Zero, $"{s}: kat ızgarası");
                    Assert.That(s.Plan.Landing, Is.EqualTo(state.Catalog.LandingFor(s.Area.Id, s.Plan.Rooms, 0, out _)), s.ToString());
                }

                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != FacilityPieceKind.Stair) continue;
                    if (info.GrownFrom != DoorRole.LinkStair || piece.Shape is not StairwellGrowthShape stair) continue;

                    int floors = stair.Flights / 2;
                    if (info.Link == FacilityLinkKind.Shaft)
                    {
                        shafts++;
                        Assert.That(stair.Width, Is.EqualTo(stair.Length), "kare şaft");
                        Assert.That(floors, Is.InRange(4, 8), "şaftın kat sayısı");
                    }
                    else
                    {
                        stairs++;
                        Assert.That(floors, Is.InRange(1, 4), "merdivenin kat sayısı (geri bağlanmada 4'e kadar)");
                    }
                }
            }

            TestContext.WriteLine($"dikey bağlantı merdiveni {stairs}, kare şaft {shafts}");
            Assert.That(stairs, Is.GreaterThan(0));
            Assert.That(shafts, Is.GreaterThan(0));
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
            Assert.That(read.Facility.OpenLinkCount, Is.EqualTo(a.Ledger.Facility.OpenLinkCount));

            // Okunan kayıtla devam etmek aynı kararları verir.
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            var resumed = new GrowthEngine(2024, source, a.Catalog, ledger: read);
            new FacilityExplorer(resumed).Open(100, true);
            new FacilityExplorer(a).Open(100, true);
            Assert.That(Text(resumed.Ledger), Is.EqualTo(Text(a.Ledger)));
        }

        // Ortalama karar ≤ 0.2 ms; en uzun açılış karesi ≤ 4 ms. Kararlar belirlenimci olduğundan her seed iki kez gezilir ve
        // her kararın iki süresinden küçüğü alınır: gerçek iş iki ölçümde de görünür, makinenin anlık duraklaması (GC, işletim
        // sistemi) aynı karara iki kez denk gelmez. Ham en uzun süre de raporlanır.
        [Test]
        public void DecisionTime_AverageAndOpeningFrame()
        {
            var times = new List<double>();
            var steady = new List<double>();
            int collected = 0;
            foreach (int seed in Seeds)
            {
                FacilityExplorer first = Run(seed), second = Run(seed);
                Assert.That(second.Decisions.Count, Is.EqualTo(first.Decisions.Count));
                for (int i = 20; i < first.Decisions.Count; i++)
                {
                    double a = first.Decisions[i].Milliseconds, b = second.Decisions[i].Milliseconds;
                    times.Add(a);
                    if (first.Details[i].Collected) collected++;
                    steady.Add(System.Math.Min(a, b));
                }
            }

            double average = times.Average(), steadyMax = steady.Max();
            times.Sort();
            double p99 = times[(int)(times.Count * 0.99)], max = times[times.Count - 1];
            TestContext.WriteLine($"{times.Count} karar: ortalama {average:F3} ms, %99 {p99:F3} ms, ham en uzun {max:F2} ms " +
                $"(4 ms'yi aşan {times.Count(t => t > 4.0)}, GC'li karar {collected}); iki ölçümün küçüğüyle en uzun {steadyMax:F2} ms");
            Assert.That(average, Is.LessThanOrEqualTo(0.2), "ortalama karar");
            Assert.That(steadyMax, Is.LessThanOrEqualTo(4.0), "en uzun açılış karesi");
        }

        private static FacilityExplorer Run(int seed)
        {
            GrowthEngine engine = Engine(seed, null);
            engine.WarmUp();
            var explorer = new FacilityExplorer(engine);
            explorer.Open(Openings, false);
            return explorer;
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
