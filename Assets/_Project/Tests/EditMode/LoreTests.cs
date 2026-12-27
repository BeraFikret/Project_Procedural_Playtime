using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.World;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Bölge haritası (DepartmentMap), lore verisi ve kural satırları.</summary>
    public class LoreTests
    {
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };
        private static LoreCatalog Lore => LoreCatalog.Default;

        [Test]
        public void DefaultCatalog_IsValid_AndNamesEveryIdOnce()
        {
            Assert.That(Lore.Layers.Count, Is.EqualTo(3));
            Assert.That(Lore.Groups.Count, Is.EqualTo(10));
            Assert.That(Lore.Departments.Count, Is.EqualTo(17));
            Assert.That(Lore.Rules.Count, Is.EqualTo(9), "kural 1-8 (7 iki satır)");
            Assert.That(Lore.IsRegionId("laboratuvarlar") && Lore.IsRegionId("kisitli") && Lore.IsRegionId("teknik"));
            Assert.That(Lore.IsRegionId("module-test"), Is.False);
            Assert.That(() => Lore.WithRules(Lore.Rules.Concat(new[] { Lore.Rules[0] })), Throws.ArgumentException, "tekrar eden kural kimliği");
        }

        [Test]
        public void Map_IsDeterministic_SpawnIsYonetim_AndNoGroupIsInTheWrongLayer()
        {
            int samples = 0, wrong = 0, spawnWrong = 0, edgeWrong = 0;
            var perLayer = new int[Lore.Layers.Count];
            foreach (int seed in Seeds)
            {
                var map = new DepartmentMap(seed, Lore);
                var again = new DepartmentMap(seed, Lore);
                for (int x = -2000; x <= 2000; x += 137)
                {
                    for (int z = -2000; z <= 2000; z += 151)
                    {
                        for (int depth = 0; depth <= 3000; depth += 23)
                        {
                            RegionLabel a = map.Label(x, -depth, z), b = again.Label(x, -depth, z);
                            Assert.That((b.LayerIndex, b.GroupIndex, b.DepartmentIndex), Is.EqualTo((a.LayerIndex, a.GroupIndex, a.DepartmentIndex)));
                            samples++;
                            perLayer[a.LayerIndex]++;
                            if (!a.Group.IsInLayer(a.Layer.Id) || !a.Group.Allows(a.Layer.Id, depth) || a.Department.GroupId != a.Group.Id) wrong++;

                            // Katman sınırı en çok ±16 m oynar.
                            int nominal = Lore.Layers.Count - 1;
                            for (int i = 0; i < Lore.Layers.Count - 1; i++)
                            {
                                if (depth < Lore.Layers[i].BottomMeters - DepartmentMap.EdgeJitterMeters) { nominal = i; break; }
                                if (depth < Lore.Layers[i].BottomMeters + DepartmentMap.EdgeJitterMeters) { nominal = -1; break; }
                            }

                            if (nominal >= 0 && a.LayerIndex != nominal) edgeWrong++;
                        }
                    }
                }

                for (int r = 0; r <= 120; r += 20)
                {
                    RegionLabel s = map.Label(r * 0.7, -5, r * 0.7);
                    if (s.Group.Id != "yonetim") spawnWrong++;
                }
            }

            TestContext.WriteLine($"{samples} nokta: katmanlar {string.Join(", ", perLayer)}; yanlış katmanda grup {wrong}, " +
                                  $"sınır dışı katman {edgeWrong}, spawn'da Yönetim olmayan {spawnWrong}");
            Assert.That(wrong, Is.Zero, "yanlış katmanda grup");
            Assert.That(edgeWrong, Is.Zero, "katman sınırı ±16 m'den fazla oynuyor");
            Assert.That(spawnWrong, Is.Zero, "spawn çevresi Yönetim değil");
        }

        [Test]
        public void Map_GroupsAppear_OzelProjelerOnlyBelow900m()
        {
            var counts = new Dictionary<string, int>();
            int shallowOzel = 0;
            var map = new DepartmentMap(12345, Lore);
            for (int x = -4000; x <= 4000; x += 97)
            {
                for (int z = -4000; z <= 4000; z += 389)
                {
                    for (int depth = 0; depth <= 3000; depth += 31)
                    {
                        RegionLabel a = map.Label(x, -depth, z);
                        counts.TryGetValue(a.Group.Id, out int n);
                        counts[a.Group.Id] = n + 1;
                        if (a.Group.Id == "ozel_projeler" && depth < 900) shallowOzel++;
                    }
                }
            }

            TestContext.WriteLine(string.Join(", ", counts.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}")));
            Assert.That(counts.Count, Is.EqualTo(Lore.Groups.Count), "her grup bir yerde görünmeli");
            Assert.That(shallowOzel, Is.Zero);
        }

        // Kabul: komşu departman hücrelerinin en az %60'ı aynı grupta (ilgili departmanlar kümelenir).
        [Test]
        public void NeighbouringDepartmentCells_MostlyShareAGroup()
        {
            long pairs = 0, same = 0, sameLayer = 0, sameLayerSame = 0;
            foreach (int seed in Seeds)
            {
                var map = new DepartmentMap(seed, Lore);
                for (int i = -8; i < 8; i++)
                {
                    for (int k = -8; k < 8; k++)
                    {
                        for (int j = -47; j < 0; j++)
                        {
                            RegionLabel a = SiteLabel(map, i, j, k);
                            foreach ((int di, int dj, int dk) in new[] { (1, 0, 0), (0, 1, 0), (0, 0, 1) })
                            {
                                if (j + dj >= 0) continue;

                                RegionLabel b = SiteLabel(map, i + di, j + dj, k + dk);
                                pairs++;
                                if (a.GroupIndex == b.GroupIndex) same++;
                                if (a.LayerIndex != b.LayerIndex) continue;

                                sameLayer++;
                                if (a.GroupIndex == b.GroupIndex) sameLayerSame++;
                            }
                        }
                    }
                }
            }

            double ratio = same / (double)pairs;
            TestContext.WriteLine($"{pairs} komşu departman hücresi çifti: aynı grupta %{100.0 * ratio:F1}; " +
                                  $"aynı katmandakiler arasında %{100.0 * sameLayerSame / sameLayer:F1}");
            Assert.That(ratio, Is.GreaterThanOrEqualTo(0.60));
        }

        private static RegionLabel SiteLabel(DepartmentMap map, int i, int j, int k)
        {
            map.DepartmentSite(i, j, k, out double x, out double y, out double z);
            return map.Label(x, y, z);
        }

        [Test]
        public void Rules_Multiply_Forbid_PreferFirst_AndRelaxSoTheListIsNeverEmpty()
        {
            GrowthCatalog catalog = GrowthCatalog.Default;
            var baseRules = GrowthRuleTable.CreateDefault(catalog);
            var rules = new LoreGrowthRules(baseRules, catalog, Lore);
            var output = new List<GrowthWeight>();
            var expected = new List<GrowthWeight>();
            IGrowthTemplate corridor = Template(GrowthTemplates.Corridor), large = Template(GrowthTemplates.LargeRoom);

            // Kural 5: Yönetim'de küçük oda x3, öbürleri değişmez.
            GrowthQuery yonetim = Query("yonetim", "idare", 10, "corridor", ParentAt("yonetim", "idare"));
            baseRules.GetWeights(yonetim, expected);
            rules.GetWeights(yonetim, output);
            Assert.That(rules.Applied.Select(r => r.Id), Has.Member("5-ofis"));
            Assert.That(Weight(output, GrowthTemplates.SmallRoom), Is.EqualTo(Weight(expected, GrowthTemplates.SmallRoom) * 3000));
            Assert.That(Weight(output, GrowthTemplates.Corridor), Is.EqualTo(Weight(expected, GrowthTemplates.Corridor) * 1000));

            // Kural 1: grup değişiyor → kısa koridor önce; kural 2: erişim artıyor → not.
            GrowthQuery change = Query("arastirma", "laboratuvarlar", 200, "corridor", ParentAt("yonetim", "idare"));
            rules.GetWeights(change, output);
            Assert.That(output.Single(w => w.TemplateId == GrowthTemplates.ShortCorridor).Preferred, Is.GreaterThan(0));
            Assert.That(rules.Applied.Select(r => r.Id), Is.SupersetOf(new[] { "1-gecis", "2-kontrollu" }));

            // Kural 3: art arda üç geçit → koridor/kavşak yasak (kısa koridorun "önce dene"sini de ezer).
            GrowthQuery streak = Query("arastirma", "laboratuvarlar", 200, "corridor", ParentAt("yonetim", "idare"), corridor, corridor, Template(GrowthTemplates.Junction));
            rules.GetWeights(streak, output);
            foreach (GrowthWeight w in output.Where(w => Template(w.TemplateId).Tag is GrowthTemplates.CorridorTag or GrowthTemplates.JunctionTag))
            {
                Assert.That((w.Weight, w.Preferred), Is.EqualTo((0, 0)), w.TemplateId);
            }

            // Kural 4 ve 6: Test Alanı'nda büyük oda x3, ama yolun son 4 parçasında büyük oda varsa yasak.
            GrowthQuery test = Query("arastirma", "test_alani", 400, "room", ParentAt("arastirma", "test_alani"), corridor);
            baseRules.GetWeights(test, expected);
            rules.GetWeights(test, output);
            Assert.That(Weight(output, GrowthTemplates.LargeRoom), Is.EqualTo(Weight(expected, GrowthTemplates.LargeRoom) * 3000));
            GrowthQuery afterLarge = Query("arastirma", "test_alani", 400, "corridor", ParentAt("arastirma", "test_alani"), corridor, large);
            rules.GetWeights(afterLarge, output);
            Assert.That(Weight(output, GrowthTemplates.LargeRoom), Is.Zero);

            // Kural 7: Eski Tesis'te koridor x2, büyük oda x0.3.
            GrowthQuery eski = Query("eski_laboratuvar", "eski_laboratuvar_dep", 2500, "room", ParentAt("eski_laboratuvar", "eski_laboratuvar_dep"));
            baseRules.GetWeights(eski, expected);
            rules.GetWeights(eski, output);
            Assert.That(Weight(output, GrowthTemplates.Corridor), Is.EqualTo(Weight(expected, GrowthTemplates.Corridor) * 2000));
            Assert.That(Weight(output, GrowthTemplates.LargeRoom), Is.EqualTo(Weight(expected, GrowthTemplates.LargeRoom) * 300));

            // Hepsi yasak: en düşük öncelikli yasak gevşer, liste boş kalmaz.
            var forbidAll = new LoreRule("hepsi-yasak", LoreCondition.Always, LoreEffect.Forbid, new[] { GrowthRule.Any }, "deneme", priority: -5);
            var strict = new LoreGrowthRules(baseRules, catalog, Lore.WithRules(Lore.Rules.Concat(new[] { forbidAll })));
            strict.GetWeights(yonetim, output);
            Assert.That(output.Sum(w => w.Weight), Is.GreaterThan(0), "liste boş kaldı");
            Assert.That(strict.Relaxed.Select(r => r.Id), Has.Member("hepsi-yasak"));
        }

        // Kabul: veriyle eklenen bir kural (Inspector satırı gibi) kod değişmeden sonucu değiştirir.
        [Test]
        public void ARuleAddedOnlyAsData_ChangesTheResult()
        {
            var row = new LoreRuleData
            {
                id = "deneme-orta-oda-yok", reason = "Deneme: orta oda hiç gelmesin.", effect = LoreEffect.Forbid,
                targets = new[] { GrowthTemplates.MediumRoom }, priority = 10,
            };
            LoreCatalog withRow = Lore.WithRules(Lore.Rules.Concat(new[] { row.ToRule() }));
            var plain = new GrowthRun(12345);
            var changed = new GrowthRun(12345, lore: withRow);
            plain.Open(300);
            changed.Open(300);
            int mediumBefore = plain.Engine.Ledger.Pieces.Count(p => p.Template.Id == GrowthTemplates.MediumRoom);
            int mediumAfter = changed.Engine.Ledger.Pieces.Count(p => p.Template.Id == GrowthTemplates.MediumRoom);
            TestContext.WriteLine($"orta oda: kuralsız {mediumBefore}, veri satırıyla {mediumAfter}");
            Assert.That(mediumBefore, Is.GreaterThan(0));
            Assert.That(mediumAfter, Is.Zero);
            Assert.That(Text(changed.Engine.Ledger), Is.Not.EqualTo(Text(plain.Engine.Ledger)));
        }

        [Test]
        public void LoreAsset_RoundTripsTheDefaultData()
        {
            var asset = UnityEngine.ScriptableObject.CreateInstance<LoreAsset>();
            try
            {
                asset.Fill(Lore);
                Assert.That(asset.TryBuildCatalog(out LoreCatalog built, out List<string> errors), string.Join("\n", errors));
                Assert.That(built.Layers.Select(l => (l.Id, l.TopMeters, l.BottomMeters, l.Access, l.AccessAt(1000))),
                    Is.EqualTo(Lore.Layers.Select(l => (l.Id, l.TopMeters, l.BottomMeters, l.Access, l.AccessAt(1000)))));
                Assert.That(built.Groups.Select(g => (g.Id, g.Weight, g.MinDepthMeters)), Is.EqualTo(Lore.Groups.Select(g => (g.Id, g.Weight, g.MinDepthMeters))));
                Assert.That(built.Rules.Select(r => (r.Id, r.Effect, r.FactorPerMille, r.Priority)),
                    Is.EqualTo(Lore.Rules.Select(r => (r.Id, r.Effect, r.FactorPerMille, r.Priority))));
                var map = new DepartmentMap(5, Lore);
                var builtMap = new DepartmentMap(5, built);
                for (int d = 0; d < 3000; d += 37)
                {
                    Assert.That(builtMap.Label(300, -d, -700).DepartmentIndex, Is.EqualTo(map.Label(300, -d, -700).DepartmentIndex));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }

        private static IGrowthTemplate Template(string id)
        {
            Assert.That(GrowthCatalog.Default.TryGet(id, out IGrowthTemplate t), id);
            return t;
        }

        private static long Weight(List<GrowthWeight> list, string id) => list.Where(w => w.TemplateId == id).Sum(w => (long)w.Weight);

        private static RegionLabel ParentAt(string group, string department) => Label(group, department, 0);

        private static RegionLabel Label(string group, string department, int depth)
        {
            int g = Lore.GroupIndexOf(group);
            int d = Enumerable.Range(0, Lore.Departments.Count).First(i => Lore.Departments[i].Id == department);
            int layer = Enumerable.Range(0, Lore.Layers.Count).First(i => Lore.Groups[g].IsInLayer(Lore.Layers[i].Id));
            if (group == "personel" && depth >= 150) layer = 1;
            return new RegionLabel(Lore, layer, g, d, Lore.Layers[layer].AccessAt(depth));
        }

        private static GrowthQuery Query(string group, string department, int depth, string parentTag, RegionLabel parent,
            params IGrowthTemplate[] path) =>
            new GrowthQuery(depth, parentTag, "door", Label(group, department, depth), parent, path.Length, path);
    }
}
