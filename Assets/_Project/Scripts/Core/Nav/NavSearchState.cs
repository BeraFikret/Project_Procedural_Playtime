namespace ProjectProceduralPlaytime.Core.Nav
{
    public enum NavSearchState
    {
        Idle = 0,
        Running = 1,
        Found = 2,

        /// <summary>Hedefe yol yok; hedefsiz aramada hiç kullanılmaz.</summary>
        Failed = 3,
    }
}
