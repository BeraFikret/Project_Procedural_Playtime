using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// SampleScene'deki ChunkStreamer3D'nin modül kütüphanesi, oyundaki gibi büyüme kataloğuna çevrilir
    /// (prosedürel parçalar + hazır modüller).
    /// </summary>
    internal static class SceneModules
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";

        /// <summary>Tesis yerleşiminin kataloğu (prosedürel + tesisin gri şablonları + sahnenin modülleri).</summary>
        public static GrowthCatalog LoadFacilityCatalog(out int moduleCount) => Load(out moduleCount, true);

        public static GrowthCatalog LoadGrowthCatalog(out int moduleCount) => Load(out moduleCount, false);

        private static GrowthCatalog Load(out int moduleCount, bool facility)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                ModuleLibrary library = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (ChunkStreamer3D streamer in root.GetComponentsInChildren<ChunkStreamer3D>(true))
                    {
                        library = new SerializedObject(streamer).FindProperty("moduleLibrary").objectReferenceValue as ModuleLibrary;
                    }
                }

                Assert.That(library, Is.Not.Null, "sahnede ChunkStreamer3D.moduleLibrary atanmamış");
                Assert.That(library.TryBuildCatalog(out ModuleCatalog catalog, out var errors), string.Join("\n", errors));
                moduleCount = library.Modules.Count;
                return facility ? GrowthCatalog.CreateFacility(catalog) : GrowthCatalog.CreateDefault(catalog);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
