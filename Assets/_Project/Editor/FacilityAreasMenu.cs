using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>
    /// Tesis alanlarının klasörlerini (Assets/_Project/Prefabs/Alanlar/&lt;Alan&gt;/ ve alt bölümleri, örn.
    /// Alanlar/Gizli/Laboratuvar/), her alanın AreaAsset'ini ve tesis verisini (TesisVerisi.asset, LoreAsset) Unity API
    /// ile kurar. Tekrar çalıştırmak güvenlidir: güncel biçimdeki asset'e dokunmaz (kullanıcının değiştirdiği değerler
    /// kalır), yalnızca eksikleri ekler. Eski biçimdeki asset başlangıç verisiyle yenilenir; eski klasörler
    /// (TeknikLojistik, Laboratuvar, Yetimhane) içindekilerle birlikte yeni yerlerine taşınır.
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
            { FacilityCatalog.Personel, "Personel" },
            { FacilityCatalog.Lojistik, "Lojistik" },
            { FacilityCatalog.UstDuzey, "UstDuzey" },
            { FacilityCatalog.Gizli, "Gizli" },
            { FacilityCatalog.EskiTesis, "EskiTesis" },
        };

        // Eski yerleşimin klasörleri -> yeni yerleri (içindeki prefab'lar ve modüller de taşınır).
        private static readonly (string From, string To)[] Moves =
        {
            ("TeknikLojistik", "Lojistik"),
            ("Laboratuvar", "Gizli/Laboratuvar"),
            ("Yetimhane", "Gizli/Yetimhane"),
        };

        [MenuItem("Tools/ProjectProceduralPlaytime/Create Area Folders")]
        public static void CreateAreasMenu() => CreateAreas();

        /// <summary>Klasörleri, alan asset'lerini ve tesis verisini kurar; tesis verisini döndürür.</summary>
        public static LoreAsset CreateAreas()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs")) AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Alanlar");

            MoveOldFolders();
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
                else if (asset.DataVersion < AreaAsset.CurrentVersion)
                {
                    // Eski biçim (komşular yönsüz, alt bölüm yok): başlangıç verisiyle yenilenir.
                    asset.Fill(area);
                    EditorUtility.SetDirty(asset);
                }

                foreach (FacilitySubSection sub in area.SubSections)
                {
                    if (!AssetDatabase.IsValidFolder($"{path}/{sub.Folder}")) AssetDatabase.CreateFolder(path, sub.Folder);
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
            else if (data.DataVersion < LoreAsset.CurrentVersion || !SameAreas(data.Areas, areas))
            {
                if (data.DataVersion < LoreAsset.CurrentVersion && !data.TryUpgrade()) data.Fill(LoreCatalog.Default, FacilityCatalog.Default);
                data.SetAreas(areas);
                EditorUtility.SetDirty(data);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Tesis alanları hazır: {Root} ({areas.Count} alan, veri {DataPath}).");
            return data;
        }

        // Eski klasörü yeni yerine taşır (hedef yoksa); alt bölüm klasörlerine düşen eski Alan.asset'leri siler.
        private static void MoveOldFolders()
        {
            foreach ((string from, string to) in Moves)
            {
                string source = $"{Root}/{from}", target = $"{Root}/{to}";
                if (!AssetDatabase.IsValidFolder(source) || AssetDatabase.IsValidFolder(target)) continue;

                int slash = to.LastIndexOf('/');
                if (slash > 0 && !AssetDatabase.IsValidFolder($"{Root}/{to.Substring(0, slash)}"))
                {
                    AssetDatabase.CreateFolder(Root, to.Substring(0, slash));
                }

                string error = AssetDatabase.MoveAsset(source, target);
                if (!string.IsNullOrEmpty(error)) Debug.LogError($"Alan klasörü taşınamadı ({source} → {target}): {error}");
                else Debug.Log($"Alan klasörü taşındı: {source} → {target}");

                // Alt bölüm artık alan değildir: eski alan asset'i kalkar (alt bölüm verisi üst alanın AreaAsset'indedir).
                if (slash > 0 && AssetDatabase.LoadAssetAtPath<AreaAsset>($"{target}/{AreaFileName}") != null)
                {
                    AssetDatabase.DeleteAsset($"{target}/{AreaFileName}");
                }
            }
        }

        private static bool SameAreas(IReadOnlyList<AreaAsset> a, List<AreaAsset> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }

            return true;
        }

        /// <summary>
        /// Prefab'ın bulunduğu alan klasörünün alan kimliği (Prefabs/Alanlar/&lt;Alan&gt;/ ve alt klasörleri; klasördeki
        /// Alan.asset'ten). Alan klasöründe değilse null.
        /// </summary>
        public static string AreaIdOf(string assetPath)
        {
            AreaAsset area = AreaOf(assetPath, out _);
            return area != null && !string.IsNullOrEmpty(area.AreaId) ? area.AreaId : null;
        }

        /// <summary>
        /// Prefab'ın alt bölümü: Prefabs/Alanlar/&lt;Alan&gt;/&lt;Klasör&gt;/… ve klasör alanın alt bölümlerinden birinin
        /// klasörüyse onun kimliği; değilse null.
        /// </summary>
        public static string SubSectionOf(string assetPath)
        {
            AreaAsset area = AreaOf(assetPath, out string rest);
            if (area == null) return null;

            int slash = rest.IndexOf('/');
            if (slash <= 0) return null;

            string folder = rest.Substring(0, slash);
            foreach (SubSectionData sub in area.SubSections)
            {
                if (sub != null && sub.folder == folder) return sub.id;
            }

            return null;
        }

        // Yolun alan asset'i; rest: alan klasöründen sonrası.
        private static AreaAsset AreaOf(string assetPath, out string rest)
        {
            rest = null;
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith(Root + "/")) return null;

            string after = assetPath.Substring(Root.Length + 1);
            int slash = after.IndexOf('/');
            if (slash <= 0) return null;

            rest = after.Substring(slash + 1);
            return AssetDatabase.LoadAssetAtPath<AreaAsset>($"{Root}/{after.Substring(0, slash)}/{AreaFileName}");
        }
    }
}
