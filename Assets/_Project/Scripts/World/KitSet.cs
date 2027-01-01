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
        public void UseWater(Material material) => water = material;

        /// <summary>Alan tablosunu başlangıç verisiyle doldurur (menü, tablo boşsa çağırır).</summary>
        public void FillDefaultAreas()
        {
            string[] ids =
            {
                FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.UstDuzey,
                FacilityCatalog.Gizli, FacilityCatalog.EskiTesis,
            };
            areas = Array.ConvertAll(ids, id =>
            {
                KitAreaRule rule = KitAreaTable.Default.Get(id);
                return new KitAreaRuleData(id, rule.Wear, rule.TrayPercent, rule.PipePercent, rule.Lighting);
            });
        }

        /// <summary>Işık sayıları boş olan alan satırlarını doldurur (menü çağırır).</summary>
        public void FillMissingLighting()
        {
            foreach (KitAreaRuleData area in areas) area.FillLighting();
        }

        public KitAreaTable BuildTable() =>
            areas.Length == 0 ? KitAreaTable.Default : new KitAreaTable(Array.ConvertAll(areas, a => a.ToRule()));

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
            return errors;
        }

        private void Check(List<string> errors, KitPart part, int axis, float min, float max)
        {
            if (!TryGet(part, out _)) return;

            Bounds b = BoundsOf(part);
            if (Mathf.Abs(b.min[axis] - min) <= Margin && Mathf.Abs(b.max[axis] - max) <= Margin) return;
            errors.Add($"{part}: {"xyz"[axis]} {b.min[axis]:F3}..{b.max[axis]:F3}, beklenen {min}..{max} m.");
        }
    }
}
