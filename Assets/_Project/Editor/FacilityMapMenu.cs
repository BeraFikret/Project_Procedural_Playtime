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
    /// kez) ve her kat için üstten bir PNG yazar (proje kökünde Haritalar/, git dışı). Alan renkleri, ölçek çubuğu ve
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

        /// <summary>Üç örnek seed (batchmode).</summary>
        public static void ExportDefaultMaps()
        {
            foreach (int s in DefaultSeeds) Debug.Log(Export(s, 400));
        }

        /// <summary>Haritayı yazar; ölçüm özetini döndürür. Sahneye ve asset'lere dokunmaz.</summary>
        public static string Export(int worldSeed, int count)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            GrowthEngine engine = source.Growth(worldSeed);
            var explorer = new FacilityExplorer(engine);
            explorer.Open(count, true);
            Directory.CreateDirectory(OutputFolder);
            int floor = 0;
            foreach (FacilityMapImage image in FacilityMap.Render(engine.Ledger, $"SEED {worldSeed}, {count} ACILIS"))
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
                    string path = Path.Combine(OutputFolder, $"seed{worldSeed}_kat{floor++}_{image.FloorMeters:0.#}m.png");
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }
                finally
                {
                    DestroyImmediate(texture);
                }
            }

            FacilityMetrics m = FacilityMetrics.Measure(engine.Ledger, explorer.Decisions, false);
            return $"Harita (seed {worldSeed}): {floor} kat, {Path.GetFullPath(OutputFolder)}. {m}";
        }
    }
}
