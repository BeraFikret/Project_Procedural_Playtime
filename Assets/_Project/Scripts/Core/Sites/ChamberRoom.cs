using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Koridorun ucundaki oda: merkezi (0, 0) olan şablon, giriş kenarı ve çarpışma şeklinin ölçüleri
    /// (1/16 m). Giriş kenarının normali odanın yaw'ının tersine (koridora) bakar.
    /// </summary>
    public readonly struct ChamberRoom
    {
        public PrismRoom Template { get; }
        public int EntryEdge { get; }

        /// <summary>Merkezden giriş kenarının dış yüzüne uzaklık (1/16 m).</summary>
        public int EntryApothem { get; }

        /// <summary>Yuvarlaksa çarpışma şekli dairedir (Radius); değilse dikdörtgendir (HalfAlong × HalfAcross).</summary>
        public bool IsRound { get; }

        public int HalfAlong { get; }
        public int HalfAcross { get; }
        public int Radius { get; }

        public ChamberRoom(PrismRoom template, int entryEdge, int entryApothem, bool isRound, int halfAlong, int halfAcross, int radius)
        {
            Template = template;
            EntryEdge = entryEdge;
            EntryApothem = entryApothem;
            IsRound = isRound;
            HalfAlong = halfAlong;
            HalfAcross = halfAcross;
            Radius = radius;
        }
    }
}
