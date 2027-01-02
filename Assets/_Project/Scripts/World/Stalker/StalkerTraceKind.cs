namespace ProjectProceduralPlaytime.World
{
    /// <summary>Takipçinin bıraktığı iz türleri (DESIGN.md bölüm 24).</summary>
    public enum StalkerTraceKind
    {
        /// <summary>Uzaktaki sensörlü lamba kendi kendine yanar.</summary>
        Sensor = 0,

        /// <summary>Açık bırakılan kapı kapanır.</summary>
        Door = 1,

        /// <summary>Yakınındaki en çok 3 lamba kısaca titrer.</summary>
        Lamp = 2,

        /// <summary>Yanından geçtiği eşya kıpırdar.</summary>
        Prop = 3,

        /// <summary>Görülmüş bir sandalye, oda görünmezken yer değiştirir.</summary>
        Move = 4,

        None = 5,
    }
}
