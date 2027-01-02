using System;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Görünmez takipçiyi kurar (DESIGN.md bölüm 24): ayar varlığı ve streamer'ın üstündeki bileşen. Tekrar
    /// çalıştırılabilir: var olan değerler ezilmez (yalnızca eski biçimdeki varlığın alan satırları yenilenir).
    /// </summary>
    public static class StalkerSetupMenu
    {
        private const string SettingsPath = "Assets/_Project/Settings/Takipci.asset";
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.StalkerSetupMenu.SetupStalker
        [MenuItem("Tools/ProjectProceduralPlaytime/Takipçi Kur")]
        public static void SetupStalker()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Takipçi Play modunda kurulamaz.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<StalkerSettings>(SettingsPath) == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Settings")) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<StalkerSettings>(), SettingsPath);
                AssetDatabase.SaveAssets();
            }

            // Hız ve sayı alanları olmayan eski varlık yeni tabloya geçer; yeni biçimdeki değerler ezilmez.
            var asset = AssetDatabase.LoadAssetAtPath<StalkerSettings>(SettingsPath);
            if (asset.UpgradeAreas())
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Sahne açılırken Unity kullanılmayan varlıkları boşaltır: ayarlar sahneden sonra yüklenir.
            var settings = AssetDatabase.LoadAssetAtPath<StalkerSettings>(SettingsPath);
            GameObject player = null;
            ChunkStreamer3D streamer = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Player") player = root;
                if (streamer == null) streamer = root.GetComponentInChildren<ChunkStreamer3D>(true);
            }

            if (player == null || streamer == null) throw new InvalidOperationException("Sahnede Player ya da ChunkStreamer3D yok; önce Setup Streaming Scene çalıştırılmalı.");

            if (!streamer.TryGetComponent(out Stalker stalker))
            {
                if (!streamer.TryGetComponent(out PowerEvent power)) throw new InvalidOperationException("PowerEvent yok; önce Atmosfer Kur çalıştırılmalı.");

                stalker = streamer.gameObject.AddComponent<Stalker>();
                stalker.Configure(settings, streamer, player.GetComponentInChildren<NoclipController>(true), player.GetComponentInChildren<EndlessFall>(true), power, player.GetComponentInChildren<Camera>(true).transform);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
            Debug.Log("Takipçi kuruldu.");
        }
    }
}
