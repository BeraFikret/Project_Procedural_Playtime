using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Koridor ve merdiven kitinin modelleri, malzemeleri ve alan tablosu (DESIGN.md bölüm 20). "Kit Kur" menüsü FBX'ten
    /// doldurur. Eksen: +X parça boyunca, +Y yukarı, odanın içi -Z, duvara değen yüz z = 0; tavan parçalarının üstü y = 0.
    /// </summary>
    [CreateAssetMenu(fileName = "Kit", menuName = "ProjectProceduralPlaytime/Kit Set")]
    public sealed class KitSet : ScriptableObject
    {
        private const float Margin = 0.02f;

        [Tooltip("Bütün parçalar Y çevresinde 180° dönük geldiyse açılır.")]
        [SerializeField] private bool turn180;
        [SerializeField] private KitPartData[] parts = Array.Empty<KitPartData>();
        [Tooltip("Korkuluk_Uc'un X'te aynası (öbür uç için); menü üretir.")]
        [SerializeField] private Mesh mirroredRailEnd;
        [Tooltip("Alan başına temel yıpranma, kablo tavası ve boru şansı.")]
        [SerializeField] private KitAreaRuleData[] areas = Array.Empty<KitAreaRuleData>();

        [Tooltip("Alan başına ikinci kit satırı: su, tutamak, havalandırma, ray, eşya, ışıklı parçalar.")]
        [SerializeField] private KitDecorRuleData[] decor = Array.Empty<KitDecorRuleData>();

        [SerializeField, HideInInspector] private int decorVersion;

        [Tooltip("Tutamak_Uc'un X'te aynası; menü üretir.")]
        [SerializeField] private Mesh mirroredHandrailEnd;

        [Tooltip("Taşıyıcı ayağın ışık satırı: zifiri karanlık ve seyrek lambalar.")]
        [SerializeField] private SupportLightData support = new SupportLightData();

        [Tooltip("Lamba halelerinin shader'ı (Shaders/LampHalo); menü doldurur.")]
        [SerializeField] private Shader haloShader;

        [Tooltip("Zemindeki suyun malzemesi (Shaders/Water); menü doldurur. Boşsa su çizilmez.")]
        [SerializeField] private Material water;

        public Material Water => water;
        public SupportLightData Support => support;
        public Shader HaloShader => haloShader;
        public bool Turn180 => turn180;
        public Mesh MirroredRailEnd => mirroredRailEnd;
        public Mesh MirroredHandrailEnd => mirroredHandrailEnd;
        public int DecorCount => decor.Length;
        public int PartCount => parts.Length;
        public int AreaCount => areas.Length;

        /// <summary>Menü ve testler için.</summary>
        public void Configure(KitPartData[] parts, Mesh mirroredRailEnd, bool turn180)
        {
            this.parts = parts;
            this.mirroredRailEnd = mirroredRailEnd;
            this.turn180 = turn180;
        }

        /// <summary>Menü için.</summary>
        public void UseHaloShader(Shader shader) => haloShader = shader;

        /// <summary>Menü için.</summary>
        public void UseHandrailMirror(Mesh mesh) => mirroredHandrailEnd = mesh;

        /// <summary>Menü için.</summary>
        public void UseWater(Material material) => water = material;

        /// <summary>Alan tablosunu başlangıç verisiyle doldurur (menü, tablo boşsa çağırır).</summary>
        public void FillDefaultAreas()
        {
            areas = Array.ConvertAll(DefaultIds, id =>
            {
                KitAreaRule rule = KitAreaTable.Default.Get(id);
                return new KitAreaRuleData(id, rule.Wear, rule.TrayPercent, rule.PipePercent, rule.Lighting);
            });
        }

        /// <summary>İkinci kit tablosunu başlangıç verisiyle doldurur (menü, tablo boşsa çağırır).</summary>
        public void FillDefaultDecor()
        {
            decor = Array.ConvertAll(DefaultIds, id => new KitDecorRuleData(id, KitDecorRule.DefaultOf(id)));
            decorVersion = DecorVersion;
        }

        private const int DecorVersion = 2;

        /// <summary>Eski satırlara sonradan gelen sayıları ekler (menü çağırır); öbür değişiklikler kalır.</summary>
        public void UpgradeDecor()
        {
            if (decorVersion < 1) foreach (KitDecorRuleData row in decor) row.UpgradeFloorAndLamps();
            if (decorVersion < 2) foreach (KitDecorRuleData row in decor) row.UpgradeRoomSets();
            decorVersion = DecorVersion;
        }

        /// <summary>Işık sayıları boş olan alan satırlarını doldurur (menü çağırır).</summary>
        public void FillMissingLighting()
        {
            foreach (KitAreaRuleData area in areas) area.FillLighting();
        }

        public KitAreaTable BuildTable()
        {
            if (decor.Length == 0) return BuildTable(null);

            var rows = new Dictionary<string, KitDecorRule>();
            foreach (KitDecorRuleData row in decor) rows[row.AreaId] = row.ToRule();
            return BuildTable(id => id != null && rows.TryGetValue(id, out KitDecorRule rule) ? rule : KitDecorRule.None);
        }

        /// <summary>İkinci kit satırları dışarıdan (testler kit 2'yi böyle kapatır).</summary>
        public KitAreaTable BuildTable(Func<string, KitDecorRule> decorOf) => areas.Length == 0 && decorOf == null
            ? KitAreaTable.Default
            : new KitAreaTable(areas.Length == 0 ? Array.ConvertAll(DefaultIds, KitAreaTable.Default.Get) : Array.ConvertAll(areas, a => a.ToRule()), decorOf);

        private static readonly string[] DefaultIds =
        {
            FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.UstDuzey,
            FacilityCatalog.Gizli, FacilityCatalog.EskiTesis,
        };

        public bool TryGet(KitPart part, out KitPartData data)
        {
            string name = part.ToString();
            foreach (KitPartData candidate in parts)
            {
                if (candidate.Name != name) continue;

                data = candidate;
                return candidate.Mesh != null;
            }

            data = null;
            return false;
        }

        /// <summary>Modelin kit eksenlerindeki sınırları (turn180 uygulanmış).</summary>
        public Bounds BoundsOf(KitPart part)
        {
            if (!TryGet(part, out KitPartData data)) return default;

            Bounds b = data.Mesh.bounds;
            return turn180 ? new Bounds(new Vector3(-b.center.x, b.center.y, -b.center.z), b.size) : b;
        }

        /// <summary>Çarpışan gövdenin sınırları: yerde sürünen kablo sayılmaz (projektör).</summary>
        public Bounds SolidBoundsOf(KitPart part)
        {
            if (!TryGet(part, out KitPartData data) || Array.FindIndex(data.Materials, IsCable) < 0) return BoundsOf(part);

            Bounds b = default;
            bool any = false;
            for (int i = 0; i < data.Mesh.subMeshCount; i++)
            {
                if (i < data.Materials.Length && IsCable(data.Materials[i])) continue;

                Bounds own = data.Mesh.GetSubMesh(i).bounds;
                if (any) b.Encapsulate(own);
                else b = own;
                any = true;
            }

            if (!any) return BoundsOf(part);
            return turn180 ? new Bounds(new Vector3(-b.center.x, b.center.y, -b.center.z), b.size) : b;
        }

        private static bool IsCable(Material material) => material != null && material.name == "Kablo";

        /// <summary>Eksikleri ve eksen/ölçü sapmalarını Türkçe listeler; boşsa her şey yerinde.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            foreach (KitPart part in (KitPart[])Enum.GetValues(typeof(KitPart)))
            {
                if (!TryGet(part, out KitPartData data))
                {
                    errors.Add($"{part}: modeli yok.");
                    continue;
                }

                if (data.Materials == null || data.Materials.Length != data.Mesh.subMeshCount || Array.IndexOf(data.Materials, null) >= 0)
                {
                    errors.Add($"{part}: {data.Mesh.subMeshCount} malzeme olmalı.");
                }
            }

            if (mirroredRailEnd == null) errors.Add("Korkuluk_Uc'un aynası yok; Kit Kur menüsünü çalıştır.");
            if (mirroredHandrailEnd == null) errors.Add("Tutamak_Uc'un aynası yok; Kit Kur menüsünü çalıştır.");
            Check(errors, KitPart.Tutamak_Duz, 0, -0.5f, 0.5f);
            Check(errors, KitPart.Kanal_Duz, 0, -0.5f, 0.5f);
            Check(errors, KitPart.Ray_Duz, 2, -0.75f, 0.75f);
            Check(errors, KitPart.Kiris_Uc, 0, 0f, 0.5f);
            Check(errors, KitPart.Kiris_Uc, 1, -0.35f, 0f);
            Check(errors, KitPart.Kolon_Kaide, 1, 0f, 0.5f);
            Check(errors, KitPart.Kolon_Kaide, 2, -0.25f, 0f);
            Check(errors, KitPart.Izgara, 2, -0.056f, 0f);
            Check(errors, KitPart.Lamba_Floresan, 0, -0.6f, 0.6f);
            Check(errors, KitPart.Lamba_Floresan, 2, -0.08f, 0f);
            Check(errors, KitPart.Lamba_Tavan_Bozuk, 0, -0.6f, 0.6f);
            Check(errors, KitPart.Lamba_Tavan_Bozuk, 1, -0.05f, 0.05f);
            Check(errors, KitPart.Lamba_Tavan_Bozuk, 2, -0.53f, 0f);
            Check(errors, KitPart.Tavan_Krater_A, 0, -0.8f, 0.8f);
            Check(errors, KitPart.Tavan_Krater_A, 1, -0.45f, 0.2f);
            Check(errors, KitPart.Tavan_Krater_A, 2, -0.6f, 0.6f);
            Check(errors, KitPart.Duvar_Krater, 0, -0.6f, 0.6f);
            Check(errors, KitPart.Duvar_Krater, 1, -0.45f, 0.45f);
            Check(errors, KitPart.Duvar_Krater, 2, -0.13f, 0.16f);
            Check(errors, KitPart.Cokme_5x4, 0, -2.5f, 2.5f, 0.06f);
            Check(errors, KitPart.Cokme_5x4, 1, 0f, 4f);
            Check(errors, KitPart.Cokme_5x4, 2, -2.9f, 2.9f, 0.12f);
            return errors;
        }

        private void Check(List<string> errors, KitPart part, int axis, float min, float max, float margin = Margin)
        {
            if (!TryGet(part, out _)) return;

            Bounds b = BoundsOf(part);
            if (Mathf.Abs(b.min[axis] - min) <= margin && Mathf.Abs(b.max[axis] - max) <= margin) return;
            errors.Add($"{part}: {"xyz"[axis]} {b.min[axis]:F3}..{b.max[axis]:F3}, beklenen {min}..{max} m.");
        }
    }
}
