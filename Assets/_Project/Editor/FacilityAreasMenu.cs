using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Tesis alanlarının klasörlerini (Assets/_Project/Prefabs/Alanlar/&lt;Alan&gt;/), her birinin AreaAsset'ini ve tesis
    /// verisini (TesisVerisi.asset, LoreAsset) Unity API ile kurar. Tekrar çalıştırmak güvenlidir: var olan asset'e
    /// dokunmaz (kullanıcının değiştirdiği değerler kalır), yalnızca eksikleri ekler.
    /// Batchmode: -executeMethod ProjectProceduralPlaytime.EditorTools.FacilityAreasMenu.CreateAreas
    /// </summary>
    public static class FacilityAreasMenu
    {
        public const string Root = "Assets/_Project/Prefabs/Alanlar";
        public const string DataPath = Root + "/TesisVerisi.asset";
        public const string AreaFileName = "Alan.asset";

        // Alan kimliği -> klasör adı (ASCII).
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
        {
            { FacilityCatalog.HalkaAcik, "HalkaAcik" },
            { FacilityCatalog.Yetimhane, "Yetimhane" },
            { FacilityCatalog.Personel, "Personel" },
            { FacilityCatalog.Teknik, "TeknikLojistik" },
            { FacilityCatalog.Laboratuvar, "Laboratuvar" },
            { FacilityCatalog.Gizli, "Gizli" },
            { FacilityCatalog.EskiTesis, "EskiTesis" },
        };

        [MenuItem("Tools/ProjectProceduralPlaytime/Create Area Folders")]
        public static void CreateAreasMenu() => CreateAreas();

        /// <summary>Klasörleri, alan asset'lerini ve tesis verisini kurar; tesis verisini döndürür.</summary>
        public static LoreAsset CreateAreas()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs")) AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Alanlar");

            var areas = new List<AreaAsset>();
            foreach (FacilityArea area in FacilityCatalog.Default.Areas)
            {
                string folder = Folders.TryGetValue(area.Id, out string name) ? name : area.Id;
                string path = $"{Root}/{folder}";
                if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(Root, folder);

                string assetPath = $"{path}/{AreaFileName}";
                var asset = AssetDatabase.LoadAssetAtPath<AreaAsset>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<AreaAsset>();
                    asset.Fill(area);
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                areas.Add(asset);
            }

            var data = AssetDatabase.LoadAssetAtPath<LoreAsset>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LoreAsset>();
                data.Fill(LoreCatalog.Default, FacilityCatalog.Default);
                data.SetAreas(areas);
                AssetDatabase.CreateAsset(data, DataPath);
            }
            else if (data.Areas.Count == 0)
            {
                data.SetAreas(areas);
                EditorUtility.SetDirty(data);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Tesis alanları hazır: {Root} ({areas.Count} alan, veri {DataPath}).");
            return data;
        }

        /// <summary>
        /// Prefab'ın bulunduğu alan klasörünün alan kimliği (Prefabs/Alanlar/&lt;Alan&gt;/ ve alt klasörleri; klasördeki
        /// Alan.asset'ten). Alan klasöründe değilse null.
        /// </summary>
        public static string AreaIdOf(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith(Root + "/")) return null;

            string rest = assetPath.Substring(Root.Length + 1);
            int slash = rest.IndexOf('/');
            if (slash <= 0) return null;

            var area = AssetDatabase.LoadAssetAtPath<AreaAsset>($"{Root}/{rest.Substring(0, slash)}/{AreaFileName}");
            return area != null && !string.IsNullOrEmpty(area.AreaId) ? area.AreaId : null;
        }
    }
}
