using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Dünyada kullanılabilecek modüller. Yeni oda: prefab + Bake + bu listeye ekle; C# değişmez.
    /// ChunkStreamer3D'nin Module Library alanına atanır.
    /// </summary>
    [CreateAssetMenu(fileName = "ModuleLibrary", menuName = "ProjectProceduralPlaytime/Module Library")]
    public sealed class ModuleLibrary : ScriptableObject
    {
        [SerializeField] private List<ModuleAsset> modules = new List<ModuleAsset>();

        public IReadOnlyList<ModuleAsset> Modules => modules;

        public void SetModules(IEnumerable<ModuleAsset> assets) => modules = new List<ModuleAsset>(assets);

        /// <summary>Core kataloğu; geçersiz modül ya da tekrar eden kimlikte false ve Türkçe hatalar.</summary>
        public bool TryBuildCatalog(out ModuleCatalog catalog, out List<string> errors)
        {
            var definitions = new List<ModuleDefinition>();
            var nullErrors = new List<string>();
            for (int i = 0; i < modules.Count; i++)
            {
                if (modules[i] == null)
                {
                    nullErrors.Add($"Module Library: {i}. eleman boş.");
                    continue;
                }

                definitions.Add(modules[i].ToDefinition());
            }

            bool ok = ModuleCatalog.TryCreate(definitions, out catalog, out errors);
            errors.InsertRange(0, nullErrors);
            return ok && nullErrors.Count == 0;
        }

        public bool TryGetAsset(string id, out ModuleAsset asset)
        {
            foreach (ModuleAsset module in modules)
            {
                if (module != null && module.ModuleId == id)
                {
                    asset = module;
                    return true;
                }
            }

            asset = null;
            return false;
        }
    }
}
