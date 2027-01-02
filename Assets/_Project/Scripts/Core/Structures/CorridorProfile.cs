namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Tesis koridorunun kesiti (DESIGN.md bölüm 25).</summary>
    public enum CorridorProfile
    {
        /// <summary>Biçim koridor kuralına bağlı değil (prefab modüller, sabit odalar): hiç katı eklenmez.</summary>
        None = 0,

        /// <summary>Dikdörtgen kesit; yalnızca dönüş kutuları kavis ya da pah alır.</summary>
        Plain = 1,

        /// <summary>Sığınak: üst köşeler 45° pahlı, altta dik eğim.</summary>
        Octagon = 2,

        /// <summary>Sığınak: üst köşeler yuvarlak, altta dik eğim.</summary>
        Vault = 3,
    }
}
