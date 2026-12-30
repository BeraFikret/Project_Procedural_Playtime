using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Taşıyıcı ayağın biçimi: eski dev şaftın geometrisi (RampPlanner rampası, Catwalks iç dolgusu, korkuluklar) tek
    /// hücrede; her kapı kendi bölümünde 6 × 5 m'lik ek açıklıktır. Soketler ve kutu karar karesinde ucuzdur; rampa planı
    /// ölçüler başına bir kez denenir (sonra önbellekte). Şaft, rampa ve iç dolgu ilk istendiğinde ya da Prefetch ile
    /// arka planda bir kez kurulur; bağlantı değişince yalnızca hücre yeniden kurulur. Thread-safe (kilitli).
    /// </summary>
    public sealed class FacilitySupportShape : GrowthShape
    {
        // Rampa planı denenmiş ölçüler (çap, kenar, aralık, üst, alt, uzantılar): döndürmeden bağımsızdır.
        private static readonly Dictionary<(int, int, int, int, int, int, int), string> Proven = new Dictionary<(int, int, int, int, int, int, int), string>();

        private readonly GridBox[] boxes;
        private readonly Socket[] sockets;
        private readonly object gate = new object();
        private readonly Dictionary<(double, int, double, int, int, int, int), Core> cores = new Dictionary<(double, int, double, int, int, int, int), Core>();
        private readonly HashSet<(double, int, double, int, int, int, int)> building = new HashSet<(double, int, double, int, int, int, int)>();

        private sealed class Core
        {
            public Shaft Shaft;
            public ShaftInterior Interior;
            public RampSegment[] Plan;
        }

        public FacilitySupportLayout Layout { get; }

        /// <summary>Asılı küplerin kuralı (yalnızca ucu açık ayakta kullanılır).</summary>
        public HangingRule Hanging { get; }

        public FacilitySupportShape(FacilitySupportLayout layout, HangingRule hanging = null)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            Hanging = hanging ?? HangingRule.None;
            boxes = new[] { layout.Box };
            sockets = new Socket[layout.DoorCount];
            for (int k = 0; k < sockets.Length; k++) sockets[k] = layout.DoorSocket(k);

            string problem = Prove(layout);
            if (problem != null) throw new ArgumentException($"{layout}: rampa kurulamıyor: {problem}");
        }

        public override CellKind Kind => CellKind.Shaft;
        public override IReadOnlyList<GridBox> Boxes => boxes;
        public override IReadOnlyList<Socket> Sockets => sockets;
        public override int CellCount => 1;
        public override int CellOf(int socket) => 0;

        /// <summary>Kapı k, yukarıdan k. bölümün tek ek açıklığıdır.</summary>
        public override int SlotOf(int socket) => CellPortal.ExtraSlotOf(socket, 0);

        /// <summary>Rampa planı bu ölçüler için denendi (şaft ve dolgu ilk istendiğinde kurulur).</summary>
        public override bool CellsProvenAtCreation => true;

        public override StructureCell[] Build(
            ulong[] cellIds, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz, IReadOnlyList<PortalLink> links)
        {
            Core core = GetCore(cellIds[0], frame, quarterTurns, dx, dy, dz);
            var array = new PortalLink[links.Count];
            for (int i = 0; i < array.Length; i++) array[i] = links[i];
            return new[] { core.Shaft.ToCell(array, core.Interior) };
        }

        /// <summary>Şaft, rampa ve iç dolgu hazır mı (Build ana iş parçacığında beklemeden döner mi)?</summary>
        public override bool IsBuildReady(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz)
        {
            lock (gate) return cores.ContainsKey(Key(frame, quarterTurns, dx, dy, dz));
        }

        /// <summary>Ağır kurulumu (rampa, şaft, iç dolgu) iş parçacığı havuzunda başlatır; sonuç senkron kurulumla aynıdır.</summary>
        public override void PrefetchBuild(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz) =>
            Prefetch(cellId, frame, quarterTurns, dx, dy, dz);

        private void Prefetch(ulong cellId, GrowthFrame frame, int quarterTurns, int dx, int dy, int dz)
        {
            var key = Key(frame, quarterTurns, dx, dy, dz);
            lock (gate)
            {
                if (cores.ContainsKey(key) || !building.Add(key)) return;
            }

            Task.Run(() =>
            {
                try
                {
                    GetCore(cellId, frame, quarterTurns, dx, dy, dz);
                }
                finally
                {
                    lock (gate) building.Remove(key);
                }
            });
        }

        /// <summary>Yerleşmiş rampa planı (testler: kapılar arası yürüme, eğim).</summary>
        public IReadOnlyList<RampSegment> PlanOf(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz) =>
            GetCore(cellId, frame, quarterTurns, dx, dy, dz).Plan;

        /// <summary>Yerleşmiş iç dolgu ve asılı küpler (testler, harita, uzak görünüm).</summary>
        public ShaftInterior InteriorOf(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz) =>
            GetCore(cellId, frame, quarterTurns, dx, dy, dz).Interior;

        /// <summary>Yerleşmiş şaft (testler ve harita).</summary>
        public Shaft ShaftOf(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz) =>
            GetCore(cellId, frame, quarterTurns, dx, dy, dz).Shaft;

        private Core GetCore(ulong cellId, in GrowthFrame frame, int turns, int dx, int dy, int dz)
        {
            var key = Key(frame, turns, dx, dy, dz);
            lock (gate)
            {
                if (cores.TryGetValue(key, out Core cached)) return cached;
            }

            Core core = Create(cellId, frame, turns, dx, dy, dz);
            lock (gate)
            {
                if (cores.TryGetValue(key, out Core other)) return other;

                cores.Add(key, core);
                return core;
            }
        }

        // Yerleşmiş şaft: kenarlar dünya yönlerinden, merkez girişin önünde (Apothem kadar içeride).
        private Core Create(ulong cellId, in GrowthFrame frame, int turns, int dx, int dy, int dz)
        {
            FacilitySupportLayout l = Layout;
            var portals = new RampPortal[l.DoorCount];
            for (int k = 0; k < portals.Length; k++)
            {
                portals[k] = new RampPortal(l.EdgeOf(Socket.Rotate(l.FacingOf(k), turns)), frame.OriginY + dy + l.DoorY(k));
            }

            ShaftSpec spec = SpecOf(l, cellId, frame.OriginY + dy, portals[0].Edge);
            RampSegment[] plan = RampPlanner.Plan(spec, portals);
            SocketPiece.Rotate(l.Apothem, 0, turns, out int cx, out int cz);
            double centerX = frame.WorldX(cx + dx), centerZ = frame.WorldZ(cz + dz);
            var interior = new ShaftInterior(l.Seed, spec, plan, centerX, centerZ, InteriorLayout.Catwalks,
                WorldSettings.Default.InteriorBandMeters, l.IsOpen ? Hanging : null);
            var shaft = new Shaft(spec, centerX, centerZ, portals, plan, interior.OpenRails, SocketTypeCatalog.Door,
                FacilitySupportLayout.DoorWidthCentimeters, FacilitySupportLayout.DoorHeightCentimeters);
            return new Core { Shaft = shaft, Interior = interior, Plan = plan };
        }

        // Şaftın ölçüleri; y0: girişin dünya yüksekliği (eşik).
        private static ShaftSpec SpecOf(FacilitySupportLayout l, ulong id, int y0, int startEdge) =>
            new ShaftSpec(id, l.Radius, l.Sides, FacilitySupportLayout.WallCentimeters, y0 + l.FloorY, y0 + l.TopY, y0 + l.DoorY(0),
                startEdge: startEdge, turnsCounterClockwise: true, hasCeiling: !l.IsOpen, hasFloor: !l.IsOpen);

        // Ölçüler için rampa planı bir kez denenir (döndürmeden bağımsız: yerel yönlerle).
        private static string Prove(FacilitySupportLayout l)
        {
            var key = (l.DiameterMeters, l.Sides, l.IntervalMeters, l.Above, l.Below, l.TopExtensionMeters, l.BottomExtensionMeters);
            lock (Proven)
            {
                if (Proven.TryGetValue(key, out string known)) return known;
            }

            var portals = new RampPortal[l.DoorCount];
            for (int k = 0; k < portals.Length; k++) portals[k] = new RampPortal(l.EdgeOf(l.FacingOf(k)), l.DoorY(k));
            string problem;
            try
            {
                ShaftSpec spec = SpecOf(l, 1, 0, portals[0].Edge);
                var plan = new List<RampSegment>();
                problem = RampPlanner.TryPlan(spec, portals, plan, out string error) ? null : error;

                // Bölümler ve büyük kapılar da kurulabilmeli (iç dolgusuz, bir kez).
                if (problem == null)
                {
                    new Shaft(spec, 0.0, 0.0, portals, plan, null, SocketTypeCatalog.Door, FacilitySupportLayout.DoorWidthCentimeters,
                        FacilitySupportLayout.DoorHeightCentimeters);
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                problem = exception.Message;
            }

            lock (Proven) Proven[key] = problem;
            return problem;
        }

        private static (double, int, double, int, int, int, int) Key(in GrowthFrame frame, int turns, int dx, int dy, int dz) =>
            (frame.OriginX, frame.OriginY, frame.OriginZ, turns, dx, dy, dz);
    }
}
