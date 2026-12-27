using System;
using System.Globalization;
using System.Text;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Sektör bağlantısı açılınca (çevreye bakılarak) verilen ve kayda yazılan karar: alan ve alt bölüm, kapladığı boş
    /// kutu (kök çerçevede, 1/16 m; ihtiyaca göre hesaplanır, başka sektörle çakışmaz, başka sektörün üstünde ya da
    /// altında olabilir), giriş noktası ve yönü, ihtiyaç listesi (yalnızca SAYILAR: oda, destek, merkez, kat, iniş türü,
    /// bağlantı kapısı). Değişmez.
    /// </summary>
    public sealed class FacilitySectorPlan
    {
        public FacilitySectorPlan(ulong id, string areaId, string sizeId, int originX, int originY, int originZ, int turns, GridBox box,
            int rooms, int support, bool hub, int links, int floors, LandingKind landing, string subSectionId, ulong parent)
        {
            Id = id;
            AreaId = areaId ?? string.Empty;
            SizeId = sizeId ?? string.Empty;
            OriginX = originX;
            OriginY = originY;
            OriginZ = originZ;
            Turns = (turns % 4 + 4) % 4;
            Box = box;
            Rooms = rooms;
            Support = support;
            Hub = hub;
            Links = links;
            Floors = Math.Max(1, floors);
            Landing = landing;
            SubSectionId = subSectionId ?? string.Empty;
            Parent = parent;
        }

        /// <summary>Sektörü açan kapının kimliği.</summary>
        public ulong Id { get; }
        public string AreaId { get; }
        public string SizeId { get; }

        /// <summary>Kat 0 girişinin yeri (kök çerçeve) ve sektör ekseninin yönü (çeyrek tur, +X'ten).</summary>
        public int OriginX { get; }
        public int OriginY { get; }
        public int OriginZ { get; }
        public int Turns { get; }
        public GridBox Box { get; }

        public int Rooms { get; }
        public int Support { get; }
        public bool Hub { get; }
        public int Links { get; }
        public int Floors { get; }
        public LandingKind Landing { get; }

        /// <summary>Alt bölüm (ör. laboratuvar); yoksa boş.</summary>
        public string SubSectionId { get; }

        /// <summary>Kat 0'ın 8 m'lik ızgaradaki katı (kök çerçeve).</summary>
        public int Level => FloorOf(OriginY);

        /// <summary>Yüksekliğin (1/16 m) 8 m'lik katı.</summary>
        public static int FloorOf(int y) => y >= 0 ? y / 128 : -((-y + 127) / 128);

        /// <summary>Sektörü açan kapının sektörü (başlangıçta 0).</summary>
        public ulong Parent { get; }

        /// <summary>Katın oda payı: odalar katlara eşit dağılır, artanlar üst katlara.</summary>
        public int RoomsOnFloor(int floor) =>
            floor < 0 || floor >= Floors ? 0 : Rooms / Floors + (floor < Rooms % Floors ? 1 : 0);

        public string ToText()
        {
            var b = new StringBuilder(96);
            b.Append(Id.ToString("X", CultureInfo.InvariantCulture)).Append(',').Append(AreaId).Append(',').Append(SizeId);
            Append(b, OriginX, OriginY, OriginZ, Turns, Box.MinX, Box.MinY, Box.MinZ, Box.MaxX, Box.MaxY, Box.MaxZ, Rooms, Support,
                Hub ? 1 : 0, Links, Floors, (int)Landing);
            b.Append(',').Append(SubSectionId);
            b.Append(',').Append(Parent.ToString("X", CultureInfo.InvariantCulture));
            return b.ToString();
        }

        public static FacilitySectorPlan Parse(string text)
        {
            string[] f = text.Split(',');
            if (f.Length != 21) throw new FormatException($"Sektör kaydı bozuk ({f.Length} alan): {text}");

            int I(int i) => int.Parse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
            return new FacilitySectorPlan(ulong.Parse(f[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture), f[1], f[2], I(3), I(4),
                I(5), I(6), new GridBox(I(7), I(8), I(9), I(10), I(11), I(12)), I(13), I(14), I(15) == 1, I(16), I(17),
                (LandingKind)I(18), f[19], ulong.Parse(f[20], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        private static void Append(StringBuilder b, params int[] values)
        {
            foreach (int v in values) b.Append(',').Append(v.ToString(CultureInfo.InvariantCulture));
        }

        public override string ToString() => $"sektör {Id:X} {AreaId} {SizeId} {Rooms} oda, {Floors} kat, {Landing}";
    }
}
