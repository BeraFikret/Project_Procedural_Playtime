namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Oda ayak izinin biçimi. Hepsi dışbükeydir.</summary>
    public enum RoomShape
    {
        Rectangle = 0,

        /// <summary>Düzgün N-gen ("yuvarlak" oda).</summary>
        Round = 1,

        /// <summary>Köşeleri 45 derece pahlı dikdörtgen.</summary>
        Octagon = 2,
    }
}
