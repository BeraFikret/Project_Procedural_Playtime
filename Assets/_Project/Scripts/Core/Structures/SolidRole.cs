namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Katı neye katılır: görüntüye, çarpışmaya ya da ikisine.</summary>
    public enum SolidRole
    {
        /// <summary>Hem çizilir hem çarpışır (rampa, köprü, korkuluk).</summary>
        Both = 0,

        /// <summary>Yalnızca çizilir (merdiven basamakları).</summary>
        Visual = 1,

        /// <summary>Yalnızca çarpışır (basamakların altındaki düz eğik yüzey). Yalnızca yürünebilir katı olabilir.</summary>
        Collision = 2,

        /// <summary>Yalnızca çarpışan dik levha; duvar katmanındadır (sığınak kesitinin alt eğimi, DESIGN.md bölüm 25).</summary>
        Guard = 3,
    }
}
