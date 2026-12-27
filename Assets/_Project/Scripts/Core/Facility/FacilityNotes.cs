using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Bir tesis kararının kayda yazılan notu: parçanın türü, sektörü ve katı; dış soketlerin rolleri, argümanları
    /// ve arkalarında ayrılan boş parseller (kök çerçeve, 1/16 m); yeni sektör (varsa). Kayıt okununca aynı not aynı
    /// durumu kurar. Metin tek satırdır ('|' ve satır sonu içermez). Soketi -1 olan parsel hedef kapınındır (Target).
    /// </summary>
    public sealed class FacilityNotes
    {
        public FacilityPieceKind Kind { get; set; }
        public ulong Sector { get; set; }
        public int Floor { get; set; }

        /// <summary>Biçimin dış soketi başına rol (giriş ve rolsüz soket None).</summary>
        public DoorRole[] Roles { get; set; } = new DoorRole[0];

        /// <summary>Soket başına tamsayı argüman (kota, kat, iniş türü...).</summary>
        public int[] Args { get; set; } = new int[0];

        public List<(int Socket, GridBox Box)> Parcels { get; } = new List<(int, GridBox)>();

        public FacilitySectorPlan NewSector { get; set; }

        /// <summary>Bağlantının başında kontrol noktası var mı (erişim artıyor)?</summary>
        public bool Checkpoint { get; set; }

        /// <summary>Bağlantının açtığı sektör; geri bağlanmada ve geçitte hedef kapı (yoksa 0).</summary>
        public ulong Target { get; set; }

        /// <summary>Sektör bağlantısının türü (yatay, merdiven, kare şaft).</summary>
        public FacilityLinkKind Link { get; set; }

        /// <summary>Geri bağlanmada hedef kapının sektörü (yoksa 0).</summary>
        public ulong OtherSector { get; set; }

        /// <summary>Hedef kapıya (Target) verilen yeni rol ve argüman (koridor + merdiven + koridor); parselleri soket -1'dedir.</summary>
        public DoorRole TargetRole { get; set; }
        public int TargetArg { get; set; }

        public string ToText()
        {
            var b = new StringBuilder(128);
            b.Append("k=").Append((char)Kind);
            b.Append(";s=").Append(Sector.ToString("X", CultureInfo.InvariantCulture));
            b.Append(";f=").Append(Floor.ToString(CultureInfo.InvariantCulture));
            b.Append(";r=");
            foreach (DoorRole role in Roles) b.Append(role == DoorRole.None ? '-' : (char)role);
            b.Append(";a=");
            for (int i = 0; i < Args.Length; i++)
            {
                if (i > 0) b.Append(',');
                b.Append(Args[i].ToString(CultureInfo.InvariantCulture));
            }

            if (Parcels.Count > 0)
            {
                b.Append(";p=");
                for (int i = 0; i < Parcels.Count; i++)
                {
                    if (i > 0) b.Append('/');
                    GridBox p = Parcels[i].Box;
                    b.Append(Parcels[i].Socket).Append(':').Append(p.MinX).Append(',').Append(p.MinY).Append(',').Append(p.MinZ)
                        .Append(',').Append(p.MaxX).Append(',').Append(p.MaxY).Append(',').Append(p.MaxZ);
                }
            }

            if (Checkpoint) b.Append(";c=1");
            if (Target != 0) b.Append(";t=").Append(Target.ToString("X", CultureInfo.InvariantCulture));
            if (Link != FacilityLinkKind.Horizontal) b.Append(";v=").Append((int)Link);
            if (OtherSector != 0) b.Append(";o=").Append(OtherSector.ToString("X", CultureInfo.InvariantCulture));
            if (TargetRole != DoorRole.None) b.Append(";x=").Append((char)TargetRole).Append(TargetArg.ToString(CultureInfo.InvariantCulture));
            if (NewSector != null) b.Append(";n=").Append(NewSector.ToText());
            return b.ToString();
        }

        public static FacilityNotes Parse(string text)
        {
            var notes = new FacilityNotes();
            foreach (string part in text.Split(';'))
            {
                if (part.Length < 2 || part[1] != '=') throw new FormatException($"Tesis notu bozuk: {text}");

                string v = part.Substring(2);
                switch (part[0])
                {
                    case 'k': notes.Kind = (FacilityPieceKind)v[0]; break;
                    case 's': notes.Sector = ulong.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture); break;
                    case 'f': notes.Floor = int.Parse(v, NumberStyles.Integer, CultureInfo.InvariantCulture); break;
                    case 'r':
                        notes.Roles = new DoorRole[v.Length];
                        for (int i = 0; i < v.Length; i++) notes.Roles[i] = v[i] == '-' ? DoorRole.None : (DoorRole)v[i];
                        break;
                    case 'a':
                        if (v.Length == 0) break;
                        string[] args = v.Split(',');
                        notes.Args = new int[args.Length];
                        for (int i = 0; i < args.Length; i++) notes.Args[i] = int.Parse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case 'p':
                        foreach (string item in v.Split('/'))
                        {
                            int colon = item.IndexOf(':');
                            string[] n = item.Substring(colon + 1).Split(',');
                            int I(int i) => int.Parse(n[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
                            notes.Parcels.Add((int.Parse(item.Substring(0, colon), CultureInfo.InvariantCulture),
                                new GridBox(I(0), I(1), I(2), I(3), I(4), I(5))));
                        }

                        break;
                    case 'c': notes.Checkpoint = v == "1"; break;
                    case 't': notes.Target = ulong.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture); break;
                    case 'v': notes.Link = (FacilityLinkKind)int.Parse(v, NumberStyles.Integer, CultureInfo.InvariantCulture); break;
                    case 'o': notes.OtherSector = ulong.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture); break;
                    case 'x':
                        notes.TargetRole = (DoorRole)v[0];
                        notes.TargetArg = int.Parse(v.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture);
                        break;
                    case 'n': notes.NewSector = FacilitySectorPlan.Parse(v); break;
                    default: throw new FormatException($"Tesis notunda bilinmeyen alan '{part[0]}': {text}");
                }
            }

            return notes;
        }

        public DoorRole RoleOf(int socket) => socket >= 0 && socket < Roles.Length ? Roles[socket] : DoorRole.None;

        public int ArgOf(int socket) => socket >= 0 && socket < Args.Length ? Args[socket] : 0;
    }
}
