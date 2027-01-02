namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Parçanın duruşu. Devrik duruşlarda parça döner; yerden yüksekliği konuma eklenir (KitItem.Posed).</summary>
    public enum KitMount
    {
        /// <summary>Modelin kendi duruşu: +Y yukarı, duvara (ya da dışarı) bakan yüz +Z.</summary>
        Upright = 0,

        /// <summary>Tavana yatırılmış: modelin duvara değen yüzü (+Z) yukarı bakar (tavan lambası); eşyada yüzüstü.</summary>
        Ceiling = 1,

        /// <summary>Sırtüstü: modelin önü (-Z) yukarı bakar.</summary>
        Back = 2,

        /// <summary>Yan yatmış: +X yukarı bakar.</summary>
        Side = 3,

        /// <summary>Baş aşağı.</summary>
        Flipped = 4,
    }
}
