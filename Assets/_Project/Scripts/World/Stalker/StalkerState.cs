namespace ProjectProceduralPlaytime.World
{
    /// <summary>Takipçinin ne yaptığı (DESIGN.md bölüm 24).</summary>
    public enum StalkerState
    {
        /// <summary>40-80 m uzakta gezinir.</summary>
        Uzak = 0,

        /// <summary>Oyuncunun geçtiği yoldan, 18-35 m geriden gelir.</summary>
        Takip = 1,

        /// <summary>Oyuncunun baktığı yönde 20-40 m ileride, açılmış bir yerde bekler.</summary>
        Onde = 2,

        /// <summary>Oyuncu 12 m'ye yaklaştı: başka yoldan uzaklaşır.</summary>
        Cekilme = 3,

        /// <summary>Elektrik olayı sürüyor: 12-18 m'ye yaklaşır.</summary>
        Olay = 4,
    }
}
