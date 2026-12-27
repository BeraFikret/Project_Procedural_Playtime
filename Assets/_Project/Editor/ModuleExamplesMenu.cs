using System.Collections.Generic;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Üç gri örnek modül prefab'ını, bake edilmiş asset'lerini ve deneme kütüphanesini
    /// Unity API ile kurar. Tekrar çalıştırmak güvenlidir: aynı dosyaların üstüne yazar.
    /// Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.ModuleExamplesMenu.CreateExamples
    /// </summary>
    public static class ModuleExamplesMenu
    {
        public const string Folder = "Assets/_Project/Prefabs/ModuleTest";
        public const string LibraryPath = Folder + "/ModuleTestLibrary.asset";

        [MenuItem("Tools/ProjectProceduralPlaytime/Create Module Examples")]
        public static void CreateExamples()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs")) AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "ModuleTest");

            var assets = new List<ModuleAsset>
            {
                Make(ModuleExampleFactory.CreateCorridor()),
                Make(ModuleExampleFactory.CreateCornerRoom()),
                Make(ModuleExampleFactory.CreateHatchRoom()),
            };

            var library = AssetDatabase.LoadAssetAtPath<ModuleLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ModuleLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            library.SetModules(assets.FindAll(asset => asset != null));
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Örnek modüller hazır: {Folder} ({assets.Count} modül, kütüphane {LibraryPath}).");
        }

        private static ModuleAsset Make(GameObject hierarchy)
        {
            string prefabPath = $"{Folder}/{hierarchy.name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(hierarchy, prefabPath);
            Object.DestroyImmediate(hierarchy);
            List<string> errors = ModuleAuthoringEditor.BakeAtPath(prefab.GetComponent<ModuleAuthoring>(), prefabPath, out string assetPath);
            foreach (string error in errors) Debug.LogError(error, prefab);
            string warning = ModuleBaker.AreaWarning(prefab.GetComponent<ModuleAuthoring>(), FacilityAreasMenu.AreaIdOf(prefabPath));
            if (warning != null) Debug.LogWarning(warning, prefab);
            return errors.Count == 0 ? AssetDatabase.LoadAssetAtPath<ModuleAsset>(assetPath) : null;
        }
    }
}
