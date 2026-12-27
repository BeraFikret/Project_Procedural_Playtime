using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>AreaAsset'te bir alt bölüm (Inspector): kimlik, ad, klasör (Alanlar/&lt;Alan&gt;/&lt;Klasör&gt;) ve ağırlık. Core karşılığı FacilitySubSection.</summary>
    [Serializable]
    public sealed class SubSectionData
    {
        public string id;
        public string name;
        public string folder;
        public int weight = 1;
    }
}
