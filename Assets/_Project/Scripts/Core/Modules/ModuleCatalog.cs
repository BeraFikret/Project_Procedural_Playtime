using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>
    /// Doğrulanmış modüllerin listesi (Unity'deki ModuleLibrary'nin Core karşılığı). Kimlikler tektir. Değişmez;
    /// thread-safe'tir.
    /// </summary>
    public sealed class ModuleCatalog
    {
        private readonly ModuleDefinition[] modules;
        private readonly Dictionary<string, ModuleDefinition> byId = new Dictionary<string, ModuleDefinition>();

        public static ModuleCatalog Empty { get; } = new ModuleCatalog(new ModuleDefinition[0]);

        public IReadOnlyList<ModuleDefinition> Modules => modules;
        public SocketTypeCatalog SocketTypes { get; }

        /// <summary>Geçersiz modül ya da tekrar eden kimlikte bütün Türkçe hatalarla ArgumentException.</summary>
        public ModuleCatalog(IEnumerable<ModuleDefinition> modules, SocketTypeCatalog socketTypes = null)
        {
            if (!TryBuild(modules, socketTypes, out this.modules, byId, out List<string> errors))
            {
                throw new ArgumentException("Modül kütüphanesi geçersiz:\n" + string.Join("\n", errors), nameof(modules));
            }

            SocketTypes = socketTypes ?? SocketTypeCatalog.Default;
        }

        private ModuleCatalog(ModuleDefinition[] modules, Dictionary<string, ModuleDefinition> byId, SocketTypeCatalog socketTypes)
        {
            this.modules = modules;
            this.byId = byId;
            SocketTypes = socketTypes ?? SocketTypeCatalog.Default;
        }

        /// <summary>Hata fırlatmadan dener; hatalar Türkçe listededir.</summary>
        public static bool TryCreate(
            IEnumerable<ModuleDefinition> modules, out ModuleCatalog catalog, out List<string> errors, SocketTypeCatalog socketTypes = null)
        {
            var map = new Dictionary<string, ModuleDefinition>();
            if (!TryBuild(modules, socketTypes, out ModuleDefinition[] list, map, out errors))
            {
                catalog = null;
                return false;
            }

            catalog = new ModuleCatalog(list, map, socketTypes);
            return true;
        }

        public bool TryGet(string id, out ModuleDefinition module) => byId.TryGetValue(id ?? string.Empty, out module);

        /// <summary>
        /// Bu derinlikte seçilebilecek modüllerin şablonları (ağırlık derinlik eğrisinden; 0 olan çıkmaz). tag boş
        /// değilse yalnızca o etiketli modüller. used[i], templates[i]'nin modülüdür.
        /// </summary>
        public void GetTemplates(int depthMeters, string tag, List<SocketTemplate> templates, List<ModuleDefinition> used)
        {
            templates.Clear();
            used.Clear();
            foreach (ModuleDefinition module in modules)
            {
                if (!string.IsNullOrEmpty(tag) && !module.HasTag(tag)) continue;

                int weight = module.DepthCurve.WeightAt(depthMeters);
                if (weight <= 0) continue;

                var sockets = new List<Socket>();
                foreach (int i in module.ExternalSockets) sockets.Add(module.Sockets[i]);
                templates.Add(new SocketTemplate(module.Id, module.Boxes, sockets, module.MaxPerSite, weight));
                used.Add(module);
            }
        }

        private static bool TryBuild(
            IEnumerable<ModuleDefinition> modules, SocketTypeCatalog socketTypes, out ModuleDefinition[] list,
            Dictionary<string, ModuleDefinition> byId, out List<string> errors)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));

            errors = new List<string>();
            var accepted = new List<ModuleDefinition>();
            foreach (ModuleDefinition module in modules)
            {
                if (module == null)
                {
                    errors.Add("Kütüphanede boş modül var.");
                    continue;
                }

                List<string> problems = module.Validate(socketTypes);
                if (problems.Count > 0)
                {
                    errors.AddRange(problems);
                    continue;
                }

                if (byId.ContainsKey(module.Id))
                {
                    errors.Add($"Modül kimliği tekrar ediyor: '{module.Id}'. Her modülün kimliği tek olmalı.");
                    continue;
                }

                byId.Add(module.Id, module);
                accepted.Add(module);
            }

            list = accepted.ToArray();
            return errors.Count == 0;
        }
    }
}
