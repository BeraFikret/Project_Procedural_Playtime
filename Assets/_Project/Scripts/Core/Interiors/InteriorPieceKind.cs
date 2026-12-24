namespace ProjectProceduralPlaytime.Core.Interiors
{
    public enum InteriorPieceKind
    {
        /// <summary>Düz yürünen plaka: sahanlık, köprü, balkon.</summary>
        Deck = 0,

        /// <summary>Eğimli merdiven kolu (en çok 32 derece); görünen basamaklar ve düz eğik çarpışma yüzeyi.</summary>
        Stair = 1,

        /// <summary>Duvar rampasının sahanlığından bandın ilk sahanlığına giden kısa köprü.</summary>
        Connector = 2,

        /// <summary>Yürünmeyen dolu beton kule dilimi (bant boyunca).</summary>
        Tower = 3,

        /// <summary>
        /// Zemine yakın merdivenin ya da sahanlığın altını zemine (Base) kadar dolduran yürünmeyen kütle; altında
        /// 2.5 m'den alçak boşluk kalmasın diye. Ayak izi ve yüzeyleri desteklediği parçanınkidir.
        /// </summary>
        Plinth = 4,
    }
}
