using System;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

            if (!streamer.TryGetComponent(out PowerEvent power))
            {
                power = streamer.gameObject.AddComponent<PowerEvent>();
                power.Configure(settings, streamer, flashlight, camera.transform);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
            Debug.Log("Atmosfer kuruldu.");
        }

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
