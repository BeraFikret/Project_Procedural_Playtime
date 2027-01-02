using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Bir hücrenin kitini kuralla dizer: kolon + kiriş çerçeveleri, lambalar, kablo tavası, boru, ızgara ve sarkan
    /// kablolar; merdivende korkuluk ve lambalar (KitStairPlanner). Yalnızca hücrenin kendi geometrisini, portallarını ve
    /// parçasının kararlarını (KitHistory) okur; kapıların arkasına bakmaz.
    /// <para>
    /// Yerel çerçeve: t koridor boyunca, s enine (ikisi de iç köşeden, dünyanın artan yönünde); yan 0 s = 0 duvarı, yan 1
    /// karşısı. Kararlar tamsayıdır (1/1600 m: hem 1/16 m hem santimetre tam sayı olur). Thread-safe değildir.
    /// </para>
    /// </summary>
    public sealed class KitPlanner
    {
        /// <summary>Karar birimi: metrede 1600.</summary>
        internal const int M = 1600;

        private const int UnitScale = M / StructureUnits.PerMeter;
        private const int CentimeterHalf = M / 200;

        internal const int FrameSpacing = 4 * M;
        private const int FrameStep = M / 4;
        private const int PreferredStart = 2 * M;
        private const int ColumnHalf = M / 4;
        private const int ColumnToOpening = M / 4;
        private const int ColumnToEnd = M / 2;
        internal const double ColumnWidth = 0.5, ColumnDepth = 0.25, BeamHeight = 0.3, BeamWidth = 0.4;

        private const int LampHalf = M * 6 / 10;
        private const int LampToEnd = M / 10;

        /// <summary>Çıplak ampulün camı, tavandaki askının bu kadar altında.</summary>
        public const double BulbDrop = 0.57;
        private const int WideCorridor = 5 * M;

        private const double ServiceGap = 0.25, FootGap = 0.2, TrayBelow = 0.45, PipeBelow = 0.41;

        // Tava ayağının en alt noktasının tavana uzaklığı, küçük payla: üstü bundan yukarıda olan açıklığın önünden geçmez.
        private const int ServiceClear = M * 75 / 100;

        private const int GrillePercent = 10;
        private const int GrilleHalf = M * 3 / 10;
        private const int GrilleClear = M * 3 / 10;
        private const double GrilleLow = 0.6, GrilleHigh = 0.9;

        // Sarkan kablolar (A, B, C): x yarı boyu ve tavandan indiği yer; duvara dik kalınlıkları.
        private static readonly int[] CableHalf = { M * 52 / 100, M * 10 / 100, M * 102 / 100 };
        private static readonly int[] CableDrop = { M * 97 / 100, M * 126 / 100, M * 60 / 100 };
        private const int CableDepth = M * 23 / 100;
        private const int CableClear = 2 * M;
        private const int CableToEnd = M;
        private const int CablePastService = M * 65 / 100;
        private const int CableToLamp = M * 3 / 10;
        private const int TallForB = 4 * M;

        // Kırık parça ve sarkan kablo eşikleri; şans on binde (yıpranma başına).
        private const int DamageFrom = 25, DamagePerWear = 40;
        private const int LampFrom = 20, LampPerWear = 50;
        private const int CableFrom = 20, CablePerWear = 60;

        internal struct Opening
        {
            /// <summary>0 ve 1 yan duvarlar, 2 baş (t = 0), 3 son.</summary>
            public int Wall;
            public int Low, High;
            public int Top;
        }

        internal struct Frame
        {
            public int T;
            public bool Left, Right;
            public bool BrokenLeft, BrokenRight, BrokenBeam;
            public bool Damaged => BrokenLeft || BrokenRight || BrokenBeam;
        }

        private readonly KitHistory history;
        private readonly KitStairPlanner stairs = new KitStairPlanner();
        private readonly List<KitPlacement> placements = new List<KitPlacement>(256);
        private readonly List<Aabb> colliders = new List<Aabb>(64);
        private readonly List<KitLamp> lamps = new List<KitLamp>(32);
        private readonly KitLampStates lampStates = new KitLampStates();
        private readonly List<Opening> openings = new List<Opening>(16);
        private readonly List<(int LowT, int HighT)> ceilingHoles = new List<(int, int)>(2);
        private readonly List<Frame> frames = new List<Frame>(32);
        private readonly List<int> candidates = new List<int>(32);
        private readonly KitDecorPlanner decor;
        private readonly List<bool> damaged = new List<bool>(32);

        // Hücrenin çerçevesi.
        private bool alongX;
        private double minX, minZ, floor;
        private int length, width, height;
        private int wear;
        private ulong detailHash;

        public KitPlanner(KitHistory history)
        {
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            decor = new KitDecorPlanner(this);
            rooms = new KitRoomPlanner(this);
        }

        public KitHistory History => history;

        // KitDecorPlanner'ın okudukları: hücrenin çerçevesi ve birinci kitin kararları.
        internal int Length => length;
        internal int Width => width;
        internal List<Opening> Openings => openings;
        internal List<Frame> Frames => frames;
        internal int Height => height;
        internal bool AlongX => alongX;
        internal List<(int T, int Side)> Cables => cables;
        internal List<(int Low, int High)> FloorHoles => floorHoles;
        internal IReadOnlyList<KitPlacement> Placements => placements;
        internal IReadOnlyList<Aabb> Boxes => colliders;
        internal bool HasCeilingHole => ceilingHoles.Count > 0;

        // Dünyadaki nokta koridorun çerçevesinde.
        internal void Local(Vec3 p, out double t, out double s, out double y)
        {
            (t, s) = alongX ? (p.X - minX, p.Z - minZ) : (p.Z - minZ, p.X - minX);
            y = p.Y - floor;
        }

        internal void Add(in KitPlacement placement) => placements.Add(placement);

        // Denenip sığmayan kümenin geri alınması.
        internal int Mark() => placements.Count * 65536 + colliders.Count;

        internal void Revert(int mark)
        {
            placements.RemoveRange(mark / 65536, placements.Count - mark / 65536);
            colliders.RemoveRange(mark % 65536, colliders.Count - mark % 65536);
        }

        private readonly KitRoomPlanner rooms;

        /// <summary>Koridoru kapatan yıkıntının ortası (t); yoksa eksi.</summary>
        internal int CollapseAt { get; private set; } = -1;

        /// <summary>Yıkıntının bölgesi yarı boyu: parçalar ona girmez.</summary>
        internal const int CollapseHalf = M * 31 / 10;

        internal bool InCollapse(int t, int half) => CollapseAt >= 0 && Math.Abs(t - CollapseAt) < CollapseHalf + half;

        // Yerel +X'i artan (ya da azalan) t yönüne bakan parçanın çeyrek turu.
        internal int TurnsAlong(bool forward) => alongX ? (forward ? 0 : 2) : (forward ? 3 : 1);

        private readonly List<(int T, int Side)> cables = new List<(int, int)>(16);
        private readonly List<(int Low, int High)> floorHoles = new List<(int, int)>(2);
        private KitDecorRule rule = KitDecorRule.None;

        // Koridorun kesiti; sığınakta duvar dibindeki eğim ve kaburga kadar içeride kalınır (DESIGN.md bölüm 25).
        private bool isBunker;
        internal bool IsBunker => isBunker;
        internal int Inset => isBunker ? BunkerInset : 0;
        private const int BunkerInset = M * 45 / 100;

        // Parçanın bütün hücrelerinde tavan lambası aynı türdür: ya hepsi floresan ya hepsi ampul.
        private bool hasBulbs;

        public KitPlan Plan(StructureCell cell)
        {
            KitCellContext context = history.ContextOf(cell);
            if (context.Coverage == KitCoverage.None) return KitPlan.Empty;

            placements.Clear();
            colliders.Clear();
            lamps.Clear();
            lampStates.Clear();
            decor.Clear();
            cables.Clear();
            rooms.Clear();
            CollapseAt = -1;
            isBunker = context.Coverage == KitCoverage.Corridor && (context.Profile == CorridorProfile.Octagon || context.Profile == CorridorProfile.Vault);
            wear = context.Piece.Wear;
            rule = history.DecorOf(context.Piece.AreaId);
            hasBulbs = context.Coverage != KitCoverage.Stairs && SiteRandom.Pick(history.HashOf(context.PieceId, HashChannel.KitLampType), 0, 100) < rule.BulbPercent;
            double path = -1.0;
            if (context.Coverage == KitCoverage.Stairs)
            {
                stairs.Plan(cell, history.HashOf(cell.Id, HashChannel.KitLamps), LampChance(wear), placements, lamps, lampStates, out path);
            }
            else if (SetFrame(cell))
            {
                if (context.Coverage == KitCoverage.LampsOnly)
                {
                    AddRoomLamps(cell.Id);
                    rooms.Add(context.Piece.RoomSet, history.HashOf(cell.Id, HashChannel.KitRoomSet), wear);
                }
                else if (CorridorTurn.TryGet(cell.Rooms[0], out CorridorTurn turn))
                {
                    AddTurnLamp(cell.Id, turn);
                    path = Meters(length);
                }
                else
                {
                    if (history.TryGetCollapse(cell, out double cx, out double cz)) CollapseAt = (int)Math.Round((alongX ? cx - minX : cz - minZ) * M);
                    AddCorridor(cell, context);
                    path = Meters(length);
                }
            }

            if (lamps.Count > 0)
            {
                lampStates.Apply(lamps, history.HashOf(cell.Id, HashChannel.KitLampState), history.RuleOf(context.Piece.AreaId).Lighting, path);
            }

            if (rooms.IsDark)
            {
                for (int i = 0; i < lamps.Count; i++) if (!lamps[i].IsBroken) lamps[i] = lamps[i].With(KitLampState.Dark);
            }

            if (rooms.Bulb.HasValue)
            {
                placements.Add(new KitPlacement(KitPart.Ampul_Ciplak, rooms.Bulb.Value, alongX ? 0 : 3));
                lamps.Add(new KitLamp(rooms.Bulb.Value - new Vec3(0, BulbDrop, 0), new Vec3(0, -1, 0), new Vec3(0, -1, 0), KitLampState.Lit, -1, KitLampKind.Bulb));
            }

            if (rule.HasEmergency) decor.AddAlarms(cell, context);
            lamps.AddRange(rooms.Lamps);
            lamps.AddRange(decor.Lamps);
            return placements.Count == 0 ? KitPlan.Empty : new KitPlan(placements.ToArray(), colliders.ToArray(), lamps.ToArray(), decor.Waters, decor.HasSensor, decor.Breaches.Holes.ToArray());
        }

        /// <summary>Bozuk lamba olasılığı, on binde.</summary>
        internal static int LampChance(int wear) => Math.Max(0, wear - LampFrom) * LampPerWear;

        // Yalnızca eksenlere hizalı, tek odalı, zeminli ve tavanlı dikdörtgen hücreler.
        private bool SetFrame(StructureCell cell)
        {
            if (cell.Rooms.Count != 1) return false;

            PrismRoom room = cell.Rooms[0];
            if (room.Shape != RoomShape.Rectangle || room.YawDegrees != 0 || !room.HasFloor || !room.HasCeiling) return false;

            alongX = room.HalfWidth >= room.HalfDepth;
            minX = room.CenterXMeters - StructureUnits.ToMeters(room.HalfWidth);
            minZ = room.CenterZMeters - StructureUnits.ToMeters(room.HalfDepth);
            floor = room.FloorYMeters;
            length = 2 * (alongX ? room.HalfWidth : room.HalfDepth) * UnitScale;
            width = 2 * (alongX ? room.HalfDepth : room.HalfWidth) * UnitScale;
            height = room.Height * UnitScale;
            CollectOpenings(room);
            return true;
        }

        // Açıklıklar: kenar ortasındaki asıl kapılar ve ek açıklıklar (kilitliler dahil), tavan delikleri.
        private void CollectOpenings(in PrismRoom room)
        {
            openings.Clear();
            ceilingHoles.Clear();
            floorHoles.Clear();
            for (int edge = 0; edge < 4; edge++)
            {
                EdgeState state = room.GetEdge(edge);
                if (state == EdgeState.Solid) continue;

                int edgeLength = room.GetEdgeLength(edge) * UnitScale;
                if (state == EdgeState.Open)
                {
                    openings.Add(new Opening { Wall = WallOf(edge), Low = 0, High = edgeLength, Top = height });
                    continue;
                }

                int half = (int)Math.Round(PrismRoom.OpeningWidth(state) * 0.5 * M);
                room.GetOpeningHeights(edge, out _, out double lintel);
                openings.Add(new Opening
                {
                    Wall = WallOf(edge), Low = edgeLength / 2 - half, High = edgeLength / 2 + half, Top = (int)Math.Round((lintel - floor) * M),
                });
            }

            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                RoomOpening o = extras[i];
                int half = o.Width * CentimeterHalf;
                if (o.Surface == OpeningSurface.Ceiling || o.Surface == OpeningSurface.Floor)
                {
                    int middle = length / 2 + (alongX ? o.U : o.V) * UnitScale;
                    int reach = alongX ? half : o.Height * CentimeterHalf;
                    (o.Surface == OpeningSurface.Floor ? floorHoles : ceilingHoles).Add((middle - reach, middle + reach));
                    continue;
                }

                // Kayma köşe i'den i+1'e: güneyde +X, doğuda +Z, kuzeyde -X, batıda -Z.
                int edgeLength = room.GetEdgeLength(o.Edge) * UnitScale;
                int at = edgeLength / 2 + (o.Edge < 2 ? o.Offset : -o.Offset) * UnitScale;
                openings.Add(new Opening
                {
                    Wall = WallOf(o.Edge), Low = at - half, High = at + half, Top = o.Sill * UnitScale + o.Height * 2 * CentimeterHalf,
                });
            }
        }

        // Kenarlar: 0 güney, 1 doğu, 2 kuzey, 3 batı.
        private int WallOf(int edge)
        {
            if (alongX) return edge == 0 ? 0 : edge == 2 ? 1 : edge == 3 ? 2 : 3;
            return edge == 3 ? 0 : edge == 1 ? 1 : edge == 0 ? 2 : 3;
        }

        internal static double Meters(int value) => value / (double)M;

        internal Vec3 At(double t, double s, double y) => alongX ? new Vec3(minX + t, floor + y, minZ + s) : new Vec3(minX + s, floor + y, minZ + t);

        // Yan duvardan d uzakta nokta.
        internal Vec3 AtWall(int side, double t, double d, double y) => At(t, side == 0 ? d : Meters(width) - d, y);

        // Duvara bakan (+Z'si duvara dönük) parçanın çeyrek turu.
        internal int WallTurns(int side) => alongX ? (side == 0 ? 2 : 0) : (side == 0 ? 3 : 1);

        private void AddRoomLamps(ulong cellId)
        {
            ulong hash = history.HashOf(cellId, HashChannel.KitLamps);
            int countT = Math.Max(1, (length + FrameSpacing / 2) / FrameSpacing);
            int countS = Math.Max(1, (width + FrameSpacing / 2) / FrameSpacing);
            if (length < 2 * (LampHalf + LampToEnd)) return;

            for (int i = 0; i < countT; i++)
            {
                for (int k = 0; k < countS; k++)
                {
                    int t = length / 2 + (2 * i - countT + 1) * FrameSpacing / 2;
                    int s = width / 2 + (2 * k - countS + 1) * FrameSpacing / 2;
                    AddLamp(t, s, SiteRandom.Pick(hash, i * 64 + k, 10000) < LampChance(wear), k, -1);
                }
            }
        }

        private void AddLamp(int t, int s, bool isBroken, int row, int pair)
        {
            if (HitsHole(t, LampHalf) || InCollapse(t, LampHalf)) return;

            Vec3 at = At(Meters(t), Meters(s), Meters(height));

            // Floresanın yerine çıplak ampul; lambanın durumu (kırık dahil) aynı kalır.
            if (hasBulbs)
            {
                placements.Add(new KitPlacement(KitPart.Ampul_Ciplak, at, alongX ? 0 : 3));
                lamps.Add(new KitLamp(at - new Vec3(0, BulbDrop, 0), new Vec3(0, -1, 0), new Vec3(0, -1, 0),
                    isBroken ? KitLampState.Broken : KitLampState.Lit, pair, KitLampKind.Bulb));
                lampStates.Add(row, Meters(t));
                return;
            }

            placements.Add(new KitPlacement(isBroken ? KitPart.Lamba_Tavan_Bozuk : KitPart.Lamba_Floresan, at, alongX ? 0 : 3, mount: KitMount.Ceiling));
            lamps.Add(new KitLamp(at - new Vec3(0, KitStairPlanner.LampDepth, 0), alongX ? new Vec3(1, 0, 0) : new Vec3(0, 0, 1), new Vec3(0, -1, 0),
                isBroken ? KitLampState.Broken : KitLampState.Lit, pair));
            lampStates.Add(row, Meters(t));
        }

        private bool HitsHole(int t, int half)
        {
            foreach ((int low, int high) in ceilingHoles)
            {
                if (t + half > low && t - half < high) return true;
            }

            return false;
        }

        // Dönüş kutusu: yalnızca orta çizginin ortasında bir tavan lambası.
        private void AddTurnLamp(ulong cellId, in CorridorTurn turn)
        {
            Local(turn.Middle(0.5), out double t, out double s, out double _);
            AddLamp((int)Math.Round(t * M), (int)Math.Round(s * M), SiteRandom.Pick(history.HashOf(cellId, HashChannel.KitLamps), 0, 10000) < LampChance(wear), 0, -1);
        }

        // Sığınak kesiti: kolon, kiriş, boru, tava, ızgara ve kablo yok (hepsi pahın içine girerdi); lambalar tavan ortasında,
        // kaburgaların arasında.
        private void AddBunker(StructureCell cell, in KitCellContext context)
        {
            frames.Clear();
            ulong hash = history.HashOf(cell.Id, HashChannel.KitLamps);
            int bays = CorridorSolids.BaysOf(Meters(length));
            for (int i = 0; i < bays && length >= 2 * (LampHalf + LampToEnd); i++)
            {
                AddLamp((int)((2L * i + 1) * length / (2 * bays)), width / 2, SiteRandom.Pick(hash, 2 * i, 10000) < LampChance(wear), 0, -1);
            }

            decor.AddCorridor(cell.Id, context, rule, PreferredStart, WearShare(context));
        }

        private int WearShare(in KitCellContext context)
        {
            int areaWear = history.RuleOf(context.Piece.AreaId).Wear;
            return areaWear <= 0 ? 100 : Math.Max(50, Math.Min(150, 100 * wear / areaWear));
        }

        private void AddCorridor(StructureCell cell, in KitCellContext context)
        {
            detailHash = history.HashOf(cell.Id, HashChannel.KitDetails);
            if (isBunker)
            {
                AddBunker(cell, context);
                return;
            }
            int start = PlaceFrames(out bool columnsFit, out bool beamsFit);
            RollDamage(cell.Id, columnsFit, beamsFit);
            for (int i = 0; i < frames.Count; i++) AddFrame(frames[i], i, beamsFit);

            // Lambalar bölme ortalarında; hiç bölme yoksa ortada tek.
            ulong lampHash = history.HashOf(cell.Id, HashChannel.KitLamps);
            int lampCount = 0;
            for (int t = start - FrameSpacing / 2, i = 0; t < length; t += FrameSpacing, i++)
            {
                if (t - LampHalf < LampToEnd || t + LampHalf > length - LampToEnd) continue;

                AddCorridorLamps(t, lampHash, i);
                lampCount++;
            }

            if (lampCount == 0 && length >= 2 * (LampHalf + LampToEnd)) AddCorridorLamps(length / 2, lampHash, 1000);

            AddServices(context, start, out int traySide, out int pipeSide);
            for (int t = start - FrameSpacing / 2, bay = 0; t - FrameSpacing / 2 < length; t += FrameSpacing, bay++)
            {
                AddBayDetails(t, bay, traySide, pipeSide);
            }

            decor.AddCorridor(cell.Id, context, rule, start, WearShare(context));
        }

        private void AddCorridorLamps(int t, ulong hash, int bay)
        {
            int rows = width < WideCorridor ? 1 : 2;
            for (int r = 0; r < rows; r++)
            {
                AddLamp(t, LampRow(r, rows), SiteRandom.Pick(hash, 2 * bay + r, 10000) < LampChance(wear), r, rows > 1 ? bay : -1);
            }
        }

        private int LampRow(int row, int rows) => rows == 1 ? width / 2 : width / 2 + (row == 0 ? -width / 5 : width / 5);

        // En çok kolon sığan başlangıç; eşitlikte 2 m'ye en yakını, sonra küçüğü.
        private int PlaceFrames(out bool columnsFit, out bool beamsFit)
        {
            columnsFit = height % M == 0 && height >= 2 * M;
            beamsFit = width % M == 0 && width >= 2 * M;
            int best = PreferredStart, bestCount = -1;
            for (int start = 0; start < FrameSpacing; start += FrameStep)
            {
                int count = 0;
                for (int t = start; t < length; t += FrameSpacing)
                {
                    if (!FrameFits(t)) continue;
                    if (ColumnFits(0, t)) count++;
                    if (ColumnFits(1, t)) count++;
                }

                if (count > bestCount || count == bestCount && Math.Abs(start - PreferredStart) < Math.Abs(best - PreferredStart))
                {
                    best = start;
                    bestCount = count;
                }
            }

            frames.Clear();
            for (int t = best; t < length; t += FrameSpacing)
            {
                if (!FrameFits(t)) continue;
                frames.Add(new Frame { T = t, Left = columnsFit && ColumnFits(0, t), Right = columnsFit && ColumnFits(1, t) });
            }

            return best;
        }

        private bool FrameFits(int t) =>
            t - ColumnHalf >= ColumnToEnd && t + ColumnHalf <= length - ColumnToEnd && !HitsHole(t, ColumnHalf) && !InCollapse(t, ColumnHalf);

        private bool ColumnFits(int side, int t)
        {
            foreach (Opening o in openings)
            {
                if (o.Wall == side && t + ColumnHalf + ColumnToOpening > o.Low && t - ColumnHalf - ColumnToOpening < o.High) return false;
            }

            return true;
        }

        // Her kırılabilir parça ayrı zar; sonra bir kümeleme turu: iki komşu çerçevesi hasarlı olan hasarlanır, hasarlı
        // komşusu olmayanın yarısı onarılır (tur, ilk zarın sonucuna bakar).
        private void RollDamage(ulong cellId, bool columnsFit, bool beamsFit)
        {
            int chance = Math.Max(0, wear - DamageFrom) * DamagePerWear;
            if (chance == 0) return;

            ulong hash = history.HashOf(cellId, HashChannel.KitDamage);
            bool beamBreaks = beamsFit;
            damaged.Clear();
            for (int i = 0; i < frames.Count; i++)
            {
                Frame f = frames[i];
                f.BrokenLeft = f.Left && SiteRandom.Pick(hash, 8 * i, 10000) < chance;
                f.BrokenRight = f.Right && SiteRandom.Pick(hash, 8 * i + 1, 10000) < chance;
                f.BrokenBeam = beamBreaks && SiteRandom.Pick(hash, 8 * i + 2, 10000) < chance;
                frames[i] = f;
                damaged.Add(f.Damaged);
            }

            for (int i = 0; i < frames.Count; i++)
            {
                bool before = i > 0 && damaged[i - 1], after = i + 1 < frames.Count && damaged[i + 1];
                Frame f = frames[i];
                if (!damaged[i] && before && after)
                {
                    int pick = SiteRandom.Pick(hash, 8 * i + 3, 3);
                    if (pick == 0 && f.Left) f.BrokenLeft = true;
                    else if (pick == 1 && f.Right) f.BrokenRight = true;
                    else if (beamBreaks) f.BrokenBeam = true;
                    else if (f.Left) f.BrokenLeft = true;
                    else f.BrokenRight = f.Right;
                }
                else if (damaged[i] && !before && !after && SiteRandom.Pick(hash, 8 * i + 4, 2) == 0)
                {
                    f.BrokenLeft = f.BrokenRight = f.BrokenBeam = false;
                }

                frames[i] = f;
            }
        }

        private void AddFrame(in Frame f, int index, bool beamsFit)
        {
            double t = Meters(f.T), h = Meters(height), w = Meters(width);
            if (f.Left) AddColumn(0, t, h, f.BrokenLeft);
            if (f.Right) AddColumn(1, t, h, f.BrokenRight);
            if (!beamsFit) return;

            // Yerel +X enine, artan s yönünde.
            int across = alongX ? 3 : 0;
            placements.Add(new KitPlacement(KitPart.Kiris_Uc, At(t, 0, h), across));
            placements.Add(new KitPlacement(KitPart.Kiris_Uc, At(t, w, h), across + 2));
            int middles = width / M - 1;
            int broken = f.BrokenBeam ? SiteRandom.Pick(detailHash, 100000 + index, middles) : -1;
            for (int i = 0; i < middles; i++)
            {
                placements.Add(new KitPlacement(i == broken ? KitPart.Kiris_Orta_Kirik : KitPart.Kiris_Orta, At(t, 0.5 + i, h), across));
            }

            AddBox(At(t - BeamWidth * 0.5, 0, h - BeamHeight), At(t + BeamWidth * 0.5, w, h));
        }

        private void AddColumn(int side, double t, double h, bool isBroken)
        {
            int turns = WallTurns(side);
            placements.Add(new KitPlacement(KitPart.Kolon_Kaide, AtWall(side, t, 0, 0), turns));
            int bodies = height / M - 1;
            for (int i = 0; i < bodies; i++)
            {
                placements.Add(new KitPlacement(isBroken && i == 0 ? KitPart.Kolon_Govde_Kirik : KitPart.Kolon_Govde, AtWall(side, t, 0, 0.5 + i), turns));
            }

            placements.Add(new KitPlacement(KitPart.Kolon_Baslik, AtWall(side, t, 0, h - 0.5), turns));
            AddBox(AtWall(side, t - ColumnWidth * 0.5, 0, 0), AtWall(side, t + ColumnWidth * 0.5, ColumnDepth, h));
        }

        internal void AddBox(Vec3 a, Vec3 b) => colliders.Add(Aabb.Union(new Aabb(a, a), new Aabb(b, b)));

        // Kablo tavası ve boru: karşılıklı iki yan duvar boyunca, kolonlara oturur. Yan, girişten uzaklaşan yöne göredir;
        // yüksek açıklığı ya da hiç kolonu olmayan duvarda olmaz (öbür yan uygunsa yer değiştirirler).
        private void AddServices(in KitCellContext context, int start, out int traySide, out int pipeSide)
        {
            traySide = pipeSide = -1;
            KitPieceState piece = context.Piece;
            if (!piece.HasTray && !piece.HasPipe) return;

            double middle = alongX ? minX : minZ;
            middle += Meters(length) * 0.5;
            bool forward = middle >= (alongX ? context.FromX : context.FromZ);

            // +X'e giderken sol +Z'dir (yan 1); +Z'ye giderken sol -X'tir (yan 0).
            int left = alongX == forward ? 1 : 0;
            int wanted = piece.LeftSide ? left : 1 - left;
            bool low = ServiceFits(0), high = ServiceFits(1);
            if (piece.HasTray && piece.HasPipe)
            {
                bool swap = !(wanted == 0 ? low : high) && (wanted == 0 ? high : low);
                int side = swap ? 1 - wanted : wanted;
                traySide = (side == 0 ? low : high) ? side : -1;
                pipeSide = (side == 0 ? high : low) ? 1 - side : -1;
            }
            else
            {
                int side = piece.HasTray ? wanted : 1 - wanted;
                if (!(side == 0 ? low : high)) side = 1 - side;
                if (!(side == 0 ? low : high)) return;
                if (piece.HasTray) traySide = side;
                else pipeSide = side;
            }

            if (traySide >= 0)
            {
                AddRun(traySide, KitPart.Kablo_Tava, TrayBelow);
                AddRun(traySide, KitPart.Kablo_Demet, TrayBelow);
                AddAtColumns(traySide, KitPart.Kablo_Tava_Ayak, FootGap, TrayBelow);
            }

            if (pipeSide < 0) return;

            AddRun(pipeSide, KitPart.Boru_Duz, PipeBelow);
            AddAtColumns(pipeSide, KitPart.Boru_Kelepce, ServiceGap, PipeBelow);
            if (!context.HasValve) return;

            // Vana bir bölmenin ortasında (kelepçelere 2 m).
            int bays = Math.Max(1, length / FrameSpacing);
            int t = start - FrameSpacing / 2 + SiteRandom.Pick(detailHash, 100, bays) * FrameSpacing;
            if (t < M) t += FrameSpacing;
            if (t > length - M) t = length / 2;
            placements.Add(new KitPlacement(KitPart.Boru_Vana, AtWall(pipeSide, Meters(t), ServiceGap, Meters(height) - PipeBelow), WallTurns(pipeSide)));
        }

        private bool ServiceFits(int side)
        {
            foreach (Opening o in openings)
            {
                if (o.Wall == side && o.Top > height - ServiceClear) return false;
            }

            foreach (Frame f in frames)
            {
                if (side == 0 ? f.Left : f.Right) return true;
            }

            return false;
        }

        // Duvar boyunca kesintisiz: round(boy) parça, boya tam oturacak ölçekte.
        private void AddRun(int side, KitPart part, double below)
        {
            double total = Meters(length);
            int count = Math.Max(1, (length + M / 2) / M);
            double piece = total / count;
            for (int i = 0; i < count; i++)
            {
                placements.Add(new KitPlacement(part, AtWall(side, (i + 0.5) * piece, ServiceGap, Meters(height) - below), WallTurns(side), piece));
            }
        }

        private void AddAtColumns(int side, KitPart part, double gap, double below)
        {
            foreach (Frame f in frames)
            {
                if (!(side == 0 ? f.Left : f.Right)) continue;
                placements.Add(new KitPlacement(part, AtWall(side, Meters(f.T), gap, Meters(height) - below), WallTurns(side)));
            }
        }

        // Bölme başına ızgara (%10) ve yıpranmaya göre sarkan kablo. middle: bölmenin ortası.
        private void AddBayDetails(int middle, int bay, int traySide, int pipeSide)
        {
            if (InCollapse(middle, FrameSpacing / 2)) return;
            int draw = 1000 + 16 * bay;
            int grilleSide = -1, grilleT = 0;
            if (SiteRandom.Pick(detailHash, draw, 100) < GrillePercent)
            {
                int side = SiteRandom.Pick(detailHash, draw + 1, 2);
                CollectWallSpots(side, middle, GrilleHalf, GrilleClear, GrilleClear);
                if (candidates.Count > 0)
                {
                    grilleSide = side;
                    grilleT = candidates[SiteRandom.Pick(detailHash, draw + 2, candidates.Count)];
                    double y = SiteRandom.Pick(detailHash, draw + 3, 2) == 0 ? GrilleLow : Meters(height) - GrilleHigh;
                    placements.Add(new KitPlacement(KitPart.Izgara, AtWall(side, Meters(grilleT), 0, y), WallTurns(side)));
                }
            }

            int chance = Math.Max(0, wear - CableFrom) * CablePerWear;
            if (chance == 0 || SiteRandom.Pick(detailHash, draw + 4, 10000) >= chance) return;

            int kind = SiteRandom.Pick(detailHash, draw + 5, 3);
            int cableSide = SiteRandom.Pick(detailHash, draw + 6, 2);
            int half = CableHalf[kind];
            bool wallOnly = height - CableDrop[kind] < CableClear || kind == 1 && height < TallForB;
            int distance = wallOnly ? 0 : PickCableDistance(cableSide == traySide || cableSide == pipeSide, draw + 7);

            // Duvar dibindeyse o yandaki kolon ve açıklıklardan, ortadaysa iki yandaki açıklıklardan uzak.
            CollectWallSpots(cableSide, middle, half, distance == 0 ? 0 : -1, CableToEnd);
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                int t = candidates[i];
                bool blocked = InFrontOfOpening(1 - cableSide, t, half) || HitsHole(t, half) || HitsBeam(t, half) ||
                    distance == 0 && grilleSide == cableSide && Math.Abs(t - grilleT) < half + GrilleHalf;
                if (blocked) candidates.RemoveAt(i);
            }

            if (candidates.Count == 0) return;

            int at = candidates[SiteRandom.Pick(detailHash, draw + 8, candidates.Count)];
            placements.Add(new KitPlacement(KitPart.Kablo_Sarkan_A + kind, AtWall(cableSide, Meters(at), Meters(distance), Meters(height)), WallTurns(cableSide)));
            cables.Add((at, cableSide));
        }

        // Kablonun duvardan uzaklığı: 0 (duvar dibi) ya da tavanın/borunun ötesinde, lamba sıralarına değmeyen bir yer.
        private int PickCableDistance(bool hasService, int draw)
        {
            candidates.Clear();
            candidates.Add(0);
            int rows = width < WideCorridor ? 1 : 2;
            for (int d = hasService ? CablePastService : ColumnHalf + M / 10; d + CableDepth <= width / 2 + CableDepth; d += M / 8)
            {
                bool clear = true;
                for (int r = 0; r < rows; r++)
                {
                    int row = LampRow(r, rows);
                    if (d + CableDepth + CableToLamp > row && d - CableToLamp < row) clear = false;
                }

                if (clear) candidates.Add(d);
            }

            return candidates[SiteRandom.Pick(detailHash, draw, candidates.Count)];
        }

        // Bölmedeki 0.25 m adımlı, parçanın yarı boyu half ile sığan yerler; columnGap < 0 ise kolonlara bakılmaz.
        private void CollectWallSpots(int side, int middle, int half, int columnGap, int endGap)
        {
            candidates.Clear();
            for (int t = middle - FrameSpacing / 2 + FrameStep; t < middle + FrameSpacing / 2; t += FrameStep)
            {
                if (t - half < endGap || t + half > length - endGap || InFrontOfOpening(side, t, half + Math.Max(0, columnGap))) continue;

                bool clear = true;
                if (columnGap >= 0)
                {
                    foreach (Frame f in frames)
                    {
                        if ((side == 0 ? f.Left : f.Right) && Math.Abs(t - f.T) < half + ColumnHalf + columnGap) clear = false;
                    }
                }

                if (clear) candidates.Add(t);
            }
        }

        private bool InFrontOfOpening(int side, int t, int reach)
        {
            foreach (Opening o in openings)
            {
                if (o.Wall == side && t + reach > o.Low && t - reach < o.High) return true;
            }

            return false;
        }

        private bool HitsBeam(int t, int half)
        {
            foreach (Frame f in frames)
            {
                if (Math.Abs(t - f.T) < half + ColumnHalf) return true;
            }

            return false;
        }
    }
}
