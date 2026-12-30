namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Parçanın duruşu.</summary>
    public enum KitMount
    {
        /// <summary>Modelin kendi duruşu: +Y yukarı, duvara (ya da dışarı) bakan yüz +Z.</summary>
        Upright = 0,

        /// <summary>Tavana yatırılmış: modelin duvara değen yüzü (+Z) yukarı bakar (tavan lambası).</summary>
        Ceiling = 1,
    }
}
