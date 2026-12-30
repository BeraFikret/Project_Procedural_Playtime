using System;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.Player;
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

        private const string TopCeilingName = "CeilingTop";

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.ProjectSetupMenu.SetupStreamingScene
        [MenuItem("Tools/ProjectProceduralPlaytime/Setup Streaming Scene")]
        public static void SetupStreamingScene()
        {
            if (!TryOpenScene(out Scene scene)) return;

            Material wall = GetOrCreateMaterial("Wall");
            Material floor = GetOrCreateMaterial("Floor");
            Material ceiling = GetOrCreateMaterial("Ceiling");
            Material topCeiling = GetOrCreateMaterial(TopCeilingName);
            Material door = GetOrCreateMaterial("Door");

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

            WorldAtmosphere atmosphere = SetupStreamer(
                scene, player.transform, sun, playerCamera, wall, floor, ceiling, topCeiling);
            SetupStructures(scene, player, sun, playerCamera, wall, floor, ceiling, door);
            MovePlayerIntoSpawnRoom(player.transform);
            SetupPlayerLight(player.transform);
            SetupGroundMask(player);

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

            foreach (string name in new[] { "Wall", "Floor", "Ceiling", TopCeilingName, "Door" })
            {
                Material material = GetOrCreateMaterial(name);
                MakeNeutral(material, name);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }

            // Oyuncu ışığı silinmez, yalnızca kapatılır.
            Transform playerLight = FindRequiredRoot(scene, "Player").transform.Find("PlayerLight");
            if (playerLight != null) playerLight.GetComponent<Light>().enabled = false;

            // Güneş, ortam ışığı, sis ve kamera arka planının tek kaynağı WorldAtmosphere'dir.
            GameObject streamerObject = FindRequiredRoot(scene, "WorldStreamer");
            if (!streamerObject.TryGetComponent(out WorldAtmosphere atmosphere) ||
                !streamerObject.TryGetComponent(out ChunkStreamer streamer))
            {
                throw new InvalidOperationException("WorldStreamer eksik; önce Setup Streaming Scene çalıştırılmalı.");
            }

            AssignTopCeiling(streamer, GetOrCreateMaterial(TopCeilingName));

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

        // Sahnedeki streamer bu alan eklenmeden önce kurulmuştu; diğer ayarlarına dokunmadan yalnızca bu atanır.
        private static void AssignTopCeiling(ChunkStreamer streamer, Material material)
        {
            var serialized = new SerializedObject(streamer);
            SerializedProperty property = serialized.FindProperty("topCeilingMaterial");
            if (property == null) throw new InvalidOperationException("topCeilingMaterial alanı bulunamadı.");
            property.objectReferenceValue = material;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static WorldAtmosphere SetupStreamer(
            Scene scene, Transform player, Light sun, Camera playerCamera,
            Material wall, Material floor, Material ceiling, Material topCeiling)
        {
            GameObject streamerObject = GetOrCreateRoot(scene, "WorldStreamer");
            if (!streamerObject.TryGetComponent(out ChunkStreamer streamer))
            {
                streamer = streamerObject.AddComponent<ChunkStreamer>();
                streamer.Configure(player, 12345, 3, 1, 1, 2f, wall, floor, ceiling, topCeiling, 128);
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

        // Yapı hattı kendi objesinde durur; hangisinin açılacağına Play'de WorldModeSelector karar verir.
        private static void SetupStructures(
            Scene scene, GameObject player, Light sun, Camera playerCamera,
            Material wall, Material floor, Material ceiling, Material door)
        {
            GameObject world = GetOrCreateRoot(scene, "StructureWorld");
            if (!world.TryGetComponent(out ChunkStreamer3D streamer))
            {
                // Kapalıyken eklenir; değerler Awake'ten önce verilmiş olur.
                world.SetActive(false);
                streamer = world.AddComponent<ChunkStreamer3D>();
                streamer.Configure(player.transform, 12345, 3, 5, 1, 2f, wall, floor, ceiling, door);
            }

            UpgradeToDoors(streamer, door);
            UpgradePortalHops(streamer);

            // Tesis yerleşimi (bölüm 18): alan klasörleri ve tesis verisi; streamer'ın verisi boşsa atanır.
            AssignIfEmpty(streamer, "lore", FacilityAreasMenu.CreateAreas());

            if (!player.TryGetComponent(out DoorInteractor interactor))
            {
                interactor = player.AddComponent<DoorInteractor>();
                interactor.Configure(playerCamera.transform, streamer);
            }

            if (!world.TryGetComponent(out WorldAtmosphere atmosphere))
            {
                atmosphere = world.AddComponent<WorldAtmosphere>();
                atmosphere.Configure(streamer, sun, playerCamera);
            }

            if (!world.TryGetComponent(out StreamingDebugHud hud))
            {
                hud = world.AddComponent<StreamingDebugHud>();
                hud.Configure(streamer, interactor);
            }

            AssignIfEmpty(hud, "doorInteractor", interactor);

            // Noclip (V): hareket bileşenini geçici kapatır, bakış açık kalır.
            if (!player.TryGetComponent(out NoclipController noclip))
            {
                player.TryGetComponent(out CharacterMovement movement);
                noclip = player.AddComponent<NoclipController>();
                noclip.Configure(playerCamera.transform, movement, streamer);
            }

            AssignIfEmpty(hud, "noclip", noclip);

            // Ucu açık ayakta sonsuz düşüş ve GEÇİCİ geri dönüş (bölüm 19); CharacterMovement'a dokunmaz.
            if (!player.TryGetComponent(out EndlessFall fall))
            {
                fall = player.AddComponent<EndlessFall>();
                fall.Configure(streamer, noclip, LayerMask.GetMask("Default", "Ground"));
            }


            GameObject legacy = FindRequiredRoot(scene, "WorldStreamer");
            GameObject selectorObject = GetOrCreateRoot(scene, "WorldMode");
            if (!selectorObject.TryGetComponent(out WorldModeSelector selector))
            {
                selector = selectorObject.AddComponent<WorldModeSelector>();
                selector.Configure(WorldSettings.Default.GeneratorMode, legacy, world);
            }

            legacy.SetActive(false);
            world.SetActive(false);
        }

        // M4a'da kurulmuş sahneyi bir kez yükseltir: kapı materyali boşsa hem onu hem yeni dikey yarıçapı yazar.
        // Sonraki çalıştırmalarda kullanıcının değiştirdiği yarıçapa dokunulmaz.
        private static void UpgradeToDoors(ChunkStreamer3D streamer, Material door)
        {
            if (!AssignIfEmpty(streamer, "doorMaterial", door)) return;

            var serialized = new SerializedObject(streamer);
            serialized.FindProperty("verticalRadius").intValue = 5;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Portal sınırı 4'ten 8'e çıktı (gri perde düzeltmesi): sahnede eski varsayılan (4) duruyorsa yenisi yazılır.
        // Başka bir değere (kullanıcının seçtiği) dokunulmaz; tekrar çalıştırmak bir şey değiştirmez.
        private static void UpgradePortalHops(ChunkStreamer3D streamer)
        {
            const int OldDefault = 4;
            var serialized = new SerializedObject(streamer);
            SerializedProperty hops = serialized.FindProperty("maxPortalHops");
            if (hops == null) throw new InvalidOperationException("maxPortalHops alanı bulunamadı.");
            if (hops.intValue != OldDefault) return;

            hops.intValue = CellVisibility.DefaultMaxPortalHops;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool AssignIfEmpty(UnityEngine.Object component, string field, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException($"{field} alanı bulunamadı.");
            if (property.objectReferenceValue != null) return false;

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // Basılabilen her yüzey zemindir (M6a): CharacterMovement'ın groundMask'ine Default ve Ground eklenir.
        // Var olan başka layer'lar silinmez; tekrar çalıştırmak bir şey değiştirmez.
        private static void SetupGroundMask(GameObject player)
        {
            if (!player.TryGetComponent(out CharacterMovement movement)) return;

            int wanted = LayerMask.GetMask("Default", "Ground");
            var serialized = new SerializedObject(movement);
            SerializedProperty mask = serialized.FindProperty("groundMask");
            if (mask == null) throw new InvalidOperationException("groundMask alanı bulunamadı.");
            if ((mask.intValue & wanted) == wanted) return;

            mask.intValue |= wanted;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Oyuncu zaten spawn odasının içindeyse yeri değiştirilmez.
        private static void MovePlayerIntoSpawnRoom(Transform player)
        {
            PrismRoom room = SiteStructureSource.SpawnRoom;
            var footprint = new RoomFootprint();
            footprint.Compute(room);
            Vector3 position = player.position;
            bool isInside = footprint.ContainsInner(position.x, position.z) &&
                position.y > room.FloorYMeters && position.y < room.FloorYMeters + room.HeightMeters;
            if (!isInside) player.position = ChunkStreamer3D.SpawnPosition;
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
            MakeNeutral(material, name);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Düz, mat gri: parlama ve gökyüzü yansıması yok (yansıma griye renk katardı). Yalnızca alt katların
        // tavanı hafifçe ışır; kat 0'ın tavanı (CeilingTop) ışımaz.
        private static void MakeNeutral(Material material, string name)
        {
            float tone = name == "Wall" ? 0.75f : name == "Floor" ? 0.65f : name == "Door" ? 0.45f : 0.8f;
            float emission = name == "Ceiling" ? 0.25f : 0f;
            MakeMatte(material, new Color(tone, tone, tone), new Color(emission, emission, emission));
        }

        // Mat, yansımasız düz renk (kit malzemeleri de bununla kurulur). emission siyahsa ışımaz.
        internal static void MakeMatte(Material material, Color baseColor, Color emission)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_Color", baseColor);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Metallic", 0f);

            bool glows = emission.maxColorComponent > 0f;
            material.SetColor("_EmissionColor", emission);
            if (glows) material.EnableKeyword("_EMISSION");
            else material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = glows
                ? MaterialGlobalIlluminationFlags.RealtimeEmissive
                : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        private static GameObject GetOrCreateRoot(Scene scene, string name)
        {
            GameObject existing = FindRoot(scene, name);
            if (existing != null) return existing;

            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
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
