namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Kapının o anki kilidi: sabit kilit ya da (M8) denenmiş ve arkasına bir şey sığmamış kapı.</summary>
    public interface IDoorLocks
    {
        bool IsLocked(in CellPortal portal, out string reason);
    }
}
