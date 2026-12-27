using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyüyebilen şablonlar ve en küçük parçaların sırası. Hazır modüller (ModuleCatalog) "module" etiketli tek
    /// sürümlü şablon olur. Değişmez.
    /// </summary>
    public sealed class GrowthCatalog
    {
        private readonly IGrowthTemplate[] templates;
        private readonly Dictionary<string, IGrowthTemplate> byId = new Dictionary<string, IGrowthTemplate>();
        private readonly string[] fallbacks;

        public IReadOnlyList<IGrowthTemplate> Templates => templates;

        /// <summary>Hiçbir tür sığmazsa sırayla denenenler; sonuncusu en küçüğüdür.</summary>
        public IReadOnlyList<string> Fallbacks => fallbacks;

        public SocketTypeCatalog SocketTypes { get; }

        public GrowthCatalog(IEnumerable<IGrowthTemplate> templates, IEnumerable<string> fallbacks, SocketTypeCatalog socketTypes = null)
        {
            if (templates == null) throw new ArgumentNullException(nameof(templates));
            SocketTypes = socketTypes ?? SocketTypeCatalog.Default;
            this.templates = new List<IGrowthTemplate>(templates).ToArray();
            foreach (IGrowthTemplate template in this.templates)
            {
                if (template == null) throw new ArgumentException("Şablon listesinde boş eleman var.", nameof(templates));
                if (byId.ContainsKey(template.Id)) throw new ArgumentException($"Şablon kimliği tekrar ediyor: {template.Id}", nameof(templates));
                byId.Add(template.Id, template);
            }

            this.fallbacks = new List<string>(fallbacks ?? new string[0]).ToArray();
            foreach (string id in this.fallbacks)
            {
                if (!byId.ContainsKey(id)) throw new ArgumentException($"En küçük parça katalogda yok: {id}", nameof(fallbacks));
            }
        }

        public bool TryGet(string id, out IGrowthTemplate template) => byId.TryGetValue(id ?? string.Empty, out template);

        /// <summary>Prosedürel set; modules verilirse hazır modüller de ("module" etiketiyle).</summary>
        public static GrowthCatalog CreateDefault(ModuleCatalog modules = null) => Create(modules, false);

        /// <summary>Tesis yerleşimi: prosedürel set, tesisin gri şablonları (Facility/FacilityTemplates) ve hazır modüller.</summary>
        public static GrowthCatalog CreateFacility(ModuleCatalog modules = null) => Create(modules, true);

        /// <summary>Dünya tanımına uygun katalog.</summary>
        public static GrowthCatalog CreateFor(Sites.WorldDefinition definition, ModuleCatalog modules = null) =>
            Create(modules, definition != null && definition.IsFacility);

        private static GrowthCatalog Create(ModuleCatalog modules, bool facility)
        {
            SocketTypeCatalog types = modules?.SocketTypes ?? SocketTypeCatalog.Default;
            List<IGrowthTemplate> list = GrowthTemplates.CreateProcedural(types);
            if (facility) list.AddRange(ProjectProceduralPlaytime.Core.Facility.FacilityTemplates.Create(types));
            if (modules != null)
            {
                foreach (ModuleDefinition module in modules.Modules)
                {
                    list.Add(new GrowthTemplate(module.Id, module.Id, GrowthTemplates.ModuleTag,
                        new GrowthShape[] { new ModuleGrowthShape(module, CellKind.Room, types) }));
                }
            }

            return new GrowthCatalog(list, GrowthTemplates.Fallbacks, types);
        }

        /// <summary>Yalnızca prosedürel set (paylaşılır).</summary>
        public static GrowthCatalog Default { get; } = CreateDefault();

        /// <summary>Tesisin gri seti, modülsüz (paylaşılır).</summary>
        public static GrowthCatalog Facility { get; } = CreateFacility();
    }
}
