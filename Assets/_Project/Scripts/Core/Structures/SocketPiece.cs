using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Yerleşmiş parça: dünya kutuları ve dünya soketleri. Template -1 ise dışarıdan verilmiş sabit parçadır.
    /// </summary>
    public sealed class SocketPiece
    {
        private readonly GridBox[] boxes;
        private readonly Socket[] sockets;

        public ulong Id { get; }

        /// <summary>Şablonun listedeki sırası; sabit parçada -1.</summary>
        public int Template { get; }

        public int QuarterTurns { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int OffsetZ { get; }

        /// <summary>Sabit parçalardan kaç adım ötede (sabit parça 0).</summary>
        public int Depth { get; }

        public IReadOnlyList<GridBox> Boxes => boxes;
        public IReadOnlyList<Socket> Sockets => sockets;

        /// <summary>Sabit parça (oda, koridor ...): kutular ve soketler dünya koordinatında.</summary>
        public SocketPiece(ulong id, IReadOnlyList<GridBox> boxes, IReadOnlyList<Socket> sockets)
            : this(id, -1, 0, 0, 0, 0, 0, Copy(boxes), Copy(sockets))
        {
        }

        internal SocketPiece(
            ulong id, int template, int quarterTurns, int offsetX, int offsetY, int offsetZ, int depth, GridBox[] boxes,
            Socket[] sockets)
        {
            Id = id;
            Template = template;
            QuarterTurns = quarterTurns;
            OffsetX = offsetX;
            OffsetY = offsetY;
            OffsetZ = offsetZ;
            Depth = depth;
            this.boxes = boxes;
            this.sockets = sockets;
        }

        internal static SocketPiece Place(SocketTemplate template, int templateIndex, ulong id, int quarterTurns, int dx, int dy, int dz, int depth)
        {
            var boxes = new GridBox[template.Boxes.Count];
            for (int i = 0; i < boxes.Length; i++) boxes[i] = template.Boxes[i].Placed(quarterTurns, dx, dy, dz);

            var sockets = new Socket[template.Sockets.Count];
            for (int i = 0; i < sockets.Length; i++)
            {
                Socket s = template.Sockets[i];
                Rotate(s.X, s.Z, quarterTurns, out int x, out int z);
                bool swap = quarterTurns % 2 != 0 && (int)s.Facing > 3;
                sockets[i] = new Socket(
                    DoorId.Create(id, i), s.Type, x + dx, s.Y + dy, z + dz, Socket.Rotate(s.Facing, quarterTurns),
                    swap ? s.Height : s.Width, swap ? s.Width : s.Height, s.Tags, openingIndex: i);
            }

            return new SocketPiece(id, templateIndex, quarterTurns, dx, dy, dz, depth, boxes, sockets);
        }

        /// <summary>(x, z)'yi Y çevresinde çeyrek tur döndürür: (x, z) -> (-z, x).</summary>
        public static void Rotate(int x, int z, int quarterTurns, out int rx, out int rz)
        {
            rx = x;
            rz = z;
            for (int i = 0; i < (quarterTurns % 4 + 4) % 4; i++)
            {
                int t = rx;
                rx = -rz;
                rz = t;
            }
        }

        private static T[] Copy<T>(IReadOnlyList<T> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var copy = new T[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }
    }
}
