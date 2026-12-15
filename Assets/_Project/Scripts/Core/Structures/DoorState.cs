namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Kapının durumu. "Kapanıyor" diye bir durum yoktur: kapı tamamen kapanana kadar Open kalır,
    /// yoksa aralıktan hâlâ görünen komşu oda kapanma başlar başlamaz kaybolurdu.
    /// </summary>
    public enum DoorState
    {
        Closed = 0,

        /// <summary>Açılma başladı; arkası artık görünür sayılır.</summary>
        Opening = 1,

        Open = 2,
    }
}
