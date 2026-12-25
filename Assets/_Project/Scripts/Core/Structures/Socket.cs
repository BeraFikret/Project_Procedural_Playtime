using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Bir açıklığın bağlantı tanımı. Konum açıklığın dış yüzdeki alt kenarının ortasıdır (yatayda açıklığın
    /// merkezi), dünya 1/16 m'si; ölçü santimetredir (1.8 × 2.4 m'lik kapı tam yazılsın diye). Modül soketlerinin
    /// konumu 0.25 m ızgarasındadır ve eşleşme TAM eşitliktir: aynı nokta, zıt yön, aynı tür, aynı ölçü, uyumlu
    /// etiketler.
    /// </summary>
    public readonly struct Socket
    {
        /// <summary>Izgara adımı: 0.25 m (1/16 m'de 4).</summary>
        public const int Grid = 4;

        private static readonly string[] NoTags = new string[0];

        private readonly string[] tags;

        /// <summary>Kararlı kimlik (prosedürel portalda DoorId).</summary>
        public ulong Id { get; }

        public string Type { get; }
        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        public SocketFacing Facing { get; }

        /// <summary>Açıklık genişliği ve yüksekliği (yatay açıklıkta: dünya X ve Z boyu), santimetre.</summary>
        public int Width { get; }
        public int Height { get; }

        /// <summary>Uyumluluk etiketleri; ikisinde de etiket varsa en az biri ortak olmalı.</summary>
        public IReadOnlyList<string> Tags => tags ?? NoTags;

        public SocketLock Lock { get; }

        /// <summary>Kilitli ya da mühürlüyse nedeni (Türkçe); değilse null.</summary>
        public string LockReason { get; }

        /// <summary>Odadaki ek açıklığın sırası; kenarın ortasındaki asıl açıklık -1.</summary>
        public int OpeningIndex { get; }

        public Socket(
            ulong id, string type, int x, int y, int z, SocketFacing facing, int width, int height,
            IReadOnlyList<string> tags = null, SocketLock lockState = SocketLock.None, string lockReason = null,
            int openingIndex = -1)
        {
            Id = id;
            Type = type ?? throw new ArgumentNullException(nameof(type));
            X = x;
            Y = y;
            Z = z;
            Facing = facing;
            Width = width;
            Height = height;
            this.tags = tags == null || tags.Count == 0 ? null : Copy(tags);
            Lock = lockState;
            LockReason = lockReason;
            OpeningIndex = openingIndex;
        }

        /// <summary>Konum 0.25 m ızgarasında ve yön eksene hizalı mı? (Ölçü ızgaraya bağlı değildir.)</summary>
        public bool IsOnGrid =>
            Facing != SocketFacing.Angled && X % Grid == 0 && Y % Grid == 0 && Z % Grid == 0 && Width > 0 && Height > 0;

        public bool IsLocked => Lock == SocketLock.Locked;

        /// <summary>Aynı soket, kilit durumu değişmiş.</summary>
        public Socket WithLock(SocketLock lockState, string reason) =>
            new Socket(Id, Type, X, Y, Z, Facing, Width, Height, tags, lockState, reason, OpeningIndex);

        /// <summary>İki soket birbirine bağlanabilir mi (tam eşitlik)?</summary>
        public bool Matches(in Socket other) =>
            IsOnGrid && other.IsOnGrid && X == other.X && Y == other.Y && Z == other.Z &&
            other.Facing == Opposite(Facing) && Type == other.Type && Width == other.Width && Height == other.Height &&
            TagsCompatible(other);

        public bool TagsCompatible(in Socket other)
        {
            if (tags == null || other.tags == null) return true;

            foreach (string tag in tags)
            {
                if (Array.IndexOf(other.tags, tag) >= 0) return true;
            }

            return false;
        }

        public static SocketFacing Opposite(SocketFacing facing)
        {
            switch (facing)
            {
                case SocketFacing.East: return SocketFacing.West;
                case SocketFacing.West: return SocketFacing.East;
                case SocketFacing.North: return SocketFacing.South;
                case SocketFacing.South: return SocketFacing.North;
                case SocketFacing.Up: return SocketFacing.Down;
                case SocketFacing.Down: return SocketFacing.Up;
                default: return SocketFacing.Angled;
            }
        }

        /// <summary>Yatay yönü çeyrek tur (saat yönünün tersine) döndürür; dikey ve eğik değişmez.</summary>
        public static SocketFacing Rotate(SocketFacing facing, int quarterTurns)
        {
            if ((int)facing > 3) return facing;
            return (SocketFacing)(((int)facing + quarterTurns % 4 + 4) % 4);
        }

        private static string[] Copy(IReadOnlyList<string> source)
        {
            var copy = new string[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }

        public override string ToString() =>
            $"{Type} {Id:X} ({X}, {Y}, {Z}) {Facing} {Width}x{Height}" + (Lock != SocketLock.None ? $" {Lock}: {LockReason}" : "");
    }
}
