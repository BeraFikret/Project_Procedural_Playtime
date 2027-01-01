namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Taşıyıcı ayaktaki lambanın yeri.</summary>
    public enum SupportLampKind
    {
        /// <summary>Büyük kapının iki yanındaki çiftten biri.</summary>
        Door = 0,

        /// <summary>Rampanın dış duvarında.</summary>
        Ramp = 1,

        /// <summary>Bağlantı köprüsünün rampaya değen ucunda, korkuluğun üstünde.</summary>
        Catwalk = 2,

        /// <summary>Asılı küpün altında.</summary>
        Cube = 3,

        /// <summary>En üst kapının yukarısında, çıplak duvarda.</summary>
        Upper = 4,
    }
}
