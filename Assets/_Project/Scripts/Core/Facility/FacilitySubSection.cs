namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Alanın alt bölümü (ör. Gizli içinde Laboratuvar): kimlik, ad, klasör (Alanlar/&lt;Alan&gt;/&lt;Klasör&gt;) ve ağırlık.
    /// Alt bölüm klasöründeki modül yalnızca o alt bölümün sektörlerinde büyür. Değişmez.
    /// </summary>
    public sealed class FacilitySubSection
    {
        public FacilitySubSection(string id, string name, string folder, int weight)
        {
            Id = id ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Id : name;
            Folder = string.IsNullOrEmpty(folder) ? Id : folder;
            Weight = weight;
        }

        public string Id { get; }
        public string Name { get; }
        public string Folder { get; }
        public int Weight { get; }

        public override string ToString() => $"{Name} x{Weight}";
    }
}
