using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kutular ve kapılarla yazılan biçim ("b=kutu/kutu;d=kapı/kapı", 1/16 m, parça yerel çerçevesi; ilk kapı giriştir
    /// ve batıya bakar). Koridorlar, bağlantılar, halka parçaları ve büyük galeriler bununla kurulur. Kapı "x,y,z,yön";
    /// standart dışı ölçüde "x,y,z,yön,genişlik,yükseklik" (cm), açık geçitte sonuna ",1". Biçimler metne göre önbellektedir.
    /// </summary>
    public sealed class FacilityLayoutTemplate : ILayoutTemplate
    {
        private const int CacheLimit = 4096;

        private readonly Dictionary<string, GrowthShape> cache = new Dictionary<string, GrowthShape>();
        private readonly SocketTypeCatalog types;
        private readonly CellKind kind;
        private readonly GrowthShape sample;

        public FacilityLayoutTemplate(string id, string name, string tag, CellKind kind, SocketTypeCatalog types = null,
            CorridorProfile profile = CorridorProfile.Plain)
        {
            Id = id;
            Name = name;
            Tag = tag;
            this.kind = kind;
            Profile = profile;
            this.types = types ?? SocketTypeCatalog.Default;
            var boxes = new[] { new GridBox(0, -8, -28, 128, 52, 28) };
            var doors = new[] { Door(0, 0, 0, SocketFacing.West), Door(128, 0, 0, SocketFacing.East) };
            sample = Build(Write(boxes, doors));
        }

        public string Id { get; }
        public string Name { get; }
        public string Tag { get; }
        public int VersionCount => 1;

        /// <summary>Koridorun kesiti (DESIGN.md bölüm 25); şablonun kimliğinden bellidir, yerleşim metnine yazılmaz.</summary>
        public CorridorProfile Profile { get; }

        public GrowthShape GetVersion(int version) => sample;

        public GrowthShape Build(string layout)
        {
            if (cache.TryGetValue(layout, out GrowthShape shape)) return shape;

            Parse(layout, out List<GridBox> boxes, out List<Socket> doors);
            var module = new ModuleDefinition(Id, boxes, doors);
            shape = new ModuleGrowthShape(module, kind, types, Profile);
            if (cache.Count >= CacheLimit) cache.Clear();
            cache.Add(layout, shape);
            return shape;
        }

        public static Socket Door(int x, int y, int z, SocketFacing facing) =>
            new Socket(0, SocketTypeCatalog.Door, x, y, z, facing, 180, 240);

        /// <summary>Verilen ölçüde kapı (cm; büyük galerinin 6 × 5 m kapısı gibi).</summary>
        public static Socket Door(int x, int y, int z, SocketFacing facing, int widthCm, int heightCm) =>
            new Socket(0, SocketTypeCatalog.Door, x, y, z, facing, widthCm, heightCm);

        /// <summary>Kapısız açık geçit (cm; galerinin ağzı ile gövdesi arası gibi).</summary>
        public static Socket Open(int x, int y, int z, SocketFacing facing, int widthCm, int heightCm) =>
            new Socket(0, SocketTypeCatalog.Open, x, y, z, facing, widthCm, heightCm);

        /// <summary>Kutular ve kapılardan yerleşim metni.</summary>
        public static string Write(IReadOnlyList<GridBox> boxes, IReadOnlyList<Socket> doors)
        {
            var b = new StringBuilder(64 + 24 * (boxes.Count + doors.Count));
            b.Append("b=");
            for (int i = 0; i < boxes.Count; i++)
            {
                if (i > 0) b.Append('/');
                GridBox x = boxes[i];
                b.Append(x.MinX).Append(',').Append(x.MinY).Append(',').Append(x.MinZ).Append(',').Append(x.MaxX).Append(',')
                    .Append(x.MaxY).Append(',').Append(x.MaxZ);
            }

            b.Append(";d=");
            for (int i = 0; i < doors.Count; i++)
            {
                if (i > 0) b.Append('/');
                Socket d = doors[i];
                b.Append(d.X).Append(',').Append(d.Y).Append(',').Append(d.Z).Append(',').Append((int)d.Facing);
                bool open = d.Type == SocketTypeCatalog.Open;
                if (open || d.Width != 180 || d.Height != 240) b.Append(',').Append(d.Width).Append(',').Append(d.Height);
                if (open) b.Append(",1");
            }

            return b.ToString();
        }

        private static void Parse(string layout, out List<GridBox> boxes, out List<Socket> doors)
        {
            boxes = new List<GridBox>();
            doors = new List<Socket>();
            foreach (string part in layout.Split(';'))
            {
                if (part.Length < 2) continue;

                foreach (string item in part.Substring(2).Split('/'))
                {
                    if (item.Length == 0) continue;

                    string[] f = item.Split(',');
                    int I(int i) => int.Parse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
                    if (part[0] == 'b') boxes.Add(new GridBox(I(0), I(1), I(2), I(3), I(4), I(5)));
                    else if (part[0] == 'd' && f.Length == 4) doors.Add(Door(I(0), I(1), I(2), (SocketFacing)I(3)));
                    else if (part[0] == 'd' && f.Length == 6) doors.Add(Door(I(0), I(1), I(2), (SocketFacing)I(3), I(4), I(5)));
                    else if (part[0] == 'd' && f.Length == 7 && I(6) == 1) doors.Add(Open(I(0), I(1), I(2), (SocketFacing)I(3), I(4), I(5)));
                    else throw new FormatException($"Yerleşim metni bozuk: {layout}");
                }
            }
        }

        public override string ToString() => Id;
    }
}
