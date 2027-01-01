using System;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Havayı kurar (DESIGN.md bölüm 22): ayar varlığı ve sahnedeki bileşenler. Tekrar çalıştırılabilir: var olan değerler
    /// ve bağlantılar ezilmez.
    /// </summary>
    public static class AtmosphereSetupMenu
    {
        private const string Folder = "Assets/_Project/Settings";
        private const string SettingsPath = Folder + "/Atmosfer.asset";
        private const string HaloShaderPath = "Assets/_Project/Shaders/LampHalo.shader";
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.AtmosphereSetupMenu.SetupAtmosphere
        [MenuItem("Tools/ProjectProceduralPlaytime/Atmosfer Kur")]
        public static void SetupAtmosphere()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Atmosfer Play modunda kurulamaz.");
                return;
            }

            UpdateSettings();
#if URP_SCREEN_SPACE_REFLECTION
            SetupReflection();
            AssetDatabase.SaveAssets();
#endif
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Sahne açılırken Unity kullanılmayan varlıkları boşaltır: ayarlar sahneden sonra yüklenir.
            var settings = AssetDatabase.LoadAssetAtPath<AtmosphereSettings>(SettingsPath);
            GameObject player = null;
            ChunkStreamer3D streamer = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Player") player = root;
                if (streamer == null) streamer = root.GetComponentInChildren<ChunkStreamer3D>(true);
            }

            if (player == null || streamer == null) throw new InvalidOperationException("Sahnede Player ya da ChunkStreamer3D yok; önce Setup Streaming Scene çalıştırılmalı.");

            var camera = player.GetComponentInChildren<Camera>(true);
            if (!player.TryGetComponent(out Flashlight flashlight))
            {
                flashlight = player.AddComponent<Flashlight>();
                flashlight.Configure(settings, camera.transform, streamer, LayerMask.GetMask("Default", "Ground"));
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (!player.TryGetComponent(out BodycamView bodycam))
            {
                bodycam = player.AddComponent<BodycamView>();
                bodycam.Configure(settings, camera, streamer);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (!streamer.TryGetComponent(out PowerEvent power))
            {
                power = streamer.gameObject.AddComponent<PowerEvent>();
                power.Configure(settings, streamer, flashlight, camera.transform);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
            Debug.Log("Atmosfer kuruldu.");
        }

        // Batchmode: önce bu (tanımı ekler, kod yeniden derlenir), sonra SetupAtmosphere.
        public static void EnableScreenSpaceReflection()
        {
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            string defines = PlayerSettings.GetScriptingDefineSymbols(target);
            if (!defines.Contains(ReflectionDefine)) PlayerSettings.SetScriptingDefineSymbols(target, defines.Length == 0 ? ReflectionDefine : defines + ";" + ReflectionDefine);
            AssetDatabase.SaveAssets();
        }

        private const string ReflectionDefine = "URP_SCREEN_SPACE_REFLECTION";

#if URP_SCREEN_SPACE_REFLECTION
        private static void SetupReflection()
        {
            var renderer = Load<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (!renderer.rendererFeatures.Exists(f => f is ScreenSpaceReflectionRendererFeature))
            {
                var feature = ScriptableObject.CreateInstance<ScreenSpaceReflectionRendererFeature>();
                feature.name = "ScreenSpaceReflection";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var serialized = new SerializedObject(renderer);
                SerializedProperty list = serialized.FindProperty("m_RendererFeatures"), map = serialized.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var profile = Load<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (!profile.TryGet(out ScreenSpaceReflectionVolumeSettings settings))
            {
                settings = profile.Add<ScreenSpaceReflectionVolumeSettings>();
                AssetDatabase.AddObjectToAsset(settings, profile);
            }

            settings.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            settings.minimumSmoothness.Override(0.3f);
            settings.smoothnessFadeStart.Override(0.55f);
            settings.maxRayLength.Override(30f);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(profile);
        }
#endif

        private static void UpdateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<AtmosphereSettings>(SettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
                settings = ScriptableObject.CreateInstance<AtmosphereSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            settings.UseShaders(Load<Shader>(HaloShaderPath));
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"Varlık yok: {path}");
        }
    }
}
