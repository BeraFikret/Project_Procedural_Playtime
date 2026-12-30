using System.IO;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// "Yerleşim Haritası Çıkar": verilen seed için spawn'dan başlayıp en yakın açılmamış kapıyı açar (varsayılan 400
    /// kez); güneyden ve batıdan birer yandan kesit ile her kat için üstten bir PNG yazar (proje kökünde Haritalar/, git dışı). Alan renkleri, ölçek çubuğu ve
    /// açıklama haritadadır. Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.FacilityMapMenu.ExportDefaultMaps
    /// </summary>
    public sealed class FacilityMapMenu : EditorWindow
    {
        public const string OutputFolder = "Haritalar";
        private static readonly int[] DefaultSeeds = { 12345, 0, -7 };

        [SerializeField] private int seed = 12345;
        [SerializeField] private int openings = 400;

        [MenuItem("Tools/ProjectProceduralPlaytime/Yerleşim Haritası Çıkar")]
        public static void Open() => GetWindow<FacilityMapMenu>("Yerleşim Haritası");

        private void OnGUI()
        {
            seed = EditorGUILayout.IntField("Seed", seed);
            openings = Mathf.Max(1, EditorGUILayout.IntField("Açılacak kapı", openings));
            if (GUILayout.Button("Haritayı çıkar", GUILayout.Height(28)))
            {
                string summary = Export(seed, openings);
                EditorUtility.RevealInFinder(Path.GetFullPath(OutputFolder));
                Debug.Log(summary);
            }
        }

        /// <summary>
        /// Üç örnek seed (batchmode): önceki haritalar silinir; ucu açık taşıyıcı ayak (DESIGN.md bölüm 19) için 1000 açılış,
        /// karışık sırayla (yakından gezen sıra uzaktaki büyük kapıya ve ayağın kapılarına nadiren varır), yalnızca yandan
        /// kesitler.
        /// </summary>
        public static void ExportDefaultMaps()
        {
            if (Directory.Exists(OutputFolder))
            {
                foreach (string old in Directory.GetFiles(OutputFolder, "*.png")) File.Delete(old);
            }

            foreach (int s in DefaultSeeds) Debug.Log(Export(s, 1000, false, true));
        }

        /// <summary>Haritayı yazar; ölçüm özetini döndürür. Sahneye ve asset'lere dokunmaz.</summary>
        /// <param name="sectionsOnly">Yalnızca iki yandan kesit (kat haritaları yazılmaz).</param>
        public static string Export(int worldSeed, int count, bool nearest = true, bool sectionsOnly = false)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            GrowthEngine engine = source.Growth(worldSeed);
            var explorer = new FacilityExplorer(engine);
            explorer.Open(count, nearest);
            Directory.CreateDirectory(OutputFolder);
            string title = $"SEED {worldSeed}, {count} ACILIS{(nearest ? string.Empty : " (KARISIK SIRA)")}";
            string tag = nearest ? $"{count}" : $"{count}_rastgele";
            WritePng(FacilitySection.Render(engine.Ledger, title, true), $"seed{worldSeed}_{tag}_guney.png");
            WritePng(FacilitySection.Render(engine.Ledger, title, false), $"seed{worldSeed}_{tag}_bati.png");
            int floor = 0;
            if (!sectionsOnly)
            {
                foreach (FacilityMapImage image in FacilityMap.Render(engine.Ledger, title))
                {
                    WritePng(image, $"seed{worldSeed}_{tag}_kat{floor++}_{image.FloorMeters:0.#}m.png");
                }
            }

            FacilityMetrics m = FacilityMetrics.Measure(engine.Ledger, explorer.Decisions, false);
            return $"Harita (seed {worldSeed}, {count} açılış): 2 kesit, {floor} kat, {Path.GetFullPath(OutputFolder)}. {m}; ayak {m.Supports} (kurulu {m.SupportsBuilt}, galeri {m.SupportGalleries})";
        }

        private static void WritePng(FacilityMapImage image, string name)
        {
            var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false);
            try
            {
                // Unity'de satır 0 alttadır: resim dikey çevrilir.
                var flipped = new byte[image.Rgba.Length];
                int row = image.Width * 4;
                for (int y = 0; y < image.Height; y++) System.Array.Copy(image.Rgba, y * row, flipped, (image.Height - 1 - y) * row, row);
                texture.LoadRawTextureData(flipped);
                texture.Apply();
                File.WriteAllBytes(Path.Combine(OutputFolder, name), texture.EncodeToPNG());
            }
            finally
            {
                DestroyImmediate(texture);
            }
        }
    }
}
