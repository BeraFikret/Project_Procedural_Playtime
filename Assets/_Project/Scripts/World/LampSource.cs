using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Işık veren bir lamba (iki sıralı koridorda karşılıklı çift): yeri, yönü, gücü ve titreme payı.</summary>
    internal readonly struct LampSource
    {
        public LampSource(ulong id, ulong cellId, Vector3 position, Vector3 direction, float height, float steady, float flickering, float phase, int tint, bool isPair)
        {
            Id = id;
            CellId = cellId;
            Position = position;
            Direction = direction;
            Height = height;
            Steady = steady;
            Flickering = flickering;
            Phase = phase;
            Tint = tint;
            IsPair = isPair;
        }

        public ulong Id { get; }
        public ulong CellId { get; }
        public Vector3 Position { get; }
        public Vector3 Direction { get; }

        /// <summary>Lambanın aydınlattığı yükseklik (metre).</summary>
        public float Height { get; }

        /// <summary>Hiç kesilmeyen ve titreyen güç payı (tek lamba 1).</summary>
        public float Steady { get; }
        public float Flickering { get; }
        public float Phase { get; }

        /// <summary>Alanın renk sırası (LampPalette).</summary>
        public int Tint { get; }

        /// <summary>Karşılıklı iki lambanın ortasında mı?</summary>
        public bool IsPair { get; }
    }
}
