using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Taşıyıcı ayağın şablonu: ölçüler kayıttaki metinden ("u=çap,kenar,aralık,üst,alt,seed"; FacilitySupportLayout).
    /// Biçimler metne göre önbellektedir (metin ayağın seed'ini içerdiği için her ayak kendi biçimini alır). Asılı küplerin
    /// kuralı metinde değil, tesis kataloğundadır (FacilityPlanner Use ile verir; değişirse önbellek boşalır).
    /// </summary>
    public sealed class FacilitySupportTemplate : ILayoutTemplate
    {
        private const int CacheLimit = 256;

        private readonly Dictionary<string, GrowthShape> cache = new Dictionary<string, GrowthShape>();
        private readonly GrowthShape sample;
        private HangingRule hanging = HangingRule.Default;

        public FacilitySupportTemplate(string id, string name, string tag)
        {
            Id = id;
            Name = name;
            Tag = tag;
            sample = Build(new FacilitySupportLayout(128, 32, 24, 1, 7, 0).Write());
        }

        public string Id { get; }
        public string Name { get; }
        public string Tag { get; }
        public int VersionCount => 1;

        public GrowthShape GetVersion(int version) => sample;

        /// <summary>Asılı küplerin kuralı (kataloğun verisi); değişince önbellek boşalır.</summary>
        public HangingRule Hanging => hanging;

        public void Use(HangingRule rule)
        {
            rule = rule ?? HangingRule.None;
            lock (cache)
            {
                if (ReferenceEquals(rule, hanging)) return;

                hanging = rule;
                cache.Clear();
            }
        }

        public GrowthShape Build(string layout)
        {
            lock (cache)
            {
                if (cache.TryGetValue(layout, out GrowthShape shape)) return shape;
            }

            HangingRule rule;
            lock (cache) rule = hanging;
            var created = new FacilitySupportShape(FacilitySupportLayout.Parse(layout), rule);
            lock (cache)
            {
                if (cache.TryGetValue(layout, out GrowthShape shape)) return shape;
                if (cache.Count >= CacheLimit) cache.Clear();
                cache.Add(layout, created);
            }

            return created;
        }

        public override string ToString() => Id;
    }
}
