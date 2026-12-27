using System.Collections.Generic;
using System.Globalization;
using ProjectProceduralPlaytime.Core.Growth;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Merdiven ve kare şaft: StairwellGrowthShape'in ölçüleri kayıttaki metinden ("w=uzunluk,genişlik,kol,kapı,kapı...").
    /// Normal merdiven 12 × 6 m iki kol (bir kat); kare şaft 12 × 12 m, kat başına iki kol, her katta bir kapı, ortası
    /// açık boşluk. Biçimler metne göre önbellektedir.
    /// </summary>
    public sealed class FacilityStairTemplate : ILayoutTemplate
    {
        private readonly Dictionary<string, GrowthShape> cache = new Dictionary<string, GrowthShape>();
        private readonly GrowthShape sample;

        public FacilityStairTemplate(string id, string name, string tag)
        {
            Id = id;
            Name = name;
            Tag = tag;
            sample = Build(Write(192, 96, 2, new[] { 0, 2 }));
        }

        public string Id { get; }
        public string Name { get; }
        public string Tag { get; }
        public int VersionCount => 1;

        public GrowthShape GetVersion(int version) => sample;

        public GrowthShape Build(string layout)
        {
            if (cache.TryGetValue(layout, out GrowthShape shape)) return shape;

            string[] f = layout.Substring(2).Split(',');
            int I(int i) => int.Parse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
            var doors = new int[f.Length - 3];
            for (int i = 0; i < doors.Length; i++) doors[i] = I(3 + i);
            shape = new StairwellGrowthShape(I(0), I(1), I(2), doors);
            cache.Add(layout, shape);
            return shape;
        }

        public static string Write(int length, int width, int flights, IReadOnlyList<int> doors)
        {
            var b = new System.Text.StringBuilder("w=");
            b.Append(length).Append(',').Append(width).Append(',').Append(flights);
            foreach (int d in doors) b.Append(',').Append(d);
            return b.ToString();
        }

        public override string ToString() => Id;
    }
}
