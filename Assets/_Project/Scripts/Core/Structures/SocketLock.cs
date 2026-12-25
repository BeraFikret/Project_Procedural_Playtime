namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Bağlanamayan soketin durumu. Locked: kapak/kapı görünür, açılmaz, arkası boşluk göstermez. Sealed: açıklık
    /// hiç yapılmaz, duvar düz kalır.
    /// </summary>
    public enum SocketLock
    {
        None = 0,
        Locked = 1,
        Sealed = 2,
    }
}
