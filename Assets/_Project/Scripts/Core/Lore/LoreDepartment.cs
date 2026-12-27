using System;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>Departman: grubu ve grubun içinde seçilme ağırlığı. Değişmez.</summary>
    public sealed class LoreDepartment
    {
        public string Id { get; }
        public string Name { get; }
        public string GroupId { get; }
        public int Weight { get; }

        public LoreDepartment(string id, string name, string groupId, int weight = 1)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Departmanın kimliği boş.", nameof(id));
            if (weight <= 0) throw new ArgumentException($"{id}: departmanın ağırlığı pozitif olmalı.");

            Id = id;
            Name = name ?? id;
            GroupId = groupId ?? string.Empty;
            Weight = weight;
        }

        public override string ToString() => Name;
    }
}
