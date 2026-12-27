using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Sürüm listesiyle şablon (1-3 sürüm). Değişmez.</summary>
    public sealed class GrowthTemplate : IGrowthTemplate
    {
        public const int MaxVersions = 3;

        private readonly GrowthShape[] versions;

        public string Id { get; }
        public string Name { get; }
        public string Tag { get; }
        public int VersionCount => versions.Length;

        public GrowthTemplate(string id, string name, string tag, IReadOnlyList<GrowthShape> versions)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Şablonun kimliği boş.", nameof(id));
            if (versions == null || versions.Count < 1 || versions.Count > MaxVersions)
            {
                throw new ArgumentException($"{id}: 1 ile {MaxVersions} arasında sürüm olmalı.", nameof(versions));
            }

            Id = id;
            Name = name ?? id;
            Tag = tag ?? string.Empty;
            this.versions = new GrowthShape[versions.Count];
            for (int i = 0; i < this.versions.Length; i++)
            {
                this.versions[i] = versions[i] ?? throw new ArgumentException($"{id}: {i}. sürüm boş.", nameof(versions));
            }
        }

        public GrowthShape GetVersion(int version) => versions[version];

        public override string ToString() => Id;
    }
}
