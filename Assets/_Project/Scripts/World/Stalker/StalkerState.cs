namespace ProjectProceduralPlaytime.World
{
    /// <summary>Takipçinin ne yaptığı (DESIGN.md bölüm 24).</summary>
    public enum StalkerState
    {
        /// <summary>Alanın yerleşme uzaklığında gezinir (üstte 40-80, Gizli ve Eski Tesis'te 25-50 m).</summary>
        Uzak = 0,

        /// <summary>Oyuncunun geçtiği yoldan, 18-35 m geriden gelir.</summary>
        Takip = 1,

        /// <summary>Oyuncunun baktığı yönde 20-40 m ileride, açılmış bir yerde bekler.</summary>
        Onde = 2,

        /// <summary>Oyuncu alanın çekilme uzaklığına (12 / 9 / 7 m) yaklaştı: başka yoldan uzaklaşır.</summary>
        Cekilme = 3,

        /// <summary>Elektrik olayı sürüyor: 18 m'nin içine yaklaşır.</summary>
        Olay = 4,
    }
}
