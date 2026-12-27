namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Bir noktanın bölge etiketi (Minecraft biyomu gibi; oda kararı değildir): katman, grup, departman ve o
    /// derinlikteki erişim. Değişmez.
    /// </summary>
    public readonly struct RegionLabel
    {
        public RegionLabel(LoreCatalog catalog, int layerIndex, int groupIndex, int departmentIndex, int access)
        {
            Catalog = catalog;
            LayerIndex = layerIndex;
            GroupIndex = groupIndex;
            DepartmentIndex = departmentIndex;
            Access = access;
        }

        public LoreCatalog Catalog { get; }
        public int LayerIndex { get; }
        public int GroupIndex { get; }
        public int DepartmentIndex { get; }
        public int Access { get; }

        public bool IsValid => Catalog != null;

        public LoreLayer Layer => Catalog.Layers[LayerIndex];
        public LoreGroup Group => Catalog.Groups[GroupIndex];
        public LoreDepartment Department => Catalog.Departments[DepartmentIndex];

        /// <summary>Kimliklerden biri (katman, grup ya da departman) bu mu? Modül etiketleri böyle eşleşir.</summary>
        public bool Has(string id) => IsValid && (Layer.Id == id || Group.Id == id || Department.Id == id);

        /// <summary>"Kısıtlı / Araştırma / Laboratuvarlar, erişim 1" (HUD; çağrıldığında metin üretir).</summary>
        public override string ToString() =>
            IsValid ? $"{Layer.Name} / {Group.Name} / {Department.Name}, erişim {Access}" : "bölge yok";
    }
}
