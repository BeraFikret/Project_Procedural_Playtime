using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Boyalı parlak zemin (DESIGN.md bölüm 22): alan ve yıpranma basamağı başına bir malzeme. Renk alanın renginin koyu,
    /// soluk hâlidir; parlaklık alanın satırından gelir ve yıpranmayla azalır. Duvar ve tavan gri kalır. Malzemeler çalışırken
    /// üretilen kopyalardır. Lambalar kapalıyken (L) zemin eski gridir.
    /// </summary>
    internal sealed class FloorPalette
    {
        private const float Saturation = 0.4f, Value = 0.44f, BareTone = 0.5f;
        private const int WearStep = 5;

        private readonly WorldLedger ledger;
        private readonly KitHistory history;
        private readonly Material source;
        private readonly Dictionary<(string Area, int Step), (Material Material, Color Color, float Gloss)> made =
            new Dictionary<(string, int), (Material, Color, float)>();

        public FloorPalette(WorldLedger ledger, KitHistory history, Material source)
        {
            this.ledger = ledger;
            this.history = history;
            this.source = source;
        }

        private bool isLit;

        public bool IsLit
        {
            get => isLit;
            set
            {
                if (isLit == value) return;

                isLit = value;
                foreach ((Material material, Color color, float gloss) in made.Values) Show(material, color, gloss);
            }
        }

        /// <summary>Hücrenin alanı ve yıpranması; alanı olmayan yerde (taşıyıcı ayak, tesis dışı) false.</summary>
        public bool TryGetArea(ulong cellId, out string area, out int wear)
        {
            area = null;
            wear = 0;
            if (cellId == FacilityEntranceLayer.HallId)
            {
                area = ledger.Facility.Catalog.StartAreaId;
                return true;
            }

            if (!ledger.TryGetPiece(cellId, out GrowthPiece piece) || piece.Shape is FacilitySupportShape) return false;

            KitPieceState state = history.Get(piece.Index);
            area = state.AreaId;
            wear = state.Wear;
            return area != null;
        }

        /// <summary>Bundan parlak zemin yansıtır.</summary>
        public const float ReflectFrom = 0.3f;

        /// <summary>Hücrenin zemini yansıtıyor mu?</summary>
        public bool IsReflecting(ulong cellId)
        {
            Material floor = Of(cellId);
            return isLit && floor != source && floor != null && floor.GetFloat("_Smoothness") >= ReflectFrom;
        }

        /// <summary>Hücrenin zemini.</summary>
        public Material Of(ulong cellId)
        {
            if (source == null || !TryGetArea(cellId, out string area, out int wear)) return source;

            int step = Mathf.Max(0, wear - history.RuleOf(area).Wear) / WearStep;
            if (made.TryGetValue((area, step), out (Material Material, Color, float) known)) return known.Material;

            float gloss = history.DecorOf(area).FloorGloss * 0.01f;
            Color color = PaintOf(ledger.Facility.Catalog.Area(area)?.ColorRgb ?? 0x808080, gloss);
            gloss = Mathf.Max(0f, gloss - 0.01f * WearStep * step);
            var material = new Material(source) { name = $"Zemin {area} {step}", hideFlags = HideFlags.DontSave };
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_SpecularHighlights", 1f);
            made.Add((area, step), (material, color, gloss));
            Show(material, color, gloss);
            return material;
        }

        private void Show(Material material, Color color, float gloss)
        {
            material.SetColor("_BaseColor", isLit ? color : source.GetColor("_BaseColor"));
            material.SetFloat("_Smoothness", isLit ? gloss : 0f);

            // Ekran uzayı yansıması ortam yansımasının yerine geçer: parlak zeminde o da açılır.
            bool reflects = isLit && gloss >= ReflectFrom;
            material.SetFloat("_EnvironmentReflections", reflects ? 1f : 0f);
            if (reflects) material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            else material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        /// <summary>Alanın boyası (sRGB); parlaklığı düşük alanda boya dökülmüştür, altındaki gri görünür.</summary>
        internal static Color PaintOf(int rgb, float gloss)
        {
            Color.RGBToHSV(new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f), out float hue, out float saturation, out _);
            Color paint = Color.HSVToRGB(hue, Mathf.Min(Saturation, saturation * 2f), Value);
            Color result = Color.Lerp(new Color(BareTone, BareTone, BareTone), paint, Mathf.Clamp01((gloss - 0.05f) / 0.25f));
            result.a = 1f;
            return result;
        }

        public void Destroy()
        {
            foreach ((Material material, _, _) in made.Values) Object.Destroy(material);
            made.Clear();
        }
    }
}
