using System;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// SampleScene'i chunk akışı için hazırlar. İki menü de tekrar çalıştırılabilir. "Setup" var olan
    /// obje, bileşen ve materyalleri ezmez, yalnızca eksikleri ekler; "Apply Neutral Look" ise
    /// materyal, ışık, sis ve kamera ayarlarını nötr gri değerlere geri getirir.
    /// </summary>
    public static class ProjectSetupMenu
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        private const string ProjectFolder = "Assets/_Project";
        private const string MaterialsFolder = ProjectFolder + "/Materials";

        private static readonly Color NeutralGray = new Color(0.8f, 0.8f, 0.8f);

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.ProjectSetupMenu.SetupStreamingScene
        [MenuItem("Tools/ProjectProceduralPlaytime/Setup Streaming Scene")]
        public static void SetupStreamingScene()
        {
            if (!TryOpenScene(out Scene scene)) return;

            Material wall = GetOrCreateMaterial("Wall");
            Material floor = GetOrCreateMaterial("Floor");
            Material ceiling = GetOrCreateMaterial("Ceiling");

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

            SaveScene(scene);
            Debug.Log("Chunk akışı sahnesi hazır.");
        }

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.ProjectSetupMenu.ApplyNeutralLook
        [MenuItem("Tools/ProjectProceduralPlaytime/Apply Neutral Look")]
        public static void ApplyNeutralLook()
        {
            if (!TryOpenScene(out Scene scene)) return;

            foreach (string name in new[] { "Wall", "Floor", "Ceiling" })
            {
                Material material = GetOrCreateMaterial(name);
                MakeNeutral(material);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }

            // Işıklar silinmez, yalnızca kapatılır.
            FindRequiredRoot(scene, "Directional Light").GetComponent<Light>().enabled = false;
            Transform playerLight = FindRequiredRoot(scene, "Player").transform.Find("PlayerLight");
            if (playerLight != null) playerLight.GetComponent<Light>().enabled = false;

            // Ortam ışığı, sis ve kamera arka planının tek kaynağı WorldAtmosphere'dir.
            if (!FindRequiredRoot(scene, "WorldStreamer").TryGetComponent(out WorldAtmosphere atmosphere))
            {
                throw new InvalidOperationException("WorldAtmosphere yok; önce Setup Streaming Scene çalıştırılmalı.");
            }

            atmosphere.Apply();
            SaveScene(scene);
            Debug.Log("Nötr gri görünüm uygulandı.");
        }

        private static bool TryOpenScene(out Scene scene)
        {
            scene = default;
            if (Application.isPlaying)
            {
                Debug.LogError("Sahne kurulumu Play modunda çalıştırılamaz.");
                return false;
            }

            // Açık sahnede kaydedilmemiş iş varsa önce kullanıcıya sorulur.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        private static void SaveScene(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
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
                streamer.Configure(player, 12345, 3, 1, 1, 2f, wall, floor, ceiling, 128);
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
            light.enabled = false; // Nötr görünümde lamba yok; ileride açılabilir.
        }

        private static Material GetOrCreateMaterial(string name)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(ProjectFolder, "Materials");

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit shader'ı bulunamadı.");

            var material = new Material(shader);
            MakeNeutral(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Düz, mat gri: ışıma, parlama ve gökyüzü yansıması yok (yansıma griye renk katardı).
        private static void MakeNeutral(Material material)
        {
            material.SetColor("_BaseColor", NeutralGray);
            material.SetColor("_Color", NeutralGray);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Metallic", 0f);

            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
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
