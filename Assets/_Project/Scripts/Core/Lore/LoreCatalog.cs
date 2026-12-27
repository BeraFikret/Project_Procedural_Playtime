using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Lore verisi (düz veri; Unity tarafında ScriptableObject'ten kurulur): katmanlar, gruplar, departmanlar ve
    /// kurallar. Bölge etiketi (DepartmentMap) ve büyüme kuralları (LoreGrowthRules) yalnızca bunu okur. Kurulurken
    /// denetlenir; hatalar Türkçe. Değişmez. Hikâye ve gerekçeler: docs/LORE.md.
    /// </summary>
    public sealed class LoreCatalog
    {
        private readonly LoreLayer[] layers;
        private readonly LoreGroup[] groups;
        private readonly LoreDepartment[] departments;
        private readonly LoreRule[] rules;
        private readonly Dictionary<string, int> groupIndex = new Dictionary<string, int>();
        private readonly HashSet<string> regionIds = new HashSet<string>();
        private readonly int[][] groupsOfLayer;
        private readonly int[][] departmentsOfGroup;

        public IReadOnlyList<LoreLayer> Layers => layers;
        public IReadOnlyList<LoreGroup> Groups => groups;
        public IReadOnlyList<LoreDepartment> Departments => departments;

        /// <summary>Kurallar, öncelik sırasıyla (büyükten küçüğe; eşitse verildiği sıra).</summary>
        public IReadOnlyList<LoreRule> Rules => rules;

        /// <summary>Spawn çevresinin grubu ve yatay yarıçapı (metre; yalnızca ilk katmanda).</summary>
        public string SpawnGroupId { get; }
        public int SpawnGroupIndex { get; }
        public int SpawnRadiusMeters { get; }

        /// <summary>Bölgesine uyan modülün ağırlığı, gri odaların satırına göre bu kadar (binde; 3000 = x3).</summary>
        public int ModuleWeightPerMille { get; }

        public LoreCatalog(IEnumerable<LoreLayer> layers, IEnumerable<LoreGroup> groups, IEnumerable<LoreDepartment> departments,
            IEnumerable<LoreRule> rules, string spawnGroupId, int spawnRadiusMeters = 128, int moduleWeightPerMille = 3000)
        {
            this.layers = new List<LoreLayer>(layers ?? throw new ArgumentNullException(nameof(layers))).ToArray();
            this.groups = new List<LoreGroup>(groups ?? throw new ArgumentNullException(nameof(groups))).ToArray();
            this.departments = new List<LoreDepartment>(departments ?? throw new ArgumentNullException(nameof(departments))).ToArray();
            var ruleList = new List<LoreRule>(rules ?? new LoreRule[0]);
            var errors = new List<string>();
            if (this.layers.Length == 0) errors.Add("Lore: hiç katman yok.");

            for (int i = 0; i < this.layers.Length; i++)
            {
                if (this.layers[i] == null) { errors.Add($"Lore: {i}. katman boş."); continue; }
                if (!regionIds.Add(this.layers[i].Id)) errors.Add($"Lore: kimlik tekrar ediyor: {this.layers[i].Id}");
                if (i > 0 && this.layers[i - 1] != null && this.layers[i].TopMeters != this.layers[i - 1].BottomMeters)
                {
                    errors.Add($"Lore: {this.layers[i].Id} katmanı bir öncekinin bittiği derinlikte başlamalı.");
                }
            }

            for (int i = 0; i < this.groups.Length; i++)
            {
                LoreGroup g = this.groups[i];
                if (g == null) { errors.Add($"Lore: {i}. grup boş."); continue; }
                if (!regionIds.Add(g.Id)) errors.Add($"Lore: kimlik tekrar ediyor: {g.Id}");
                groupIndex[g.Id] = i;
                foreach (string layer in g.Layers)
                {
                    if (Array.FindIndex(this.layers, l => l != null && l.Id == layer) < 0) errors.Add($"Lore: {g.Id} grubunun katmanı yok: {layer}");
                }
            }

            var perGroup = new List<int>[this.groups.Length];
            for (int i = 0; i < perGroup.Length; i++) perGroup[i] = new List<int>();
            for (int i = 0; i < this.departments.Length; i++)
            {
                LoreDepartment d = this.departments[i];
                if (d == null) { errors.Add($"Lore: {i}. departman boş."); continue; }
                if (!regionIds.Add(d.Id)) errors.Add($"Lore: kimlik tekrar ediyor: {d.Id}");
                if (groupIndex.TryGetValue(d.GroupId, out int g)) perGroup[g].Add(i);
                else errors.Add($"Lore: {d.Id} departmanının grubu yok: {d.GroupId}");
            }

            departmentsOfGroup = new int[this.groups.Length][];
            for (int i = 0; i < perGroup.Length; i++)
            {
                departmentsOfGroup[i] = perGroup[i].ToArray();
                if (this.groups[i] != null && departmentsOfGroup[i].Length == 0) errors.Add($"Lore: {this.groups[i].Id} grubunun departmanı yok.");
            }

            groupsOfLayer = new int[this.layers.Length][];
            for (int l = 0; l < this.layers.Length; l++)
            {
                var list = new List<int>();
                bool unbounded = false;
                for (int g = 0; g < this.groups.Length; g++)
                {
                    if (this.layers[l] == null || this.groups[g] == null || !this.groups[g].IsInLayer(this.layers[l].Id)) continue;
                    list.Add(g);
                    unbounded |= this.groups[g].IsUnbounded;
                }

                groupsOfLayer[l] = list.ToArray();
                if (this.layers[l] != null && !unbounded)
                {
                    errors.Add($"Lore: {this.layers[l].Id} katmanında derinlik sınırı olmayan en az bir grup olmalı (bölge hiç boş kalmasın).");
                }
            }

            var ruleIds = new HashSet<string>();
            foreach (LoreRule rule in ruleList)
            {
                if (rule == null) { errors.Add("Lore: kural listesinde boş satır var."); continue; }
                if (!ruleIds.Add(rule.Id)) errors.Add($"Lore: kural kimliği tekrar ediyor: {rule.Id}");
            }

            SpawnGroupId = spawnGroupId;
            SpawnGroupIndex = spawnGroupId != null && groupIndex.TryGetValue(spawnGroupId, out int spawn) ? spawn : -1;
            if (SpawnGroupIndex < 0) errors.Add($"Lore: spawn grubu yok: {spawnGroupId}");
            else if (this.layers.Length > 0 && this.layers[0] != null && !this.groups[SpawnGroupIndex].IsInLayer(this.layers[0].Id))
            {
                errors.Add($"Lore: spawn grubu ({spawnGroupId}) ilk katmanda olmalı.");
            }

            if (moduleWeightPerMille <= 0) errors.Add("Lore: modül ağırlık çarpanı pozitif olmalı.");
            if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors));

            // Öncelik büyükten küçüğe; eşitse verildiği sıra (kararlı).
            var indexed = new List<(LoreRule Rule, int Order)>();
            for (int i = 0; i < ruleList.Count; i++) indexed.Add((ruleList[i], i));
            indexed.Sort((a, b) => a.Rule.Priority != b.Rule.Priority ? b.Rule.Priority.CompareTo(a.Rule.Priority) : a.Order.CompareTo(b.Order));
            this.rules = indexed.ConvertAll(x => x.Rule).ToArray();
            SpawnRadiusMeters = spawnRadiusMeters;
            ModuleWeightPerMille = moduleWeightPerMille;
        }

        /// <summary>Kimlik bir katmanın, grubun ya da departmanın mı? (Modül etiketi bölge etiketi mi?)</summary>
        public bool IsRegionId(string id) => id != null && regionIds.Contains(id);

        public int GroupIndexOf(string id) => groupIndex.TryGetValue(id ?? string.Empty, out int i) ? i : -1;

        /// <summary>Katmandaki grupların indisleri.</summary>
        public IReadOnlyList<int> GroupsOfLayer(int layer) => groupsOfLayer[layer];

        /// <summary>Gruptaki departmanların indisleri.</summary>
        public IReadOnlyList<int> DepartmentsOfGroup(int group) => departmentsOfGroup[group];

        /// <summary>Kuralları değiştirilmiş yeni katalog (veriyle kural eklemek için; testler).</summary>
        public LoreCatalog WithRules(IEnumerable<LoreRule> newRules) =>
            new LoreCatalog(layers, groups, departments, newRules, SpawnGroupId, SpawnRadiusMeters, ModuleWeightPerMille);

        /// <summary>Başlangıç verisi (docs/LORE.md).</summary>
        public static LoreCatalog Default { get; } = CreateDefault();

        public static LoreCatalog CreateDefault() => new LoreCatalog(DefaultLayers(), DefaultGroups(), DefaultDepartments(), DefaultRules(), "yonetim");

        public static List<LoreLayer> DefaultLayers() => new List<LoreLayer>
        {
            new LoreLayer("yasal", "Yasal", 0, 150, 0, 1.0, 1.0),
            new LoreLayer("kisitli", "Kısıtlı", 150, 2200, 1, 0.7, 0.2, 900, 2),
            new LoreLayer("eski_tesis", "Eski Tesis", 2200, 3000, 3, 0.05, 0.05),
        };

        public static List<LoreGroup> DefaultGroups()
        {
            string[] yasal = { "yasal" }, kisitli = { "kisitli" }, eski = { "eski_tesis" };
            return new List<LoreGroup>
            {
                new LoreGroup("yonetim", "Yönetim", "#FFFFFF", 3, yasal),
                new LoreGroup("cocuk_bakimi", "Çocuk Bakımı", "#F2D13A", 3, yasal),
                new LoreGroup("personel", "Personel", "#3FA34D", 2, new[] { "yasal", "kisitli" }),
                new LoreGroup("arastirma", "Araştırma", "#2F6FD6", 3, kisitli),
                new LoreGroup("tibbi", "Tıbbi", "#C8302C", 2, kisitli),
                new LoreGroup("teknik", "Teknik", "#E58A1F", 2, kisitli),
                new LoreGroup("ozel_projeler", "Özel Projeler", "#7A3FB5", 2, kisitli, 900),
                new LoreGroup("eski_laboratuvar", "Eski Laboratuvar", "#8FA6C7", 1, eski),
                new LoreGroup("eski_yetimhane", "Eski Yetimhane", "#CFC08A", 1, eski),
                new LoreGroup("eski_teknik", "Eski Teknik", "#C9A27A", 1, eski),
            };
        }

        public static List<LoreDepartment> DefaultDepartments() => new List<LoreDepartment>
        {
            new LoreDepartment("idare", "İdare", "yonetim"),
            new LoreDepartment("kayit", "Kayıt", "yonetim"),
            new LoreDepartment("yatakhaneler", "Yatakhaneler", "cocuk_bakimi"),
            new LoreDepartment("egitim", "Eğitim", "cocuk_bakimi"),
            new LoreDepartment("personel_dep", "Personel", "personel"),
            new LoreDepartment("laboratuvarlar", "Laboratuvarlar", "arastirma"),
            new LoreDepartment("test_alani", "Test Alanı", "arastirma"),
            new LoreDepartment("numune", "Numune", "arastirma"),
            new LoreDepartment("tip", "Tıp", "tibbi"),
            new LoreDepartment("cerrahi", "Cerrahi", "tibbi"),
            new LoreDepartment("bakim", "Bakım", "teknik"),
            new LoreDepartment("enerji", "Enerji", "teknik"),
            new LoreDepartment("ozel_projeler_dep", "Özel Projeler", "ozel_projeler"),
            new LoreDepartment("tutma", "Tutma", "ozel_projeler"),
            new LoreDepartment("eski_laboratuvar_dep", "Eski Laboratuvar", "eski_laboratuvar"),
            new LoreDepartment("eski_yetimhane_dep", "Eski Yetimhane", "eski_yetimhane"),
            new LoreDepartment("eski_teknik_dep", "Eski Teknik", "eski_teknik"),
        };

        /// <summary>Başlangıç kuralları 1-8 (docs/LORE.md).</summary>
        public static List<LoreRule> DefaultRules()
        {
            string corridors = GrowthRule.TagPrefix + GrowthTemplates.CorridorTag, junctions = GrowthRule.TagPrefix + GrowthTemplates.JunctionTag;
            return new List<LoreRule>
            {
                new LoreRule("1-gecis", new LoreCondition { GroupChanges = true }, LoreEffect.PreferFirst,
                    new[] { GrowthTemplates.ShortCorridor }, "Departmanlar arası kontrol noktası.", priority: 50),
                new LoreRule("2-kontrollu", new LoreCondition { AccessIncreases = true }, LoreEffect.Note, null,
                    "Aşağıya yalnızca belli personel girer.", mark: "kontrollü"),
                new LoreRule("3-ritim", new LoreCondition { PathStreak = new[] { corridors, junctions }, StreakLength = 3 }, LoreEffect.Forbid,
                    new[] { corridors, junctions }, "Ritim: art arda üç geçitten sonra bir yere varılmalı.", priority: 20),
                new LoreRule("4-buyuk-alan", new LoreCondition { PathAny = new[] { GrowthTemplates.LargeRoom }, PathWindow = 4 },
                    LoreEffect.Forbid, new[] { GrowthTemplates.LargeRoom }, "Büyük alan özel hissettirsin.", priority: 30),
                new LoreRule("5-ofis", new LoreCondition { Groups = new[] { "yonetim", "personel" } }, LoreEffect.Multiply,
                    new[] { GrowthTemplates.SmallRoom }, "Ofis düzeni.", 3000),
                new LoreRule("6-deney-makine", new LoreCondition { Departments = new[] { "test_alani", "enerji" } }, LoreEffect.Multiply,
                    new[] { GrowthTemplates.LargeRoom }, "Deney ve makine alanı.", 3000),
                new LoreRule("7a-bogucu", new LoreCondition { Layers = new[] { "eski_tesis" } }, LoreEffect.Multiply,
                    new[] { GrowthTemplates.Corridor }, "Dar, boğucu, üstü örtülmüş.", 2000),
                new LoreRule("7b-bogucu", new LoreCondition { Layers = new[] { "eski_tesis" } }, LoreEffect.Multiply,
                    new[] { GrowthTemplates.LargeRoom }, "Dar, boğucu, üstü örtülmüş.", 300),
                new LoreRule("8-tekrar", new LoreCondition
                    {
                        PathAny = new[] { GrowthRule.TagPrefix + GrowthTemplates.ModuleTag }, PathWindow = 3, TargetInPathWindow = 3,
                    }, LoreEffect.Multiply,
                    new[] { GrowthRule.TagPrefix + GrowthTemplates.ModuleTag }, "Tekrar hissini önlemek.", 100),
            };
        }
    }
}
