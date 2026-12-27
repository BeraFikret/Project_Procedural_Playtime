using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.World;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Tesis verisi (alanlar, iniş kuralları, bağlantı türleri), kural satırları ve LoreAsset.</summary>
    public class LoreTests
    {
        private static LoreCatalog Lore => LoreCatalog.Default;
        private static FacilityCatalog Facility => FacilityCatalog.Default;

        [Test]
        public void DefaultCatalog_IsValid_AndRejectsBadRows()
        {
            Assert.That(Lore.Rules.Count, Is.EqualTo(8), "kural 2-9 (1 kaldırıldı)");
            Assert.That(() => Lore.WithRules(Lore.Rules.Concat(new[] { Lore.Rules[0] })), Throws.ArgumentException, "tekrar eden kural kimliği");
            var unknown = new LoreRule("bilinmeyen", new LoreCondition { Areas = new[] { "yok_boyle_alan" } }, LoreEffect.Note, null, "deneme");
            Assert.That(LoreCatalog.TryCreate(Lore.Rules.Concat(new[] { unknown }), 3000, Facility, out _, out List<string> errors), Is.False);
            Assert.That(errors.Single(), Does.Contain("bilinmeyen alan"));
        }

        [Test]
        public void DefaultAreas_FollowTheDesign()
        {
            Assert.That(Facility.Areas.Select(a => (a.Id, a.Access)), Is.EqualTo(new[]
            {
                (FacilityCatalog.HalkaAcik, 0), (FacilityCatalog.Yetimhane, 0), (FacilityCatalog.Personel, 1), (FacilityCatalog.Teknik, 1),
                (FacilityCatalog.Laboratuvar, 2), (FacilityCatalog.Gizli, 3), (FacilityCatalog.EskiTesis, 3),
            }));
            string[] Neighbours(string id) => Facility.Area(id).Neighbours.Select(n => n.AreaId).ToArray();
            Assert.That(Neighbours(FacilityCatalog.HalkaAcik), Is.EquivalentTo(new[] { FacilityCatalog.Yetimhane, FacilityCatalog.Personel }));
            Assert.That(Neighbours(FacilityCatalog.Personel), Is.EquivalentTo(new[]
                { FacilityCatalog.HalkaAcik, FacilityCatalog.Yetimhane, FacilityCatalog.Laboratuvar, FacilityCatalog.Teknik }));
            Assert.That(Neighbours(FacilityCatalog.Gizli), Is.EquivalentTo(new[]
                { FacilityCatalog.Laboratuvar, FacilityCatalog.Teknik, FacilityCatalog.EskiTesis }));
            Assert.That(Facility.Area(FacilityCatalog.EskiTesis).OnlyBelow);
            Assert.That(Facility.StartAreaId, Is.EqualTo(FacilityCatalog.HalkaAcik));

            // Bilinmeyen komşu: Türkçe hata.
            var bad = new FacilityArea("bozuk", "Bozuk", 0, 0, 4, 8, 0, new[] { new FacilityAreaLink("yok", 1) });
            Assert.That(FacilityCatalog.TryCreate(Facility.Areas.Concat(new[] { bad }), Facility.Sizes, Facility.LinkTypes, Facility.LandingRules,
                Facility.StartAreaId, out _, out List<string> errors), Is.False);
            Assert.That(string.Join("\n", errors), Does.Contain("komşu alan yok"));
        }

        // Kabul: 20+ odalı laboratuvar kare şaft, 20+ odalı yetimhane merdiven; sonuç yalnızca veri değişince değişir.
        [Test]
        public void LandingRules_AreData_AndOnlyTheDataChangesTheResult()
        {
            Assert.That(Facility.LandingFor(FacilityCatalog.Laboratuvar, 24, 0, out LandingRule lab), Is.EqualTo(LandingKind.SquareShaft));
            Assert.That(lab.Id, Is.EqualTo("kisitli-saft"));
            Assert.That(Facility.LandingFor(FacilityCatalog.Yetimhane, 24, 0, out _), Is.EqualTo(LandingKind.Stairs));
            Assert.That(Facility.LandingFor(FacilityCatalog.Gizli, 12, 0, out _), Is.EqualTo(LandingKind.Stairs));
            Assert.That(Facility.LandingFor(FacilityCatalog.Personel, 8, 0, out _), Is.EqualTo(LandingKind.None));
            Assert.That(Facility.LandingFor(FacilityCatalog.Laboratuvar, 24, 1, out _), Is.EqualTo(LandingKind.None), "şaft bütün katlara iner");

            // Laboratuvar satırı merdivene çevrilince sonuç değişir; başka hiçbir şey değişmez.
            var rows = Facility.LandingRules.Select(r => r.Id == "kisitli-saft"
                ? new LandingRule(r.Id, r.Areas, r.MinRooms, r.MaxRooms, LandingKind.Stairs, r.Reason, r.MinFloor, r.MaxFloor) : r).ToList();
            var changed = new FacilityCatalog(Facility.Areas, Facility.Sizes, Facility.LinkTypes, rows, Facility.StartAreaId);
            Assert.That(changed.LandingFor(FacilityCatalog.Laboratuvar, 24, 0, out _), Is.EqualTo(LandingKind.Stairs));
            Assert.That(changed.LandingFor(FacilityCatalog.Yetimhane, 24, 0, out _), Is.EqualTo(LandingKind.Stairs));
        }

        [Test]
        public void Rules_Multiply_Note_AndRelaxSoTheListIsNeverEmpty()
        {
            GrowthCatalog catalog = GrowthCatalog.Facility;
            var baseRules = GrowthRuleTable.CreateDefault(catalog);
            var rules = new LoreGrowthRules(baseRules, catalog, Lore);
            var list = new List<GrowthWeight> { new GrowthWeight(FacilityTemplates.Room, LoreRule.PerMille), new GrowthWeight(FacilityTemplates.Alcove, LoreRule.PerMille) };

            // Kural 5: halka açık alanda oda kapısı → gri oda x3.
            rules.Apply(Query(FacilityCatalog.HalkaAcik, 0, FacilityCatalog.HalkaAcik, 0, "R"), list);
            Assert.That(rules.Applied.Select(r => r.Id), Has.Member("5-ofis"));
            // Çıkış ağırlıkları binde ölçeklidir: oran önemlidir.
            long room = list.Single(w => w.TemplateId == FacilityTemplates.Room).Weight;
            long alcove = list.Single(w => w.TemplateId == FacilityTemplates.Alcove).Weight;
            Assert.That(room, Is.EqualTo(3 * alcove));

            // Kural 2: erişim artıyor → kontrol noktası notu.
            var link = new List<GrowthWeight>();
            rules.Apply(Query(FacilityCatalog.Laboratuvar, 2, FacilityCatalog.Personel, 1, "K"), link);
            Assert.That(rules.Applied.Single(r => r.Id == "2-kontrollu").Mark, Is.EqualTo("kontrol noktası"));

            // Hepsi yasak: yasak gevşer, liste boş kalmaz.
            var forbidAll = new LoreRule("hepsi-yasak", LoreCondition.Always, LoreEffect.Forbid, new[] { GrowthRule.Any }, "deneme", priority: -5);
            var strict = new LoreGrowthRules(baseRules, catalog, Lore.WithRules(Lore.Rules.Concat(new[] { forbidAll })));
            var output = new List<GrowthWeight> { new GrowthWeight(FacilityTemplates.Room, LoreRule.PerMille) };
            strict.Apply(Query(FacilityCatalog.Personel, 1, FacilityCatalog.Personel, 1, "R"), output);
            Assert.That(output.Sum(w => w.Weight), Is.GreaterThan(0), "liste boş kaldı");
            Assert.That(strict.Relaxed.Select(r => r.Id), Has.Member("hepsi-yasak"));
        }

        // Kabul: veriyle eklenen bir kural (Inspector satırı gibi) kod değişmeden sonucu değiştirir.
        [Test]
        public void ARuleAddedOnlyAsData_ChangesTheResult()
        {
            var row = new LoreRuleData
            {
                id = "deneme-nis-once", reason = "Deneme: oda kapılarının arkasında önce niş.", effect = LoreEffect.PreferFirst,
                targets = new[] { FacilityTemplates.Alcove }, roles = new[] { "R" }, priority = 10,
            };
            LoreCatalog withRow = Lore.WithRules(Lore.Rules.Concat(new[] { row.ToRule() }));
            WorldLedger plain = Run(12345, null), changed = Run(12345, withRow);
            int Alcoves(WorldLedger l) => l.Pieces.Count(p => p.Template.Id == FacilityTemplates.Alcove);
            TestContext.WriteLine($"niş: kuralsız {Alcoves(plain)}, veri satırıyla {Alcoves(changed)}");
            Assert.That(Alcoves(changed), Is.GreaterThan(Alcoves(plain) + 20));
            Assert.That(Text(changed), Is.Not.EqualTo(Text(plain)));
        }

        [Test]
        public void LoreAsset_RoundTripsTheDefaultData()
        {
            var asset = UnityEngine.ScriptableObject.CreateInstance<LoreAsset>();
            try
            {
                asset.Fill(Lore, Facility);
                Assert.That(asset.TryBuildFacility(out FacilityCatalog facility, out List<string> errors), string.Join("\n", errors));
                Assert.That(asset.TryBuildCatalog(out LoreCatalog built, out errors, facility), string.Join("\n", errors));
                Assert.That(built.Rules.Select(r => (r.Id, r.Effect, r.FactorPerMille, r.Priority, r.Mark)),
                    Is.EqualTo(Lore.Rules.Select(r => (r.Id, r.Effect, r.FactorPerMille, r.Priority, r.Mark))));
                Assert.That(facility.Areas.Select(a => (a.Id, a.Access, a.MinRooms, a.MaxRooms)),
                    Is.EqualTo(Facility.Areas.Select(a => (a.Id, a.Access, a.MinRooms, a.MaxRooms))), "alan listesi boşken başlangıç alanları");
                Assert.That(facility.LandingRules.Select(r => (r.Id, r.Kind, r.MinRooms, r.MaxRooms, r.MinFloor, r.MaxFloor)),
                    Is.EqualTo(Facility.LandingRules.Select(r => (r.Id, r.Kind, r.MinRooms, r.MaxRooms, r.MinFloor, r.MaxFloor))));
                Assert.That(facility.LinkTypes.Select(t => (t.Id, t.MinLengthMeters, t.MaxLengthMeters, t.Areas.Count)),
                    Is.EqualTo(Facility.LinkTypes.Select(t => (t.Id, t.MinLengthMeters, t.MaxLengthMeters, t.Areas.Count))));

                // Alan asset'i de aynı alanı geri verir.
                var area = UnityEngine.ScriptableObject.CreateInstance<AreaAsset>();
                area.Fill(Facility.Area(FacilityCatalog.Gizli));
                FacilityArea back = area.ToArea();
                UnityEngine.Object.DestroyImmediate(area);
                FacilityArea gizli = Facility.Area(FacilityCatalog.Gizli);
                Assert.That((back.Id, back.Access, back.ColorRgb, back.DeepPerMille, back.Neighbours.Count),
                    Is.EqualTo((gizli.Id, gizli.Access, gizli.ColorRgb, gizli.DeepPerMille, gizli.Neighbours.Count)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static WorldLedger Run(int seed, LoreCatalog lore)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            if (lore != null) source.UseGrowth(null, null, lore);
            GrowthEngine engine = source.Growth(seed);
            new FacilityExplorer(engine).Open(300, false);
            return engine.Ledger;
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }

        private static GrowthQuery Query(string area, int access, string parentArea, int parentAccess, string role) =>
            new GrowthQuery(0, FacilityTemplates.CorridorTag, "door", 1, new List<IGrowthTemplate>(), area, access, parentArea, parentAccess, role, 0, 12);
    }
}
