using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Lamba ışığının proje ayarları (DESIGN.md bölüm 21). Tekrar çalıştırılabilir: değerler buradadır,
    /// .asset dosyaları elle değiştirilmez.
    /// </summary>
    public static class LightingSetupMenu
    {
        private const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";

        // 16 gölgeli lamba x 1024 haritası tam sığar.
        private const int ShadowAtlas = 4096, ShadowMap = 1024;

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.LightingSetupMenu.SetupLighting
        [MenuItem("Tools/ProjectProceduralPlaytime/Işık Kur")]
        public static void SetupLighting()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Işık Play modunda kurulamaz.");
                return;
            }

            SetupPipeline();
            AssetDatabase.SaveAssets();
            Debug.Log("Işık ayarları kuruldu.");
        }

        private static void SetupPipeline()
        {
            var pipeline = new SerializedObject(Load<UniversalRenderPipelineAsset>(PipelinePath));
            Find(pipeline, "m_AdditionalLightsShadowmapResolution").intValue = ShadowAtlas;
            Find(pipeline, "m_AdditionalLightsShadowResolutionTierHigh").intValue = ShadowMap;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"Ayar dosyası yok: {path}");
        }

        private static SerializedProperty Find(SerializedObject target, string name) =>
            target.FindProperty(name) ?? throw new InvalidOperationException($"Ayar yok: {target.targetObject.name}.{name}");
    }
}
