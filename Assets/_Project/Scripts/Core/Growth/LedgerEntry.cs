using System;
using System.Globalization;
using System.Text;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kaydın bir satırı: bir soketin kalıcı kararı. Büyüdüyse şablon, sürüm, dönüş, öteleme ve çerçeve; bağlandıysa
    /// iki uç (A kapının sahibidir); kilitliyse nedeni. Tek satır metne yazılır ve okunur (double'lar bit bit).
    /// Değişmez.
    /// </summary>
    [Serializable]
    public sealed class LedgerEntry
    {
        public int Sequence { get; }
        public GrowthOutcome Outcome { get; }

        /// <summary>Açılan soket (kapının kimliği) ve sahibi.</summary>
        public ulong SocketId { get; }
        public ulong SocketCell { get; }
        public int SocketSlot { get; }

        // Büyüme.
        public string TemplateId { get; }
        public int Version { get; }
        public int QuarterTurns { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int OffsetZ { get; }
        public GrowthFrame Frame { get; }

        /// <summary>Biçimin girişe bağlanan soketi (dış soket sırası).</summary>
        public int EntrySocket { get; }

        // Bağlantı: öbür soket ve sahibi.
        public ulong OtherSocketId { get; }
        public ulong OtherCell { get; }
        public int OtherSlot { get; }

        /// <summary>Bağlantıda kapının sahibi açılan soket mi (değilse öbürü; iskelet tarafı sahiptir)?</summary>
        public bool SocketOwnsDoor { get; }

        public string LockReason { get; }

        /// <summary>Ölçüsü kayıttan kurulan şablonun yerleşim metni (ILayoutTemplate); yoksa null.</summary>
        public string Layout { get; }

        /// <summary>Tesis notu (rol, parsel, sektör; FacilityNotes); yoksa null.</summary>
        public string Notes { get; }

        private LedgerEntry(
            int sequence, GrowthOutcome outcome, ulong socketId, ulong socketCell, int socketSlot, string templateId, int version,
            int quarterTurns, int offsetX, int offsetY, int offsetZ, GrowthFrame frame, int entrySocket, ulong otherSocketId,
            ulong otherCell, int otherSlot, bool socketOwnsDoor, string lockReason, string layout = null, string notes = null)
        {
            Sequence = sequence;
            Outcome = outcome;
            SocketId = socketId;
            SocketCell = socketCell;
            SocketSlot = socketSlot;
            TemplateId = templateId;
            Version = version;
            QuarterTurns = quarterTurns;
            OffsetX = offsetX;
            OffsetY = offsetY;
            OffsetZ = offsetZ;
            Frame = frame;
            EntrySocket = entrySocket;
            OtherSocketId = otherSocketId;
            OtherCell = otherCell;
            OtherSlot = otherSlot;
            SocketOwnsDoor = socketOwnsDoor;
            LockReason = lockReason;
            Layout = string.IsNullOrEmpty(layout) ? null : layout;
            Notes = string.IsNullOrEmpty(notes) ? null : notes;
        }

        public static LedgerEntry Grown(
            int sequence, in GrowthSocket socket, string templateId, int version, int quarterTurns, int dx, int dy, int dz,
            int entrySocket, string layout = null, string notes = null) =>
            new LedgerEntry(sequence, GrowthOutcome.Grown, socket.Id, socket.CellId, socket.Slot, templateId, version,
                quarterTurns, dx, dy, dz, socket.Frame, entrySocket, 0, 0, 0, true, null, layout, notes);

        public static LedgerEntry Connected(int sequence, in GrowthSocket socket, in GrowthSocket other, bool socketOwnsDoor) =>
            new LedgerEntry(sequence, GrowthOutcome.Connected, socket.Id, socket.CellId, socket.Slot, null, 0, 0, 0, 0, 0,
                socket.Frame, -1, other.Id, other.CellId, other.Slot, socketOwnsDoor, null);

        public static LedgerEntry Locked(int sequence, ulong socketId, ulong cell, int slot, string reason) =>
            new LedgerEntry(sequence, GrowthOutcome.Locked, socketId, cell, slot, null, 0, 0, 0, 0, 0, default, -1, 0, 0, 0,
                true, reason ?? "yer yok");

        /// <summary>
        /// Tek satır: alanlar '|' ile; nedenin içindeki '|' ve satır sonu boşluk olur. Yerleşim ya da not varsa iki
        /// alan daha eklenir (22 alan); eski 20 alanlı satırlar okunmaya devam eder.
        /// </summary>
        public string ToLine()
        {
            var b = new StringBuilder(128);
            b.Append(Sequence).Append('|').Append((int)Outcome).Append('|');
            Hex(b, SocketId).Append('|');
            Hex(b, SocketCell).Append('|').Append(SocketSlot).Append('|');
            b.Append(TemplateId ?? string.Empty).Append('|').Append(Version).Append('|').Append(QuarterTurns).Append('|');
            b.Append(OffsetX).Append('|').Append(OffsetY).Append('|').Append(OffsetZ).Append('|');
            Hex(b, (ulong)BitConverter.DoubleToInt64Bits(Frame.OriginX)).Append('|').Append(Frame.OriginY).Append('|');
            Hex(b, (ulong)BitConverter.DoubleToInt64Bits(Frame.OriginZ)).Append('|').Append(EntrySocket).Append('|');
            Hex(b, OtherSocketId).Append('|');
            Hex(b, OtherCell).Append('|').Append(OtherSlot).Append('|').Append(SocketOwnsDoor ? 1 : 0).Append('|');
            b.Append((LockReason ?? string.Empty).Replace('|', ' ').Replace('\n', ' ').Replace('\r', ' '));
            if (Layout != null || Notes != null) b.Append('|').Append(Layout ?? string.Empty).Append('|').Append(Notes ?? string.Empty);
            return b.ToString();
        }

        public static LedgerEntry Parse(string line)
        {
            string[] f = (line ?? string.Empty).Split('|');
            if (f.Length != 20 && f.Length != 22) throw new FormatException($"Kayıt satırı bozuk ({f.Length} alan): {line}");

            var outcome = (GrowthOutcome)Int(f[1]);
            var frame = new GrowthFrame(BitConverter.Int64BitsToDouble((long)U64(f[11])), Int(f[12]),
                BitConverter.Int64BitsToDouble((long)U64(f[13])));
            return new LedgerEntry(Int(f[0]), outcome, U64(f[2]), U64(f[3]), Int(f[4]), f[5].Length == 0 ? null : f[5],
                Int(f[6]), Int(f[7]), Int(f[8]), Int(f[9]), Int(f[10]), frame, Int(f[14]), U64(f[15]), U64(f[16]), Int(f[17]),
                f[18] == "1", outcome == GrowthOutcome.Locked ? f[19] : null, f.Length == 22 ? f[20] : null, f.Length == 22 ? f[21] : null);
        }

        private static StringBuilder Hex(StringBuilder b, ulong value) => b.Append(value.ToString("X16", CultureInfo.InvariantCulture));

        private static ulong U64(string s) => ulong.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        private static int Int(string s) => int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);

        public override string ToString()
        {
            switch (Outcome)
            {
                case GrowthOutcome.Grown: return $"#{Sequence} {SocketId:X}: {TemplateId} s{Version} x{QuarterTurns}";
                case GrowthOutcome.Connected: return $"#{Sequence} {SocketId:X}: bağlandı → {OtherSocketId:X}";
                default: return $"#{Sequence} {SocketId:X}: kilitli ({LockReason})";
            }
        }
    }
}
