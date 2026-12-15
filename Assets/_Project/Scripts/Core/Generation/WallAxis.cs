namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>Bir hücrenin sahip olduğu iki kenar.</summary>
    public enum WallAxis
    {
        /// <summary>(x, y) ile (x, y+1) hücreleri arasındaki kenar.</summary>
        North,

        /// <summary>(x, y) ile (x+1, y) hücreleri arasındaki kenar.</summary>
        East,
    }
}
