using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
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
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string ProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        // Köşe karartması. Örnek 0 = High (12), bulanıklık 0 = High (iki yönlü): lekelenmesin.
        private const float OcclusionIntensity = 0.55f, OcclusionRadius = 0.5f, OcclusionInDirectLight = 0.3f;

        // Yalnızca tüpler (1'den parlak) çok hafif taşar.
        private const float BloomThreshold = 1.1f, BloomIntensity = 0.12f, BloomScatter = 0.55f;

        // 8 x 1024 + 24 x 512 (LampLightSet), ayağın haritaları ve fenerin 2048'liği birlikte sığar.
        private const int ShadowAtlas = 8192, ShadowMap = 1024, SoftShadowMap = 512, FlashlightMap = 2048;

        // Gölgeli lamba 45 m'de biter, ışığı ~55 m'ye uzanır; URP gölgeyi bu uzaklığın sonuna doğru söndürür.
        private const float ShadowDistance = 80f;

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
            SetupOcclusion();
            SetupVolume();
            AssetDatabase.SaveAssets();
            Debug.Log("Işık ayarları kuruldu.");
        }

        private static void SetupPipeline()
        {
            var pipeline = new SerializedObject(Load<UniversalRenderPipelineAsset>(PipelinePath));
            Find(pipeline, "m_AdditionalLightsShadowmapResolution").intValue = ShadowAtlas;
            Find(pipeline, "m_AdditionalLightsShadowResolutionTierHigh").intValue = ShadowMap;
            Find(pipeline, "m_AdditionalLightsShadowResolutionTierMedium").intValue = SoftShadowMap;
            Find(pipeline, "m_AdditionalLightsShadowResolutionTierLow").intValue = FlashlightMap;
            Find(pipeline, "m_ShadowDistance").floatValue = ShadowDistance;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetupOcclusion()
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(RendererPath))
            {
                if (asset == null || asset.name != "ScreenSpaceAmbientOcclusion") continue;

                var feature = new SerializedObject(asset);
                Find(feature, "m_Settings.Intensity").floatValue = OcclusionIntensity;
                Find(feature, "m_Settings.Radius").floatValue = OcclusionRadius;
                Find(feature, "m_Settings.DirectLightingStrength").floatValue = OcclusionInDirectLight;
                Find(feature, "m_Settings.Samples").intValue = 0;
                Find(feature, "m_Settings.BlurQuality").intValue = 0;
                feature.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            throw new InvalidOperationException($"SSAO yok: {RendererPath}");
        }

        private static void SetupVolume()
        {
            var profile = Load<VolumeProfile>(ProfilePath);
            foreach (VolumeComponent component in profile.components)
            {
                switch (component)
                {
                    case Tonemapping tone:
                        tone.active = true;
                        tone.mode.Override(TonemappingMode.Neutral);
                        break;
                    case Bloom bloom:
                        bloom.active = true;
                        bloom.threshold.Override(BloomThreshold);
                        bloom.intensity.Override(BloomIntensity);
                        bloom.scatter.Override(BloomScatter);
                        break;
                    case Vignette _:
                    case MotionBlur _:
                    case FilmGrain _:
                        component.active = false;
                        break;
                }

                EditorUtility.SetDirty(component);
            }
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
