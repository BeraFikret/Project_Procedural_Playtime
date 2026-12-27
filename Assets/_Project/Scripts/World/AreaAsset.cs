using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir tesis alanı (DESIGN.md bölüm 18): Assets/_Project/Prefabs/Alanlar/&lt;Alan&gt;/ klasöründe durur. O klasöre
    /// konup bake edilen modül otomatik bu alanın olur ("alan:&lt;id&gt;" etiketi). Renk yalnızca bilgidir (harita, HUD).
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectProceduralPlaytime/Area", fileName = "Alan")]
    public sealed class AreaAsset : ScriptableObject
    {
        [Tooltip("Kararlı kimlik (ör. laboratuvar). Değişirse dünyadaki kararlar değişir.")]
        [SerializeField] private string areaId = "";
        [SerializeField] private string displayName = "";
        [Tooltip("Erişim düzeyi: 0 halka açık … 3 gizli. Artan geçişte kontrol noktası konur.")]
        [SerializeField] private int access;
        [Tooltip("Yalnızca bilgi (harita, HUD).")]
        [SerializeField] private Color color = Color.white;
        [SerializeField] private int minRooms = 4;
        [SerializeField] private int maxRooms = 40;
        [Tooltip("Oda başına destek odası oranı (binde).")]
        [SerializeField] private int supportPerMille = 200;
        [SerializeField] private List<AreaNeighbourData> neighbours = new List<AreaNeighbourData>();
        [Tooltip("Yalnızca var olan bir sektörün ALTINA, inişle kurulur (Eski Tesis).")]
        [SerializeField] private bool onlyBelow;
        [Tooltip("Sektöründe alttaki (onlyBelow) alana derin iniş olasılığı (binde).")]
        [SerializeField] private int deepPerMille;

        public string AreaId => areaId;

        /// <summary>Asset'i Core alanıyla doldurur (Editor menüsü, testler).</summary>
        public void Fill(FacilityArea area)
        {
            areaId = area.Id;
            displayName = area.Name;
            access = area.Access;
            color = new Color32((byte)(area.ColorRgb >> 16), (byte)(area.ColorRgb >> 8), (byte)area.ColorRgb, 255);
            minRooms = area.MinRooms;
            maxRooms = area.MaxRooms;
            supportPerMille = area.SupportPerMille;
            onlyBelow = area.OnlyBelow;
            deepPerMille = area.DeepPerMille;
            neighbours = new List<AreaNeighbourData>();
            foreach (FacilityAreaLink link in area.Neighbours) neighbours.Add(new AreaNeighbourData { areaId = link.AreaId, weight = link.Weight });
        }

        public FacilityArea ToArea()
        {
            var links = new List<FacilityAreaLink>();
            foreach (AreaNeighbourData n in neighbours) links.Add(new FacilityAreaLink(n.areaId, n.weight));
            Color32 c = color;
            return new FacilityArea(areaId, string.IsNullOrEmpty(displayName) ? areaId : displayName, access, (c.r << 16) | (c.g << 8) | c.b,
                minRooms, maxRooms, supportPerMille, links, onlyBelow, deepPerMille);
        }
    }
}
