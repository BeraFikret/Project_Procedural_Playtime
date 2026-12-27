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
    /// <summary>Tesis verisi (alanlar, yönlü komşuluk, iniş ve çevre kuralları, bağlantı türleri), kural satırları ve LoreAsset.</summary>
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
                (FacilityCatalog.HalkaAcik, 0), (FacilityCatalog.Personel, 1), (FacilityCatalog.Lojistik, 1), (FacilityCatalog.UstDuzey, 2),
                (FacilityCatalog.Gizli, 3), (FacilityCatalog.EskiTesis, 4),
            }));
            Assert.That(Facility.Area(FacilityCatalog.Gizli).SubSections.Select(s => s.Id),
                Is.EqualTo(new[] { FacilityCatalog.Laboratuvar, FacilityCatalog.Yetimhane }));
            Assert.That(Facility.StartAreaId, Is.EqualTo(FacilityCatalog.HalkaAcik));

            // Yönlü komşuluk (referans tablosu): halka açıktan aşağı personel, Eski Tesis'e yalnızca Gizli'den aşağı.
            Assert.That(Facility.IsTransition(FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityDirection.Down));
            Assert.That(Facility.IsTransition(FacilityCatalog.Gizli, FacilityCatalog.EskiTesis, FacilityDirection.Down));
            Assert.That(Facility.IsTransition(FacilityCatalog.Gizli, FacilityCatalog.EskiTesis, FacilityDirection.Up), Is.False);
            Assert.That(Facility.IsTransition(FacilityCatalog.Gizli, FacilityCatalog.EskiTesis, FacilityDirection.Side), Is.False);
            Assert.That(Facility.IsTransition(FacilityCatalog.EskiTesis, FacilityCatalog.Gizli, FacilityDirection.Up), "ters yönde yürünür");
            foreach (FacilityArea area in Facility.Areas)
            {
                if (area.Id == FacilityCatalog.EskiTesis || area.Id == FacilityCatalog.Gizli) continue;
                foreach (FacilityDirection d in new[] { FacilityDirection.Side, FacilityDirection.Down, FacilityDirection.Up })
                {
                    Assert.That(Facility.IsTransition(area.Id, FacilityCatalog.EskiTesis, d), Is.False, $"{area.Id} → Eski Tesis ({d})");
                }
            }

            Assert.That(Facility.AreForbidden(FacilityCatalog.HalkaAcik, FacilityCatalog.Gizli));
            Assert.That(Facility.AreForbidden(FacilityCatalog.Personel, FacilityCatalog.EskiTesis));
            Assert.That(Facility.AreForbidden(FacilityCatalog.Personel, FacilityCatalog.Lojistik), Is.False);

            // Bilinmeyen komşu: Türkçe hata.
            var bad = new FacilityArea("bozuk", "Bozuk", 0, 0, 4, 8, 0, new[] { new FacilityAreaLink("yok", FacilityDirection.Side, 1) });
            Assert.That(FacilityCatalog.TryCreate(Facility.Areas.Concat(new[] { bad }), Facility.Sizes, Facility.LinkTypes, Facility.LandingRules,
                Facility.StartAreaId, out _, out List<string> errors), Is.False);
            Assert.That(string.Join("\n", errors), Does.Contain("komşu alan yok"));
        }

        // Sektör içi iniş (veri satırı): 12 odaya kadar tek kat, 13+ iki kat merdivenle; yalnızca veri değişince değişir.
        [Test]
        public void LandingRules_AreData_AndOnlyTheDataChangesTheResult()
        {
            Assert.That(Facility.LandingFor(FacilityCatalog.Gizli, 12, 0, out _), Is.EqualTo(LandingKind.None));
            Assert.That(Facility.LandingFor(FacilityCatalog.Gizli, 16, 0, out LandingRule two), Is.EqualTo(LandingKind.Stairs));
            Assert.That(two.Id, Is.EqualTo("iki-kat"));

            var rows = Facility.LandingRules.Select(r => r.Id == "iki-kat"
                ? new LandingRule(r.Id, new[] { FacilityCatalog.Lojistik }, r.MinRooms, r.MaxRooms, LandingKind.SquareShaft, r.Reason) : r).ToList();
            var changed = new FacilityCatalog(Facility.Areas, Facility.Sizes, Facility.LinkTypes, rows, Facility.StartAreaId);
            Assert.That(changed.LandingFor(FacilityCatalog.Lojistik, 16, 0, out _), Is.EqualTo(LandingKind.SquareShaft));
            Assert.That(changed.LandingFor(FacilityCatalog.Gizli, 16, 0, out _), Is.EqualTo(LandingKind.None));
        }

        // Çevre kuralları veridir: satır silinince ya da değişince başka hiçbir şey değişmez, hatalı satır Türkçe hata verir.
        [Test]
        public void ContextRules_AreData()
        {
            Assert.That(Facility.ContextRules.Select(r => r.Id), Is.SupersetOf(new[] { "yalnizlik", "kalabalik", "katilma", "lojistik-yok", "tikanmama" }));
            var broken = new FacilityContextRule("bozuk", FacilityContextRuleKind.OwnRooms, 5, 2, 1000, 1000, new[] { "yok" }, "deneme");
            Assert.That(FacilityCatalog.TryCreate(Facility.Areas, Facility.Sizes, Facility.LinkTypes, Facility.LandingRules, Facility.StartAreaId,
                out _, out List<string> errors, Facility.ContextRules.Concat(new[] { broken })), Is.False);
            Assert.That(string.Join("\n", errors), Does.Contain("aralığı geçersiz").And.Contain("çevre kuralında alan yok"));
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
            rules.Apply(Query(FacilityCatalog.UstDuzey, 2, FacilityCatalog.Personel, 1, "K"), link);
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
                Assert.That(facility.LinkTypes.Select(t => (t.Id, t.Kind, t.Min, t.Max, t.Areas.Count)),
                    Is.EqualTo(Facility.LinkTypes.Select(t => (t.Id, t.Kind, t.Min, t.Max, t.Areas.Count))));
                Assert.That(facility.ContextRules.Select(r => (r.Id, r.Kind, r.Min, r.Max, r.FactorPerMille, r.OtherFactorPerMille)),
                    Is.EqualTo(Facility.ContextRules.Select(r => (r.Id, r.Kind, r.Min, r.Max, r.FactorPerMille, r.OtherFactorPerMille))));
                Assert.That(facility.Tuning.ReconnectMeters, Is.EqualTo(Facility.Tuning.ReconnectMeters));

                // Alan asset'i de aynı alanı geri verir.
                var area = UnityEngine.ScriptableObject.CreateInstance<AreaAsset>();
                area.Fill(Facility.Area(FacilityCatalog.Gizli));
                FacilityArea back = area.ToArea();
                UnityEngine.Object.DestroyImmediate(area);
                FacilityArea gizli = Facility.Area(FacilityCatalog.Gizli);
                Assert.That((back.Id, back.Access, back.ColorRgb, back.VerticalPerMille, back.Neighbours.Count, back.Forbidden.Count, back.SubSections.Count),
                    Is.EqualTo((gizli.Id, gizli.Access, gizli.ColorRgb, gizli.VerticalPerMille, gizli.Neighbours.Count, gizli.Forbidden.Count, gizli.SubSections.Count)));
                Assert.That(back.Neighbours.Select(n => (n.AreaId, n.Direction, n.Weight)), Is.EqualTo(gizli.Neighbours.Select(n => (n.AreaId, n.Direction, n.Weight))));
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
