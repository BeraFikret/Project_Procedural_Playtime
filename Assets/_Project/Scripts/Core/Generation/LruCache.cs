using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Genel LRU önbellek. Dolunca en uzun süredir kullanılmayan atılır. Değer, anahtardan saf bir
    /// fonksiyonla üretilmelidir. Thread-safe değildir.
    /// </summary>
    public sealed class LruCache<TKey, TValue> where TKey : IEquatable<TKey>
    {
        private readonly Func<TKey, TValue> create;

        // Dictionary O(1) bulur; liste kullanım sırasını tutar (baş = en yeni, son = en eski).
        private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> nodesByKey =
            new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>();
        private readonly LinkedList<KeyValuePair<TKey, TValue>> usageOrder =
            new LinkedList<KeyValuePair<TKey, TValue>>();

        /// <summary>En fazla saklanacak değer sayısı.</summary>
        public int Capacity { get; }

        /// <summary>Şu an saklanan değer sayısı.</summary>
        public int Count => nodesByKey.Count;

        /// <summary>Önbellekten karşılanan istek sayısı.</summary>
        public long Hits { get; private set; }

        /// <summary>Üretim gerektiren istek sayısı.</summary>
        public long Misses { get; private set; }

        public LruCache(int capacity, Func<TKey, TValue> create)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Kapasite en az 1 olmalı.");
            }

            this.create = create ?? throw new ArgumentNullException(nameof(create));
            Capacity = capacity;
        }

        /// <summary>Değeri döndürür; önbellekte yoksa üretip saklar.</summary>
        public TValue Get(TKey key)
        {
            if (nodesByKey.TryGetValue(key, out LinkedListNode<KeyValuePair<TKey, TValue>> node))
            {
                Hits++;

                // Var olan düğüm taşınır; bu yolda bellek ayrılmaz.
                if (node != usageOrder.First)
                {
                    usageOrder.Remove(node);
                    usageOrder.AddFirst(node);
                }

                return node.Value.Value;
            }

            Misses++;
            TValue value = create(key);

            if (nodesByKey.Count >= Capacity)
            {
                nodesByKey.Remove(usageOrder.Last.Value.Key);
                usageOrder.RemoveLast();
            }

            nodesByKey.Add(key, usageOrder.AddFirst(new KeyValuePair<TKey, TValue>(key, value)));
            return value;
        }

        /// <summary>Anahtar saklanıyor mu? Kullanım sırasını ve sayaçları değiştirmez.</summary>
        public bool Contains(TKey key) => nodesByKey.ContainsKey(key);

        /// <summary>
        /// Başka yerde (ör. arka planda) üretilmiş değeri saklar; anahtar zaten varsa bir şey yapmaz. Değer,
        /// create'in bu anahtar için vereceğiyle aynı olmalıdır.
        /// </summary>
        public void Add(TKey key, TValue value)
        {
            if (nodesByKey.ContainsKey(key)) return;

            if (nodesByKey.Count >= Capacity)
            {
                nodesByKey.Remove(usageOrder.Last.Value.Key);
                usageOrder.RemoveLast();
            }

            nodesByKey.Add(key, usageOrder.AddFirst(new KeyValuePair<TKey, TValue>(key, value)));
        }

        /// <summary>Saklananları siler, Hits ve Misses sayaçlarını sıfırlar.</summary>
        public void Clear()
        {
            nodesByKey.Clear();
            usageOrder.Clear();
            Hits = 0;
            Misses = 0;
        }
    }
}
