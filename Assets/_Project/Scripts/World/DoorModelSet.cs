using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kapı ve vent modelleri (kapı model standardı, DESIGN.md bölüm 15). Boş bırakılan parça aynı ölçülerde gri
    /// kutu olur. Pivot: zeminde (vent'te açıklığın altında), açıklığın ortasında, duvarın DIŞ yüzünde; odanın içi
    /// Unity'de -Z'dir. Çarpışma modelden değil standart ölçülerden gelir.
    /// </summary>
    [CreateAssetMenu(fileName = "DoorModels", menuName = "ProjectProceduralPlaytime/Door Model Set")]
    public sealed class DoorModelSet : ScriptableObject
    {
        [Tooltip("Door_Frame: iki direk (0.1 m) ve üst kiriş (0.1 m), dış yüzden 0.1-0.3 m içeride.")]
        [SerializeField] private GameObject doorFrame;

        [Tooltip("Door_Leaf_L: 0.9 x 2.4 x 0.1 m, açıklığın sol yarısı, dış yüzden 0-0.1 m içeride.")]
        [SerializeField] private GameObject doorLeafLeft;

        [Tooltip("Door_Leaf_R: 0.9 x 2.4 x 0.1 m, açıklığın sağ yarısı.")]
        [SerializeField] private GameObject doorLeafRight;

        [Tooltip("Vent_Frame: 1 x 1 m açıklığın 0.06 m'lik kenarı, dış yüzden 0.1-0.3 m içeride.")]
        [SerializeField] private GameObject ventFrame;

        [Tooltip("Vent_Cover: 0.88 x 0.88 x 0.04 m, dış yüzden 0.1-0.14 m içeride.")]
        [SerializeField] private GameObject ventCover;

        public GameObject DoorFrame => doorFrame;
        public GameObject DoorLeafLeft => doorLeafLeft;
        public GameObject DoorLeafRight => doorLeafRight;
        public GameObject VentFrame => ventFrame;
        public GameObject VentCover => ventCover;

        /// <summary>Testler ve kurulum için.</summary>
        public void Configure(GameObject doorFrame, GameObject doorLeafLeft, GameObject doorLeafRight, GameObject ventFrame, GameObject ventCover)
        {
            this.doorFrame = doorFrame;
            this.doorLeafLeft = doorLeafLeft;
            this.doorLeafRight = doorLeafRight;
            this.ventFrame = ventFrame;
            this.ventCover = ventCover;
        }

        /// <summary>
        /// Modellerin sınırlarını standart kutularla karşılaştırır (5 cm pay). Türkçe hata listesi döner; boşsa
        /// her şey yerinde. Eksenler ters aktarıldıysa (Blender'da +Z yukarı, odanın içi -Y) burada görünür.
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var boxes = new List<CoverBox>();
            CoverStandard.FrameBoxes(CoverStyle.SlidingPair, CoverStandard.DoorWidth, CoverStandard.DoorHeight, 0.3, false, boxes);
            Check(errors, "Door_Frame", doorFrame, boxes);
            CoverStandard.LeafBoxes(CoverStyle.SlidingPair, CoverStandard.DoorWidth, CoverStandard.DoorHeight, boxes);
            Check(errors, "Door_Leaf_L", doorLeafLeft, boxes.GetRange(0, 1));
            Check(errors, "Door_Leaf_R", doorLeafRight, boxes.GetRange(1, 1));
            CoverStandard.FrameBoxes(CoverStyle.SlidingSingle, CoverStandard.VentSize, CoverStandard.VentSize, 0.3, false, boxes);
            Check(errors, "Vent_Frame", ventFrame, boxes);
            CoverStandard.LeafBoxes(CoverStyle.SlidingSingle, CoverStandard.VentSize, CoverStandard.VentSize, boxes);
            Check(errors, "Vent_Cover", ventCover, boxes);
            return errors;
        }

        private static void Check(List<string> errors, string name, GameObject model, List<CoverBox> expected)
        {
            if (model == null) return;

            const float Margin = 0.05f;
            Bounds want = default;
            for (int i = 0; i < expected.Count; i++)
            {
                var b = new Bounds(
                    new Vector3((float)expected[i].Center.X, (float)expected[i].Center.Y, (float)expected[i].Center.Z),
                    new Vector3((float)expected[i].Size.X, (float)expected[i].Size.Y, (float)expected[i].Size.Z));
                if (i == 0) want = b;
                else want.Encapsulate(b);
            }

            want.Expand(2f * Margin);
            bool any = false;
            Bounds have = default;
            foreach (MeshFilter mesh in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.sharedMesh == null) continue;

                Bounds local = TransformBounds(model.transform, mesh.transform, mesh.sharedMesh.bounds);
                if (!any) have = local;
                else have.Encapsulate(local);
                any = true;
            }

            if (!any)
            {
                errors.Add($"{name}: modelde mesh yok.");
                return;
            }

            if (have.center.z > 0.05f)
            {
                errors.Add($"{name}: model odanın dışında (+Z). Odanın içi Unity'de -Z olmalı; Blender'da -Y. FBX ayarlarını rehberden kontrol et ya da modeli 180° döndür.");
            }

            if (!want.Contains(have.min) || !want.Contains(have.max))
            {
                errors.Add($"{name}: model standart ölçülerin dışında. Beklenen {Describe(want)}, model {Describe(have)} (metre; pivot zeminde, açıklığın ortasında, duvarın dış yüzünde olmalı).");
            }
        }

        private static Bounds TransformBounds(Transform root, Transform child, Bounds bounds)
        {
            Matrix4x4 m = root.worldToLocalMatrix * child.localToWorldMatrix;
            Vector3 min = bounds.min, max = bounds.max;
            var result = new Bounds(m.MultiplyPoint3x4(min), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                result.Encapsulate(m.MultiplyPoint3x4(p));
            }

            return result;
        }

        private static string Describe(Bounds b) =>
            $"x {b.min.x:F2}..{b.max.x:F2}, y {b.min.y:F2}..{b.max.y:F2}, z {b.min.z:F2}..{b.max.z:F2}";
    }
}
