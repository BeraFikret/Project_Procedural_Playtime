namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>Kuralın etkisi.</summary>
    public enum LoreEffect
    {
        /// <summary>Hedefin ağırlığı çarpılır (çarpanlar birbiriyle çarpılır).</summary>
        Multiply = 0,

        /// <summary>Hedef seçilmez (çarpanları ezer). Her şey yasaklanırsa en düşük öncelikliden başlayarak gevşer.</summary>
        Forbid = 1,

        /// <summary>Hedef sıranın başında denenir (öncelik sırasıyla); sığmazsa olağan sıra.</summary>
        PreferFirst = 2,

        /// <summary>Yalnızca bilgi: kararın açıklamasına işaret düşer (ör. "kontrollü"); seçimi değiştirmez.</summary>
        Note = 3,
    }
}
