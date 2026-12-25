using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ProjectProceduralPlaytime.Core.Pooling
{
    /// <summary>
    /// Nesne havuzu: işi biten nesneleri saklar ve yeniden verir. En fazla MaxRetained kadar
    /// boştaki nesneyi tutar, fazlasını yok eder. Thread-safe değildir.
    /// </summary>
    public sealed class SimplePool<T> where T : class
    {
        private readonly Func<T> create;
        private readonly Action<T> onGet;
        private readonly Action<T> onRelease;
        private readonly Action<T> onDestroy;

        private readonly Stack<T> inactive = new Stack<T>();

        // Kullanımdaki nesneler; çift Release'i ve havuza ait olmayan nesneyi yakalar.
        private readonly HashSet<T> active = new HashSet<T>(new ReferenceComparer());

        /// <summary>Boşta tutulacak en fazla nesne sayısı (RetainsPeak ise en az bu kadar).</summary>
        public int MaxRetained { get; }

        /// <summary>
        /// Açıksa sınır, aynı anda kullanılan en çok nesne sayısına kadar büyür: bir kez gereken kadar nesne
        /// tekrar gerektiğinde yeniden üretilmez.
        /// </summary>
        public bool RetainsPeak { get; }

        /// <summary>Aynı anda kullanılan en çok nesne sayısı.</summary>
        public int PeakActive { get; private set; }

        /// <summary>Bugüne kadar üretilen nesne sayısı.</summary>
        public long Created { get; private set; }

        /// <summary>Yeni üretmek yerine havuzdan verilen nesne sayısı.</summary>
        public long Reused { get; private set; }

        /// <summary>Sınır aşıldığı için yok edilen nesne sayısı.</summary>
        public long Destroyed { get; private set; }

        /// <summary>Boşta bekleyen nesne sayısı.</summary>
        public int InactiveCount => inactive.Count;

        /// <summary>Kullanımda olan nesne sayısı.</summary>
        public int ActiveCount => active.Count;

        /// <param name="create">Yeni nesne üretir (zorunlu); diğer geri çağrılar null olabilir.</param>
        /// <param name="retainsPeak">Sınır, aynı anda kullanılan en çok nesne sayısına kadar büyüsün mü?</param>
        public SimplePool(
            Func<T> create, Action<T> onGet, Action<T> onRelease, Action<T> onDestroy, int maxRetained,
            bool retainsPeak = false)
        {
            if (maxRetained < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRetained), maxRetained, "Negatif olamaz.");
            }

            this.create = create ?? throw new ArgumentNullException(nameof(create));
            this.onGet = onGet;
            this.onRelease = onRelease;
            this.onDestroy = onDestroy;
            MaxRetained = maxRetained;
            RetainsPeak = retainsPeak;
        }

        /// <summary>Boşta nesne varsa onu, yoksa yeni bir tane verir.</summary>
        public T Get()
        {
            T item;
            if (inactive.Count > 0)
            {
                item = inactive.Pop();
                Reused++;
            }
            else
            {
                item = create();
                Created++;
            }

            active.Add(item);
            if (active.Count > PeakActive) PeakActive = active.Count;
            onGet?.Invoke(item);
            return item;
        }

        /// <summary>Nesneyi havuza geri verir; havuz doluysa nesne yok edilir.</summary>
        /// <exception cref="InvalidOperationException">Nesne kullanımda değilse (ör. ikinci kez Release).</exception>
        public void Release(T item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (!active.Remove(item))
            {
                throw new InvalidOperationException("Nesne zaten geri verilmiş ya da bu havuza ait değil.");
            }

            onRelease?.Invoke(item);

            int limit = RetainsPeak && PeakActive > MaxRetained ? PeakActive : MaxRetained;
            if (inactive.Count < limit)
            {
                inactive.Push(item);
            }
            else
            {
                Destroyed++;
                onDestroy?.Invoke(item);
            }
        }

        // Equals'ı değiştirilmiş türlerde de "aynı nesne mi?" sorusunu doğru cevaplar.
        private sealed class ReferenceComparer : IEqualityComparer<T>
        {
            public bool Equals(T x, T y) => ReferenceEquals(x, y);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
