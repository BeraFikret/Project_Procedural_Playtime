using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te bir sektör bağlantısı türü (Inspector). Yeni tür (teleferik, tren, yük asansörü) bir satırdır;
    /// geometrisi henüz yok (docs/ILERIDE.md). Core karşılığı FacilityLinkType.
    /// </summary>
    [Serializable]
    public sealed class LinkTypeData
    {
        public string id;
        public string name;
        public int minLengthMeters = 24;
        public int maxLengthMeters = 60;
        public float innerWidthMeters = 4f;
        public float innerHeightMeters = 3f;
        [UnityEngine.Tooltip("İzinli alanlar; boşsa hepsi.")]
        public string[] areas = new string[0];
        public int weight = 1;

        public FacilityLinkType ToLinkType() =>
            new FacilityLinkType(id, name, minLengthMeters, maxLengthMeters, innerWidthMeters, innerHeightMeters,
                new List<string>(areas ?? new string[0]), weight);

        public static LinkTypeData From(FacilityLinkType t)
        {
            var list = new List<string>(t.Areas);
            return new LinkTypeData
            {
                id = t.Id, name = t.Name, minLengthMeters = t.MinLengthMeters, maxLengthMeters = t.MaxLengthMeters,
                innerWidthMeters = (float)t.InnerWidthMeters, innerHeightMeters = (float)t.InnerHeightMeters, areas = list.ToArray(),
                weight = t.Weight,
            };
        }
    }
}
