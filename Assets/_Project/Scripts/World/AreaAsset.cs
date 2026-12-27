using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir tesis alanı (DESIGN.md bölüm 18): Assets/_Project/Prefabs/Alanlar/&lt;Alan&gt;/ klasöründe durur. O klasöre
    /// konup bake edilen modül otomatik bu alanın olur ("alan:&lt;id&gt;" etiketi); alt bölüm klasöründeki modül ayrıca
    /// "bolum:&lt;id&gt;" alır. Renk yalnızca bilgidir (harita, HUD).
    /// </summary>
    [CreateAssetMenu(menuName = "ProjectProceduralPlaytime/Area", fileName = "Alan")]
    public sealed class AreaAsset : ScriptableObject
    {
        /// <summary>Verinin biçimi: daha eski asset'i alan menüsü başlangıç verisiyle yeniler.</summary>
        public const int CurrentVersion = 2;

        [Tooltip("Kararlı kimlik (ör. lojistik). Değişirse dünyadaki kararlar değişir.")]
        [SerializeField] private string areaId = "";
        [SerializeField] private string displayName = "";
        [Tooltip("Erişim düzeyi: 0 halka açık … 4 eski tesis. Artan geçişte kontrol noktası konur.")]
        [SerializeField] private int access;
        [Tooltip("Yalnızca bilgi (harita, HUD).")]
        [SerializeField] private Color color = Color.white;
        [SerializeField] private int minRooms = 3;
        [SerializeField] private int maxRooms = 20;
        [Tooltip("Oda başına destek odası oranı (binde).")]
        [SerializeField] private int supportPerMille = 200;
        [Tooltip("Buradan gidilebilen alanlar: yön (yan, aşağı, yukarı) ve ağırlık.")]
        [SerializeField] private List<AreaNeighbourData> neighbours = new List<AreaNeighbourData>();
        [Tooltip("Çevrede bunlardan biri varsa bu alan gelemez.")]
        [SerializeField] private List<string> forbidden = new List<string>();
        [Tooltip("Aynı alana yan bağlantının yine de merdiven ya da şaft olma olasılığı (binde).")]
        [SerializeField] private int verticalPerMille;
        [Tooltip("Alt bölümler (Alanlar/<Alan>/<Klasör>/).")]
        [SerializeField] private List<SubSectionData> subSections = new List<SubSectionData>();
        [SerializeField, HideInInspector] private int dataVersion;

        public string AreaId => areaId;
        public int DataVersion => dataVersion;
        public IReadOnlyList<SubSectionData> SubSections => subSections;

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
            verticalPerMille = area.VerticalPerMille;
            neighbours = new List<AreaNeighbourData>();
            foreach (FacilityAreaLink link in area.Neighbours)
            {
                neighbours.Add(new AreaNeighbourData { areaId = link.AreaId, direction = link.Direction, weight = link.Weight });
            }

            forbidden = new List<string>(area.Forbidden);
            subSections = new List<SubSectionData>();
            foreach (FacilitySubSection s in area.SubSections)
            {
                subSections.Add(new SubSectionData { id = s.Id, name = s.Name, folder = s.Folder, weight = s.Weight });
            }

            dataVersion = CurrentVersion;
        }

        public FacilityArea ToArea()
        {
            var links = new List<FacilityAreaLink>();
            foreach (AreaNeighbourData n in neighbours) links.Add(new FacilityAreaLink(n.areaId, n.direction, n.weight));
            var subs = new List<FacilitySubSection>();
            foreach (SubSectionData s in subSections) subs.Add(new FacilitySubSection(s.id, s.name, s.folder, s.weight));
            Color32 c = color;
            return new FacilityArea(areaId, string.IsNullOrEmpty(displayName) ? areaId : displayName, access, (c.r << 16) | (c.g << 8) | c.b,
                minRooms, maxRooms, supportPerMille, links, forbidden, verticalPerMille, subs);
        }
    }
}
