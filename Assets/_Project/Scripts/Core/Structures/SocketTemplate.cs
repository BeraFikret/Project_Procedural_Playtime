using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// SocketResolver'ın yerleştirebileceği parça: kararlı kimlik, yerel kutular ve yerel soketler (0.25 m
    /// ızgarasında), en çok kaç kez kullanılacağı ve ağırlığı. Modül verisi (aşama 3) buna çevrilir.
    /// </summary>
    public sealed class SocketTemplate
    {
        private readonly GridBox[] boxes;
        private readonly Socket[] sockets;

        public string Id { get; }
        public IReadOnlyList<GridBox> Boxes => boxes;
        public IReadOnlyList<Socket> Sockets => sockets;

        /// <summary>Bir çözümde en çok kaç kez yerleşir.</summary>
        public int MaxCount { get; }

        /// <summary>Seçilme ağırlığı (pozitif tamsayı).</summary>
        public int Weight { get; }

        /// <summary>Kimliğin kararlı hash'i: parça ve soket kimlikleri buradan türer (liste sırası etkilemez).</summary>
        public ulong IdHash { get; }

        public SocketTemplate(string id, IReadOnlyList<GridBox> boxes, IReadOnlyList<Socket> sockets, int maxCount = int.MaxValue, int weight = 1)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Şablon kimliği boş olamaz.", nameof(id));
            if (boxes == null || boxes.Count == 0) throw new ArgumentException($"{id}: en az bir kutu gerekir.", nameof(boxes));
            if (sockets == null) throw new ArgumentNullException(nameof(sockets));
            if (weight <= 0) throw new ArgumentOutOfRangeException(nameof(weight), $"{id}: ağırlık pozitif olmalı.");
            if (maxCount <= 0) throw new ArgumentOutOfRangeException(nameof(maxCount), $"{id}: sınır pozitif olmalı.");

            Id = id;
            this.boxes = new GridBox[boxes.Count];
            for (int i = 0; i < boxes.Count; i++) this.boxes[i] = boxes[i];
            this.sockets = new Socket[sockets.Count];
            for (int i = 0; i < sockets.Count; i++)
            {
                if (!sockets[i].IsOnGrid) throw new ArgumentException($"{id}: {i}. soket 0.25 m ızgarasında değil.", nameof(sockets));
                this.sockets[i] = sockets[i];
            }

            MaxCount = maxCount;
            Weight = weight;
            IdHash = StableHash(id);
        }

        /// <summary>FNV-1a 64; dize kimliklerinden kararlı sayı.</summary>
        public static ulong StableHash(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                hash ^= c;
                hash = unchecked(hash * 1099511628211UL);
            }

            return hash;
        }
    }
}
