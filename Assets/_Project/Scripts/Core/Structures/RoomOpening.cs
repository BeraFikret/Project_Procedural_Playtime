namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Odanın kenar ortasındaki asıl açıklığına ek açıklık: duvarda istenen yerde bir kapı/vent/pencere ya da
    /// zeminde/tavanda dikdörtgen delik (kapak). Konumlar 1/16 m (odanın yerel ekseninde), ölçüler santimetre
    /// (1.8 × 2.4 m'lik kapı tam yazılsın diye). Değişmez.
    /// </summary>
    public readonly struct RoomOpening
    {
        public OpeningSurface Surface { get; }

        /// <summary>Soket türü (SocketTypeCatalog).</summary>
        public string Type { get; }

        /// <summary>Duvarda: kenar.</summary>
        public int Edge { get; }

        /// <summary>Duvarda: kenarın ortasından açıklığın ortasına, kenar yönünde (i. köşeden i+1.'ye) uzaklık (1/16 m).</summary>
        public int Offset { get; }

        /// <summary>Duvarda: eşiğin zeminden yüksekliği (1/16 m).</summary>
        public int Sill { get; }

        /// <summary>Zeminde/tavanda: deliğin merkezi, odanın merkezine göre yerel X ve Z (1/16 m).</summary>
        public int U { get; }
        public int V { get; }

        /// <summary>Duvarda genişlik × yükseklik; zeminde/tavanda yerel X × yerel Z (santimetre).</summary>
        public int Width { get; }
        public int Height { get; }

        /// <summary>Kapak durumu (yalnızca Locked anlamlıdır; Sealed açıklık hiç eklenmez). Kilitli açıklık bağlanamaz.</summary>
        public SocketLock Lock { get; }
        public string LockReason { get; }

        /// <summary>Türün geometri kesimi; WithOpening türden yazar (sonradan katalog aranmaz).</summary>
        public EdgeState Cut { get; }

        /// <summary>Türün kapak biçimi; WithOpening türden yazar.</summary>
        public CoverStyle Cover { get; }

        private RoomOpening(
            OpeningSurface surface, string type, int edge, int offset, int sill, int u, int v, int width, int height,
            SocketLock lockState, string lockReason, EdgeState cut, CoverStyle cover = CoverStyle.None, bool landing = false)
        {
            Cover = cover;
            IsLanding = landing;
            Surface = surface;
            Type = type;
            Edge = edge;
            Offset = offset;
            Sill = sill;
            U = u;
            V = v;
            Width = width;
            Height = height;
            Lock = lockState;
            LockReason = lockReason;
            Cut = cut;
        }

        public static RoomOpening InWall(string type, int edge, int offset, int sill, int widthCm, int heightCm) =>
            new RoomOpening(OpeningSurface.Wall, type, edge, offset, sill, 0, 0, widthCm, heightCm, SocketLock.None, null, EdgeState.Door);

        public static RoomOpening InFloor(string type, int u, int v, int widthCm, int depthCm) =>
            new RoomOpening(OpeningSurface.Floor, type, -1, 0, 0, u, v, widthCm, depthCm, SocketLock.None, null, EdgeState.Door);

        public static RoomOpening InCeiling(string type, int u, int v, int widthCm, int depthCm) =>
            new RoomOpening(OpeningSurface.Ceiling, type, -1, 0, 0, u, v, widthCm, depthCm, SocketLock.None, null, EdgeState.Door);

        /// <summary>Aynı açıklık, kilitli (kapağı görünür, açılmaz).</summary>
        public RoomOpening Locked(string reason) =>
            new RoomOpening(Surface, Type, Edge, Offset, Sill, U, V, Width, Height, SocketLock.Locked, reason, Cut, Cover, IsLanding);

        /// <summary>
        /// Aynı açıklık, eşiği yürünen döşeme (zeminden yukarıdaki kapı bir platformun hizasında; ör. taşıyıcı ayağın
        /// büyük kapıları). Duvar kalınlığındaki eşik zemin sayılır.
        /// </summary>
        public RoomOpening AsLanding() =>
            new RoomOpening(Surface, Type, Edge, Offset, Sill, U, V, Width, Height, Lock, LockReason, Cut, Cover, true);

        internal RoomOpening WithType(SocketTypeDefinition type) =>
            new RoomOpening(Surface, Type, Edge, Offset, Sill, U, V, Width, Height, Lock, LockReason, type.Cut, type.Cover, IsLanding);

        public bool IsHorizontal => Surface != OpeningSurface.Wall;

        /// <summary>Altı yürünen döşeme mi? Zemin ya da platform hizasındaki kapı kesimi (vent'in eşiği duvardır).</summary>
        public bool IsWalkable => Cut == EdgeState.Door && (Sill == 0 || IsLanding);

        /// <summary>Eşiği bir platformun hizasında mı (AsLanding)?</summary>
        public bool IsLanding { get; }

        public override string ToString() => Surface == OpeningSurface.Wall
            ? $"{Type} kenar {Edge} kayma {Offset} eşik {Sill} {Width}x{Height} cm"
            : $"{Type} {Surface} ({U}, {V}) {Width}x{Height} cm";
    }
}
