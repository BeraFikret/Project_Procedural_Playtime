using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Son kullanılan chunk'ları saklayan LRU önbellek. Dolunca en uzun süredir kullanılmayan atılır.
    /// Üretim saf olduğu için atılan chunk yeniden istendiğinde birebir aynı çıkar.
    /// Thread-safe değildir; tek thread'den kullanılmalıdır.
    /// </summary>
    public sealed class ChunkDataCache
    {
        private readonly WorldSettings settings;
        private readonly int worldSeed;

        // Dictionary O(1) bulur; liste kullanım sırasını tutar (baş = en yeni, son = en eski).
        private readonly Dictionary<ChunkCoord, LinkedListNode<ChunkData>> nodesByCoord;
        private readonly LinkedList<ChunkData> usageOrder = new LinkedList<ChunkData>();

        /// <summary>En fazla saklanacak chunk sayısı.</summary>
        public int Capacity { get; }

        /// <summary>Şu an saklanan chunk sayısı.</summary>
        public int Count => nodesByCoord.Count;

        /// <summary>Önbellekten karşılanan istek sayısı.</summary>
        public long Hits { get; private set; }

        /// <summary>Üretim gerektiren istek sayısı.</summary>
        public long Misses { get; private set; }

        public ChunkDataCache(int capacity, WorldSettings settings, int worldSeed)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite en az 1 olmalı.");
            }

            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.worldSeed = worldSeed;
            Capacity = capacity;
            nodesByCoord = new Dictionary<ChunkCoord, LinkedListNode<ChunkData>>();
        }

        /// <summary>Chunk'ı döndürür; önbellekte yoksa üretip saklar.</summary>
        public ChunkData Get(ChunkCoord coord)
        {
            if (nodesByCoord.TryGetValue(coord, out LinkedListNode<ChunkData> node))
            {
                Hits++;

                // Var olan düğüm taşınır; bu yolda bellek ayrılmaz.
                if (node != usageOrder.First)
                {
                    usageOrder.Remove(node);
                    usageOrder.AddFirst(node);
                }

                return node.Value;
            }

            Misses++;
            ChunkData data = ChunkGenerator.Generate(settings, worldSeed, coord);

            if (nodesByCoord.Count >= Capacity)
            {
                nodesByCoord.Remove(usageOrder.Last.Value.Coord);
                usageOrder.RemoveLast();
            }

            nodesByCoord.Add(coord, usageOrder.AddFirst(data));
            return data;
        }

        /// <summary>Saklanan chunk'ları siler, Hits ve Misses sayaçlarını sıfırlar.</summary>
        public void Clear()
        {
            nodesByCoord.Clear();
            usageOrder.Clear();
            Hits = 0;
            Misses = 0;
        }
    }
}
