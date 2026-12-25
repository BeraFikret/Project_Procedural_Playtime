namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Katman kimliğinden kararlı hash kanalı. Eski katmanlar HashChannel numaralarını korur; yenilerinin kanalı
    /// yalnızca kendi Id'sine bağlıdır, bu yüzden bir katman eklemek diğerlerinin sayılarını değiştirmez.
    /// </summary>
    public static class LayerChannels
    {
        /// <summary>Türetilen kanallar bu sayıdan başlar (HashChannel numaralarıyla çakışmaz).</summary>
        public const int FirstDerived = 1 << 20;

        /// <summary>FNV-1a (32 bit) ile Id'den kanal: FirstDerived..int.MaxValue.</summary>
        public static int FromId(string id)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in id)
                {
                    hash = (hash ^ c) * 16777619;
                }

                return FirstDerived + (int)(hash % (uint)(int.MaxValue - FirstDerived));
            }
        }
    }
}
