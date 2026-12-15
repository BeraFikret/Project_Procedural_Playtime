using System;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// SampleScene'i chunk akışı için hazırlar. Tekrar çalıştırılabilir: var olan obje, bileşen ve
    /// materyalleri ezmez, yalnızca eksikleri ekler.
    /// </summary>
    public static class ProjectSetupMenu
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        private const string ProjectFolder = "Assets/_Project";
        private const string MaterialsFolder = ProjectFolder + "/Materials";

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.ProjectSetupMenu.SetupStreamingScene
        [MenuItem("Tools/ProjectProceduralPlaytime/Setup Streaming Scene")]
        public static void SetupStreamingScene()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Sahne kurulumu Play modunda çalıştırılamaz.");
                return;
            }

            // Açık sahnede kaydedilmemiş iş varsa önce kullanıcıya sorulur.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Material wall = GetOrCreateMaterial("Wall", new Color(0.80f, 0.74f, 0.45f), null);
            Material floor = GetOrCreateMaterial("Floor", new Color(0.38f, 0.33f, 0.22f), null);
            Material ceiling = GetOrCreateMaterial(
                "Ceiling", new Color(0.85f, 0.85f, 0.78f), new Color(1.0f, 0.97f, 0.85f));

            GameObject player = FindRequiredRoot(scene, "Player");
            Camera playerCamera = player.GetComponentInChildren<Camera>(true);
            if (playerCamera == null) throw new InvalidOperationException("Player altında kamera bulunamadı.");
            Light sun = FindRequiredRoot(scene, "Directional Light").GetComponent<Light>();

            // Eski tek parça zemin silinmez, yalnızca kapatılır.
            FindRequiredRoot(scene, "Ground").SetActive(false);

            GameObject preview = FindRoot(scene, "WorldPreview");
            if (preview != null && preview.TryGetComponent(out ChunkGizmoPreview gizmoPreview))
            {
                gizmoPreview.enabled = false;
            }

            WorldAtmosphere atmosphere = SetupStreamer(scene, player.transform, sun, playerCamera, wall, floor, ceiling);
            SetupPlayerLight(player.transform);

            // Sis ayarı sahneye de yazılır; yoksa build alırken Unity sis shader'larını eleyebilir.
            atmosphere.Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
            Debug.Log("Chunk akışı sahnesi hazır.");
        }

        private static WorldAtmosphere SetupStreamer(
            Scene scene, Transform player, Light sun, Camera playerCamera,
            Material wall, Material floor, Material ceiling)
        {
            GameObject streamerObject = FindRoot(scene, "WorldStreamer");
            if (streamerObject == null)
            {
                streamerObject = new GameObject("WorldStreamer");
                SceneManager.MoveGameObjectToScene(streamerObject, scene);
            }

            if (!streamerObject.TryGetComponent(out ChunkStreamer streamer))
            {
                streamer = streamerObject.AddComponent<ChunkStreamer>();
                streamer.Configure(player, 12345, 3, 1, 2f, wall, floor, ceiling, 3000, 128);
            }

            if (!streamerObject.TryGetComponent(out WorldAtmosphere atmosphere))
            {
                atmosphere = streamerObject.AddComponent<WorldAtmosphere>();
                atmosphere.Configure(streamer, sun, playerCamera);
            }

            if (!streamerObject.TryGetComponent(out StreamingDebugHud hud))
            {
                hud = streamerObject.AddComponent<StreamingDebugHud>();
                hud.Configure(streamer);
            }

            return atmosphere;
        }

        private static void SetupPlayerLight(Transform player)
        {
            if (player.Find("PlayerLight") != null) return;

            var lightObject = new GameObject("PlayerLight");
            lightObject.transform.SetParent(player, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.8f, 0f);

            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.93f, 0.8f); // Sıcak beyaz.
            light.range = 14f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;
        }

        private static Material GetOrCreateMaterial(string name, Color baseColor, Color? emission)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(ProjectFolder, "Materials");

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit shader'ı bulunamadı.");

            var material = new Material(shader);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Smoothness", 0.1f);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject FindRequiredRoot(Scene scene, string name)
        {
            GameObject found = FindRoot(scene, name);
            return found != null ? found : throw new InvalidOperationException($"Sahnede \"{name}\" objesi bulunamadı.");
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }

            return null;
        }
    }
}
