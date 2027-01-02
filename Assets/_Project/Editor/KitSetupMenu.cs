using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Koridor kitini kurar: FBX'teki parçalardan KitSet, düz renkli malzemeler ve sahne bağlantısı. Tekrar
    /// çalıştırılabilir: alan tablosu ve var olan malzemeler ezilmez.
    /// </summary>
    public static class KitSetupMenu
    {
        private const string ModelPath = "Assets/_Project/Models/Kit/Koridor_Kiti.fbx";
        private const string SecondModelPath = "Assets/_Project/Models/Kit/Koridor_Kiti_2.fbx";
        private const string ThirdModelPath = "Assets/_Project/Models/Kit/Koridor_Kiti_3.fbx";
        private const string KitPath = "Assets/_Project/Models/Kit/Koridor_Kiti.asset";
        private const string HaloShaderPath = "Assets/_Project/Shaders/LampHalo.shader";
        private const string WaterShaderPath = "Assets/_Project/Shaders/Water.shader";
        private const string MaterialsRoot = "Assets/_Project/Materials";
        private const string MaterialsFolder = MaterialsRoot + "/Kit";
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";
        private const string MirrorSuffix = "_Ayna";
        private const string Fallback = "Gri";
        private const string Glowing = "Lamba_Tup", Bulb = "Ampul", Emergency = "Acil", Xray = "Rontgen";

        // Motorun tavan ve duvar malzemesiyle çizilen yüzeyler (kopuklar).
        private static readonly Dictionary<string, string> Surfaces = new Dictionary<string, string>
        {
            { "Tavan_Yuzey", MaterialsRoot + "/Ceiling.mat" },
            { "Duvar_Yuzey", MaterialsRoot + "/Wall.mat" },
        };

        // FBX malzeme adı -> renk (LINEAR).
        private static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>
        {
            { "Kolon", new Color(.80f, .42f, .12f) },
            { "Kiris", new Color(.75f, .62f, .12f) },
            { "Lamba", new Color(.95f, .95f, .80f) },
            { Glowing, new Color(1f, .96f, .82f) },
            { "Tava", new Color(.12f, .45f, .70f) },
            { "Kablo", new Color(.03f, .03f, .04f) },
            { "Boru", new Color(.15f, .60f, .35f) },
            { "Izgara", new Color(.55f, .25f, .65f) },
            { "Korkuluk_Metal", new Color(.05f, .05f, .06f) },
            { "Korkuluk_Ahsap", new Color(.70f, .40f, .10f) },
            { "Kirik", new Color(.60f, .58f, .54f) },
            { "Tutamak", new Color(.35f, .20f, .10f) },
            { "Kanal", new Color(.45f, .50f, .55f) },
            { "Moloz", new Color(.50f, .47f, .42f) },
            { "Ray", new Color(.28f, .16f, .10f) },
            { "Ahsap", new Color(.45f, .28f, .14f) },
            { "Metal", new Color(.18f, .20f, .22f) },
            { "Kumas", new Color(.66f, .60f, .48f) },
            { "Karton", new Color(.55f, .40f, .22f) },
            { "Varil", new Color(.10f, .28f, .42f) },
            { Bulb, new Color(1f, .86f, .62f) },
            { Emergency, new Color(.85f, .06f, .04f) },
            { "Sari", new Color(.85f, .60f, .05f) },
            { "Cekirdek", new Color(.13f, .12f, .11f) },
            { "Celik", new Color(.40f, .42f, .43f) },
            { "Emaye", new Color(.62f, .64f, .58f) },
            { "Deri", new Color(.16f, .07f, .05f) },
            { "Perde", new Color(.45f, .55f, .48f) },
            { "Cam", new Color(.25f, .34f, .33f) },
            { "Ekran", new Color(.02f, .05f, .04f) },
            { Xray, new Color(.75f, .88f, .95f) },
            { "Pas", new Color(.26f, .13f, .07f) },
            { Fallback, new Color(.42f, .42f, .40f) },
        };

        // Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.KitSetupMenu.SetupKit
        [MenuItem("Tools/ProjectProceduralPlaytime/Kit Kur")]
        public static void SetupKit()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("Kit Play modunda kurulamaz.");
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new InvalidOperationException($"Kit modeli yok: {ModelPath}");

            KitSet set = GetOrCreateSet();
            var second = AssetDatabase.LoadAssetAtPath<GameObject>(SecondModelPath);
            if (second == null) throw new InvalidOperationException($"İkinci kit modeli yok: {SecondModelPath}");

            var third = AssetDatabase.LoadAssetAtPath<GameObject>(ThirdModelPath);
            if (third == null) throw new InvalidOperationException($"Üçüncü kit modeli yok: {ThirdModelPath}");

            KitPartData[] parts = ReadParts(model, second, third);
            Mesh mirror = UpdateMirror(set, parts, KitPart.Korkuluk_Uc);
            set.UseHandrailMirror(UpdateMirror(set, parts, KitPart.Tutamak_Uc));
            set.Configure(parts, mirror, false);
            List<string> errors = set.Validate();
            if (errors.Count > 0)
            {
                // Bütün parçalar 180° dönük geldiyse tek ayarla düzelir.
                set.Configure(parts, mirror, true);
                List<string> turned = set.Validate();
                if (turned.Count > 0)
                {
                    set.Configure(parts, mirror, false);
                    throw new InvalidOperationException("Kit eksenleri ya da ölçüleri uymuyor:\n" + string.Join("\n", errors) +
                        "\n180° dönük denendi:\n" + string.Join("\n", turned));
                }
            }

            if (set.AreaCount == 0) set.FillDefaultAreas();
            if (set.DecorCount == 0) set.FillDefaultDecor();
            set.UpgradeDecor();
            set.FillMissingLighting();
            set.UseWater(GetOrCreateWater());
            set.UseHaloShader(AssetDatabase.LoadAssetAtPath<Shader>(HaloShaderPath));
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            AssignToScene();
            set = AssetDatabase.LoadAssetAtPath<KitSet>(KitPath);
            Debug.Log($"Kit hazır: {set.PartCount} parça, turn180 = {set.Turn180}.");
        }

        private static KitSet GetOrCreateSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<KitSet>(KitPath);
            if (set != null) return set;

            set = ScriptableObject.CreateInstance<KitSet>();
            AssetDatabase.CreateAsset(set, KitPath);
            return set;
        }

        private static KitPartData[] ReadParts(params GameObject[] models)
        {
            var parts = new List<KitPartData>();
            bool nodesTurned = false;
            var filters = new List<MeshFilter>();
            foreach (GameObject source in models) filters.AddRange(source.GetComponentsInChildren<MeshFilter>(true));
            foreach (MeshFilter filter in filters)
            {
                if (!Enum.TryParse(filter.name, out KitPart _))
                {
                    Debug.LogWarning($"Kit: tanınmayan parça atlandı: {filter.name}");
                    continue;
                }

                // Çizim mesh'i doğrudan kullanır, düğümün dönüşü yok sayılır: Unity eksen farkını düğüme 180° Y dönüşü olarak
                // yazar. Bütün düğümler aynı olmalı (dönüşsüz ya da 180°); mesh'in kendi eksenini Validate denetler.
                Matrix4x4 m = filter.transform.root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));
                bool isTurned = Near(m, turn);
                if (!isTurned && !Near(m, Matrix4x4.identity) || parts.Count > 0 && isTurned != nodesTurned)
                {
                    throw new InvalidOperationException($"{filter.name}: FBX düğümünde beklenmeyen dönüş/ölçek/kayma var:\n{m}");
                }

                nodesTurned = isTurned;
                Material[] source = filter.GetComponent<MeshRenderer>().sharedMaterials;
                parts.Add(new KitPartData(filter.name, filter.sharedMesh,
                    Array.ConvertAll(source, s => GetOrCreateMaterial(s != null ? s.name : Fallback))));
            }

            Debug.Log($"Kit: FBX düğümleri {(nodesTurned ? "180° dönük" : "dönüşsüz")}; mesh doğrudan kullanılıyor.");
            parts.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return parts.ToArray();
        }

        private static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
            {
                if (Mathf.Abs(a[i] - b[i]) > 0.001f) return false;
            }

            return true;
        }

        // Uç parçasının X aynası KitSet'in alt varlığıdır (eksi ölçekli örnek yüzleri ters çizerdi).
        private static Mesh UpdateMirror(KitSet set, KitPartData[] parts, KitPart part)
        {
            KitPartData end = Array.Find(parts, p => p.Name == part.ToString());
            if (end == null) return null;

            string mirrorName = part + MirrorSuffix;
            Mesh mirror = null;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(KitPath))
            {
                if (asset is Mesh mesh && mesh.name == mirrorName) mirror = mesh;
            }

            bool isNew = mirror == null;
            if (isNew) mirror = new Mesh { name = mirrorName };
            mirror.Clear();
            mirror.vertices = Array.ConvertAll(end.Mesh.vertices, v => new Vector3(-v.x, v.y, v.z));
            mirror.normals = Array.ConvertAll(end.Mesh.normals, n => new Vector3(-n.x, n.y, n.z));
            mirror.uv = end.Mesh.uv;
            mirror.subMeshCount = end.Mesh.subMeshCount;
            for (int s = 0; s < end.Mesh.subMeshCount; s++)
            {
                int[] triangles = end.Mesh.GetTriangles(s);
                Array.Reverse(triangles);
                mirror.SetTriangles(triangles, s);
            }

            mirror.RecalculateBounds();
            if (isNew) AssetDatabase.AddObjectToAsset(mirror, set);
            EditorUtility.SetDirty(mirror);
            return mirror;
        }

        private static Material GetOrCreateMaterial(string fbxName)
        {
            if (Surfaces.TryGetValue(fbxName, out string surface)) return AssetDatabase.LoadAssetAtPath<Material>(surface) ?? throw new InvalidOperationException($"Malzeme yok: {surface}");

            string name = Colors.ContainsKey(fbxName) ? fbxName : Fallback;
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(MaterialsRoot, "Kit");

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP/Lit shader'ı bulunamadı.");

            // Kit RenderMeshInstanced ile çizilir: malzemede instancing açık olmalı.
            var material = new Material(shader) { enableInstancing = true };
            // _BaseColor sRGB, _EmissionColor (HDR) ise LINEAR saklanır.
            Color color = Colors[name].gamma;
            color.a = 1f;
            ProjectSetupMenu.MakeMatte(material, color, name == Glowing || name == Bulb || name == Emergency || name == Xray ? Colors[name] : Color.black);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material GetOrCreateWater()
        {
            string path = $"{MaterialsFolder}/Su.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(WaterShaderPath);
            if (shader == null) throw new InvalidOperationException($"Su shader'ı yok: {WaterShaderPath}");

            var material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void AssignToScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Sahne açılırken Unity kullanılmayan varlıkları boşaltır: kit sahneden sonra yüklenir.
            var set = AssetDatabase.LoadAssetAtPath<KitSet>(KitPath);
            if (set == null) throw new InvalidOperationException($"Kit yüklenemedi: {KitPath}");

            bool found = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ChunkStreamer3D streamer in root.GetComponentsInChildren<ChunkStreamer3D>(true))
                {
                    found = true;
                    var serialized = new SerializedObject(streamer);
                    SerializedProperty kit = serialized.FindProperty("kit");
                    if (kit.objectReferenceValue != null) continue;

                    kit.objectReferenceValue = set;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }

            if (!found) throw new InvalidOperationException("Sahnede ChunkStreamer3D yok; önce Setup Streaming Scene çalıştırılmalı.");
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Sahne kaydedilemedi.");
        }
    }
}
