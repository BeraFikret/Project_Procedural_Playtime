using System;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Katman: derinlik aralığı (spawn'ın altında metre), erişim ve aydınlık. Erişim ve aydınlık şimdilik yalnızca
    /// bilgidir. Değişmez.
    /// </summary>
    public sealed class LoreLayer
    {
        public string Id { get; }
        public string Name { get; }
        public int TopMeters { get; }
        public int BottomMeters { get; }
        public int Access { get; }

        /// <summary>Bu derinlikten aşağıda erişim DeepAccess olur (yoksa int.MaxValue).</summary>
        public int DeepAccessFromMeters { get; }
        public int DeepAccess { get; }

        /// <summary>Katmanın üstünde ve altında aydınlık (0-1, arası doğrusal). Yalnızca bilgi.</summary>
        public double LightTop { get; }
        public double LightBottom { get; }

        public LoreLayer(string id, string name, int topMeters, int bottomMeters, int access, double lightTop, double lightBottom,
            int deepAccessFromMeters = int.MaxValue, int deepAccess = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Katmanın kimliği boş.", nameof(id));
            if (bottomMeters <= topMeters) throw new ArgumentException($"{id}: katmanın altı üstünden derin olmalı.");

            Id = id;
            Name = name ?? id;
            TopMeters = topMeters;
            BottomMeters = bottomMeters;
            Access = access;
            LightTop = lightTop;
            LightBottom = lightBottom;
            DeepAccessFromMeters = deepAccessFromMeters;
            DeepAccess = deepAccessFromMeters == int.MaxValue ? access : deepAccess;
        }

        public int AccessAt(int depthMeters) => depthMeters >= DeepAccessFromMeters ? DeepAccess : Access;

        public double LightAt(int depthMeters)
        {
            double t = (depthMeters - TopMeters) / (double)(BottomMeters - TopMeters);
            t = t < 0.0 ? 0.0 : t > 1.0 ? 1.0 : t;
            return LightTop + (LightBottom - LightTop) * t;
        }

        public override string ToString() => Name;
    }
}
