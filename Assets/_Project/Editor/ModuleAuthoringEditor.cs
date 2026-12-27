using System.Collections.Generic;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>ModuleAuthoring'in Inspector'ı: "Bake Module" düğmesi prefab'ı doğrular ve yanına ModuleAsset yazar.</summary>
    [CustomEditor(typeof(ModuleAuthoring))]
    public sealed class ModuleAuthoringEditor : Editor
    {
        private List<string> lastErrors;
        private string lastMessage;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (GUILayout.Button("Bake Module", GUILayout.Height(28))) Bake((ModuleAuthoring)target);

            if (lastErrors != null && lastErrors.Count > 0)
            {
                EditorGUILayout.HelpBox(string.Join("\n", lastErrors), MessageType.Error);
            }
            else if (!string.IsNullOrEmpty(lastMessage))
            {
                EditorGUILayout.HelpBox(lastMessage, MessageType.Info);
            }
        }

        private void Bake(ModuleAuthoring authoring)
        {
            lastMessage = null;
            string prefabPath = PrefabPathOf(authoring);
            if (string.IsNullOrEmpty(prefabPath))
            {
                lastErrors = new List<string> { "Bu nesne bir prefab değil. Önce Project penceresine sürükleyip prefab yap, sonra prefab'ı açıp Bake'e bas." };
                return;
            }

            lastErrors = BakeAtPath(authoring, prefabPath, out string assetPath);
            if (lastErrors.Count > 0)
            {
                foreach (string error in lastErrors) Debug.LogError(error, authoring);
                return;
            }

            lastMessage = $"Bake tamam: {assetPath}. Şimdi bu asset'i Module Library'nin listesine ekle.";
            Debug.Log(lastMessage, AssetDatabase.LoadAssetAtPath<ModuleAsset>(assetPath));
            string warning = ModuleBaker.AreaWarning(authoring, FacilityAreasMenu.AreaIdOf(prefabPath));
            if (warning != null)
            {
                lastMessage += "\nUyarı: " + warning;
                Debug.LogWarning(warning, authoring);
            }
        }

        /// <summary>Prefab'ın yanındaki &lt;ad&gt;_Module.asset'e bake eder (yoksa yaratır).</summary>
        public static List<string> BakeAtPath(ModuleAuthoring authoring, string prefabPath, out string assetPath)
        {
            assetPath = prefabPath.Substring(0, prefabPath.Length - ".prefab".Length) + "_Module.asset";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            ModuleAsset asset = AssetDatabase.LoadAssetAtPath<ModuleAsset>(assetPath);
            bool created = asset == null;
            if (created) asset = CreateInstance<ModuleAsset>();

            // Alan klasöründeki modül o alanın olur (alan:<id>; alt bölüm klasöründe bolum:<id>), rolü rol:<ad> etiketiyle yazılır.
            List<string> errors = ModuleBaker.Bake(authoring, asset, prefab, FacilityAreasMenu.AreaIdOf(prefabPath),
                FacilityAreasMenu.SubSectionOf(prefabPath));
            if (errors.Count > 0)
            {
                if (created) DestroyImmediate(asset);
                return errors;
            }

            if (created) AssetDatabase.CreateAsset(asset, assetPath);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return errors;
        }

        private static string PrefabPathOf(ModuleAuthoring authoring)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot == authoring.gameObject) return stage.assetPath;

            if (PrefabUtility.IsPartOfPrefabAsset(authoring)) return AssetDatabase.GetAssetPath(authoring);

            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(authoring.gameObject);
            return source != null ? AssetDatabase.GetAssetPath(source) : null;
        }
    }
}
