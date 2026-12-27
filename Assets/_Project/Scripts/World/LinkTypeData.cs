using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te bir sektör bağlantısı türü (Inspector): yatay koridor, merdiven ya da kare şaft. Yeni tür (teleferik,
    /// tren, yük asansörü) bir satırdır; geometrisi henüz yok (docs/ILERIDE.md). Core karşılığı FacilityLinkType.
    /// </summary>
    [Serializable]
    public sealed class LinkTypeData
    {
        public string id;
        public string name;
        public FacilityLinkKind kind = FacilityLinkKind.Horizontal;
        [UnityEngine.Tooltip("Yatayda metre, merdiven ve şaftta kat.")]
        public int min = 8;
        public int max = 40;
        public float innerWidthMeters = 4f;
        public float innerHeightMeters = 3f;
        [UnityEngine.Tooltip("İzinli hedef alanlar; boşsa hepsi.")]
        public string[] areas = new string[0];
        public int weight = 1;

        public FacilityLinkType ToLinkType() =>
            new FacilityLinkType(id, name, kind, min, max, innerWidthMeters, innerHeightMeters, new List<string>(areas ?? new string[0]), weight);

        public static LinkTypeData From(FacilityLinkType t)
        {
            var list = new List<string>(t.Areas);
            return new LinkTypeData
            {
                id = t.Id, name = t.Name, kind = t.Kind, min = t.Min, max = t.Max, innerWidthMeters = (float)t.InnerWidthMeters,
                innerHeightMeters = (float)t.InnerHeightMeters, areas = list.ToArray(), weight = t.Weight,
            };
        }
    }
}
