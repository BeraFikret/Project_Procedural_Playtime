using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Lab bölümü (veri): kimlik, Türkçe ad, kademe (0 sığ, 1 orta, 2 derin), oda tipleri ve iki katlı salonu.</summary>
    public sealed class LabDepartmentType
    {
        private readonly LabRoomType[] rooms;

        public string Id { get; }
        public string Name { get; }
        public int Tier { get; }

        /// <summary>Oda tipi listesi; ağırlık için tekrar eder (eşit olasılıkla seçilir).</summary>
        public IReadOnlyList<LabRoomType> Rooms => rooms;

        /// <summary>İki katlı salonun tipi.</summary>
        public LabRoomType TallRoom { get; }

        public LabDepartmentType(string id, string name, int tier, IReadOnlyList<LabRoomType> rooms, LabRoomType tallRoom)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Bölümün kimliği boş olamaz.", nameof(id));
            if (tier < 0 || tier >= LabCatalog.TierCount) throw new ArgumentOutOfRangeException(nameof(tier), $"{id}: kademe 0-2 olmalı.");
            if (rooms == null || rooms.Count == 0) throw new ArgumentException($"{id}: en az bir oda tipi gerekir.", nameof(rooms));

            Id = id;
            Name = name ?? id;
            Tier = tier;
            this.rooms = new LabRoomType[rooms.Count];
            for (int i = 0; i < rooms.Count; i++) this.rooms[i] = rooms[i] ?? throw new ArgumentException($"{id}: boş oda tipi.", nameof(rooms));
            TallRoom = tallRoom ?? throw new ArgumentNullException(nameof(tallRoom));
        }

        public override string ToString() => Id;
    }
}
