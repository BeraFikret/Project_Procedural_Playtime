using System;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Departman grubu: hangi katmanlarda olduğu, isteğe bağlı derinlik aralığı (metre, ikisi dahil), renk (yalnızca
    /// bilgi, "#RRGGBB") ve seçilme ağırlığı. Değişmez.
    /// </summary>
    public sealed class LoreGroup
    {
        private readonly string[] layers;

        public string Id { get; }
        public string Name { get; }
        public string Color { get; }
        public int Weight { get; }
        public int MinDepthMeters { get; }
        public int MaxDepthMeters { get; }
        public string[] Layers => (string[])layers.Clone();

        public LoreGroup(string id, string name, string color, int weight, string[] layers, int minDepthMeters = int.MinValue,
            int maxDepthMeters = int.MaxValue)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Grubun kimliği boş.", nameof(id));
            if (weight <= 0) throw new ArgumentException($"{id}: grubun ağırlığı pozitif olmalı.");
            if (layers == null || layers.Length == 0) throw new ArgumentException($"{id}: grubun katmanı yok.");

            Id = id;
            Name = name ?? id;
            Color = color ?? "#808080";
            Weight = weight;
            this.layers = (string[])layers.Clone();
            MinDepthMeters = minDepthMeters;
            MaxDepthMeters = maxDepthMeters;
        }

        public bool IsInLayer(string layerId) => Array.IndexOf(layers, layerId) >= 0;

        /// <summary>Bu katmanda ve derinlikte bulunabilir mi?</summary>
        public bool Allows(string layerId, int depthMeters) =>
            IsInLayer(layerId) && depthMeters >= MinDepthMeters && depthMeters <= MaxDepthMeters;

        /// <summary>Derinlik sınırı yok mu (katmanın her yerinde olabilir)?</summary>
        public bool IsUnbounded => MinDepthMeters == int.MinValue && MaxDepthMeters == int.MaxValue;

        public override string ToString() => Name;
    }
}
