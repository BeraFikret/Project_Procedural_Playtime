using ProjectProceduralPlaytime.Core.Modules;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Hazır modülün alanı, alt bölümü ve rolü etiketlerinden okunur: "alan:&lt;kimlik&gt;" (bake, prefab'ın
    /// Alanlar/&lt;Alan&gt;/ klasöründen yazar), "bolum:&lt;kimlik&gt;" (Alanlar/&lt;Alan&gt;/&lt;Alt bölüm&gt;/ klasöründen) ve
    /// "rol:&lt;rol&gt;" (ModuleAuthoring'in rol alanı). Alanı olmayan modül tesiste büyümez; alt bölümü olan modül
    /// yalnızca o alt bölümün sektörlerinde büyür.
    /// </summary>
    public static class FacilityModules
    {
        public const string AreaPrefix = "alan:";
        public const string RolePrefix = "rol:";
        public const string SubSectionPrefix = "bolum:";

        public const string RoleRoom = "oda";
        public const string RoleSupport = "destek";
        public const string RoleHub = "merkez";
        public const string RoleCorridor = "koridor";
        public const string RoleCheckpoint = "kontrol";
        public const string RoleLanding = "inis";

        /// <summary>Rol listesi (Inspector sırası).</summary>
        public static readonly string[] Roles = { RoleRoom, RoleSupport, RoleHub, RoleCorridor, RoleCheckpoint, RoleLanding };

        public static string AreaOf(ModuleDefinition module) => Find(module, AreaPrefix);

        /// <summary>Alt bölüm etiketi; yoksa null (alanın bütün sektörlerinde büyür).</summary>
        public static string SubSectionOf(ModuleDefinition module) => Find(module, SubSectionPrefix);

        /// <summary>Rol etiketi yoksa "oda".</summary>
        public static string RoleOf(ModuleDefinition module) => Find(module, RolePrefix) ?? RoleRoom;

        private static string Find(ModuleDefinition module, string prefix)
        {
            if (module == null) return null;

            foreach (string tag in module.Tags)
            {
                if (tag != null && tag.StartsWith(prefix, System.StringComparison.Ordinal)) return tag.Substring(prefix.Length);
            }

            return null;
        }
    }
}
