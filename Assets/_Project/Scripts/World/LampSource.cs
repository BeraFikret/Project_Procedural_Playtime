using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Işık veren bir lamba (iki sıralı koridorda karşılıklı çift): yeri, yönü, gücü ve titreme payı.</summary>
    internal readonly struct LampSource
    {
        public LampSource(ulong id, ulong cellId, Vector3 position, Vector3 direction, float height, float steady, float flickering, float phase, int tint, bool isPair, float phaseB = 0f, float steadyB = 0f, float flickeringB = 0f, KitLampKind kind = KitLampKind.Tube)
        {
            Kind = kind;
            PhaseB = phaseB;
            SteadyB = steadyB;
            FlickeringB = flickeringB;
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

        public KitLampKind Kind { get; }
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

        /// <summary>Çiftin ikinci lambası: fazı ve toplamdaki payı (elektrik olayında ayrı titrer).</summary>
        public float PhaseB { get; }
        public float SteadyB { get; }
        public float FlickeringB { get; }

        /// <summary>Bu anki güç, titreme ve elektrik olayı dahil.</summary>
        public float PowerAt(LampOutage outage, string area, float time)
        {
            float power = 0f, steady = Steady - SteadyB, flickering = Flickering - FlickeringB;
            if (steady > 0f) power += steady * outage.Level(area, true, Phase, time);
            if (flickering > 0f) power += flickering * outage.Level(area, false, Phase, time);
            if (SteadyB > 0f) power += SteadyB * outage.Level(area, true, PhaseB, time);
            if (FlickeringB > 0f) power += FlickeringB * outage.Level(area, false, PhaseB, time);
            return power;
        }

        /// <summary>Alanın renk sırası (LampPalette).</summary>
        public int Tint { get; }

        /// <summary>Karşılıklı iki lambanın ortasında mı?</summary>
        public bool IsPair { get; }
    }
}
