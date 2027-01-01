namespace ProjectProceduralPlaytime.World
{
    /// <summary>Havuzdaki lamba ışığının görevi.</summary>
    internal enum LampLightKind
    {
        /// <summary>Gölgeli spot (yakın ve orta kademe): bütün katmanları aydınlatır, duvarı gölge keser.</summary>
        Shadowed,

        /// <summary>Gölgesiz spot (45 m'den sonra, uzak dilimler dahil): yalnızca hücresinin katmanı.</summary>
        Plain,

        /// <summary>Lambanın tavandaki parlaması: gölgesiz, kısa menzilli point.</summary>
        Glow,
    }
}
