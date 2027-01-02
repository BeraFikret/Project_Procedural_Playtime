using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Koridorun ikinci katı (DESIGN.md bölüm 22): zemindeki su, ray, havalandırma, tutamak, projektör, fan, döner alarm ve
    /// eşya kümeleri (KitClutterPlanner). Birinci kitin kararlarını yalnızca okur, kendi hash
    /// kanallarını kullanır. Seçimler tamsayıdır; suyun kenar çizgisi yalnızca görünümdür. Thread-safe değildir.
    /// </summary>
    internal sealed class KitDecorPlanner
    {
        private const int M = KitPlanner.M;
        private const int Bay = KitPlanner.FrameSpacing;

        private const int RimPoints = 28, BaysPerCluster = 3;
        private const double RimStep = 0.06, WallGap = 0.03, ColumnGap = 0.05, MinRim = 0.12;

        private readonly KitPlanner plan;
        private readonly List<KitWater> waters = new List<KitWater>(16);
        private readonly KitClutterPlanner clutter;
        private KitDecorRule rule = KitDecorRule.None;

        public KitDecorPlanner(KitPlanner plan)
        {
            this.plan = plan;
            clutter = new KitClutterPlanner(plan) { Breaches = Breaches = new KitBreachPlanner(plan) };
        }

        /// <summary>Tavan ve duvar kopukları.</summary>
        public KitBreachPlanner Breaches { get; }

        public KitWater[] Waters => waters.Count == 0 ? Array.Empty<KitWater>() : waters.ToArray();

        /// <summary>Lamba durumlarından sonra eklenecek ışıklar (alarm, projektör, fan).</summary>
        public List<KitLamp> Lamps { get; } = new List<KitLamp>(8);

        /// <summary>Raylı koridorun lambaları sensörlü mü?</summary>
        public bool HasSensor { get; private set; }

        public void Clear()
        {
            HasSensor = false;
            ductSide = -1;
            waters.Clear();
            Lamps.Clear();
            Breaches.Clear();
        }

        /// <param name="wearShare">Parçanın yıpranmasının alanınkine oranı (yüzde, 50-150).</param>
        public void AddCorridor(ulong cellId, in KitCellContext context, KitDecorRule rule, int start, int wearShare)
        {
            this.rule = rule;
            AddWater(plan.History.HashOf(cellId, HashChannel.KitWater), start, wearShare);

            // Parça boyunca süren kararlar parçanın, ötekiler hücrenin hash'inden.
            ulong piece = plan.History.HashOf(context.PieceId, HashChannel.KitFixtures), cell = plan.History.HashOf(cellId, HashChannel.KitFixtures);
            AddTrack(piece, context.IsTrackway, out int trackSide, out int trackLow, out int trackHigh);
            HasSensor = trackSide >= 0 && SiteRandom.Pick(plan.History.HashOf(context.PieceId, HashChannel.KitSensor), 0, 100) < rule.SensorPercent;
            AddDuct(piece, cell, context.Piece.Wear);
            for (int side = 0; side < 2; side++)
            {
                if (SiteRandom.Pick(cell, 1 + side, 100) < rule.HandrailPercent) AddHandrail(side);
            }

            clutter.Begin(plan.History.HashOf(cellId, HashChannel.KitClutter), trackSide, trackLow, trackHigh);
            clutter.PosePercent = KitRoomPlanner.PosePercent(context.Piece.Wear);
            if (plan.CollapseAt >= 0) clutter.Reserve(plan.CollapseAt - KitPlanner.CollapseHalf, plan.CollapseAt + KitPlanner.CollapseHalf);
            ulong lights = SiteRandom.Draw(plan.History.HashOf(cellId, HashChannel.KitDecorLamps), 90000);
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                if (IsRolled(lights, 4 * bay, rule.ProjectorMeters)) AddProjector(SiteRandom.Draw(lights, 4 * bay + 1), t);
                if (IsRolled(lights, 4 * bay + 2, rule.FanMeters)) AddFan(SiteRandom.Draw(lights, 4 * bay + 3), t);
            }

            Breaches.Begin();
            if (plan.CollapseAt >= 0) AddCollapse(plan.History.HashOf(cellId, HashChannel.KitBreach), context.Piece.Wear);
            ulong clusters = plan.History.HashOf(cellId, HashChannel.KitClutter);
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                if (SiteRandom.Pick(clusters, 100 + bay, 10000) < rule.ClusterPercent * wearShare * (clutter.HasSource(t) ? 2 : 1)) clutter.AddCluster(t, bay, rule);
            }
        }

        // Koridoru tavana kadar kapatan yığın: üstünde oyuk, çevresinde serpinti, arada bir yarı gömülü yatak. Çarpışması
        // ortada tavana kadar tam kapalı, iki yana basamaklıdır.
        private void AddCollapse(ulong hash, int wear)
        {
            int at = plan.CollapseAt, width = plan.Width, turn = plan.TurnsAlong(SiteRandom.Pick(hash, 0, 2) == 0) + 1;
            KitPart part = plan.Height >= 4 * M ? KitPart.Cokme_5x4 : width >= 4 * M ? KitPart.Cokme_4x3 : KitPart.Cokme_3x3;
            plan.Add(new KitPlacement(part, plan.At(KitPlanner.Meters(at), KitPlanner.Meters(width) * 0.5, 0), turn));
            AddPile(at, 1.8, KitPlanner.Meters(plan.Height));
            AddPile(at, 2.4, 1.3);
            AddPile(at, 2.7, 0.6);
            Breaches.AddCeilingAt(at, width / 2);
            for (int side = -1; side <= 1; side += 2)
            {
                // Yığının kenarından başlar; baypas kapısının önüne taşmayacak kadar içeri çekilir.
                double s = KitPlanner.Meters(width) * (30 + SiteRandom.Pick(hash, 2 + side, 41)) / 100.0;
                int scatterTurn = SiteRandom.Pick(hash, 6 + side, 4), t = at + side * 3 * M;
                while (Math.Abs(t - at) > M && HitsDoorFront(t, M * 9 / 10)) t -= side * M / 10;
                plan.Add(new KitPlacement(KitPart.Moloz_Serpinti, plan.At(KitPlanner.Meters(t), s, 0), scatterTurn));
            }

            if (SiteRandom.Pick(hash, 10, 100) >= BuriedBedPercent) return;

            int toward = SiteRandom.Pick(hash, 11, 2) == 0 ? 1 : -1, beside = SiteRandom.Pick(hash, 12, 2);
            double off = beside == 0 ? 0.62 : KitPlanner.Meters(width) - 0.62;
            plan.Add(new KitPlacement(KitPart.Hasta_Yatagi, plan.At(KitPlanner.Meters(at) + toward * 2.45, off, 0.14), plan.TurnsAlong(toward > 0), slope: -0.16, yaw: 9f));
            AddPile(at + toward * 245 * M / 100, 0.9, 0.9, off - 0.45, off + 0.45);
        }

        private const int BuriedBedPercent = 35;

        private bool HitsDoorFront(int t, int half)
        {
            foreach (KitPlanner.Opening o in plan.Openings) if (o.Wall < 2 && o.High > t - half && o.Low < t + half) return true;
            return false;
        }

        private void AddPile(int at, double half, double height, double s0 = 0.0, double s1 = -1.0)
        {
            double t = KitPlanner.Meters(at);
            plan.AddBox(plan.At(t - half, s0, 0), plan.At(t + half, s1 < 0.0 ? KitPlanner.Meters(plan.Width) : s1, height));
        }

        // meters'te bir: 4 m'lik bölme başına şans.
        private static bool IsRolled(ulong hash, int draw, int meters) => meters > 0 && SiteRandom.Pick(hash, draw, meters * M) < Bay;

        private const int TrackHalf = M * 3 / 4, BufferLength = M * 7 / 10, BufferBack = M * 14 / 100, MinTrack = 6 * M;
        private const double TrackSink = 0.08;

        // Tek hat, bir yana kaymış; parçanın hücreleri arasında kesilmez, kapalı uçta tampon.
        private void AddTrack(ulong piece, bool isTrackway, out int side, out int low, out int high)
        {
            side = -1;
            low = high = 0;
            if (!isTrackway || plan.Width < 48 * M / 10 || plan.FloorHoles.Count > 0 || SiteRandom.Pick(piece, 10, 100) >= rule.TrackPercent) return;

            int wanted = SiteRandom.Pick(piece, 11, 2);
            int center = wanted == 0 ? plan.Width * 32 / 100 : plan.Width * 68 / 100;
            bool openStart = IsOpenEnd(2), openEnd = IsOpenEnd(3);
            int from = openStart ? 0 : FindBuffer(true, center), to = openEnd ? plan.Length : FindBuffer(false, center);
            if (from < 0 || to < 0 || to - from < MinTrack) return;

            side = wanted;
            low = center - TrackHalf;
            high = center + TrackHalf;
            int count = Math.Max(1, (to - from + M / 2) / M);
            double piecesLength = KitPlanner.Meters(to - from) / count, s = KitPlanner.Meters(center);
            for (int i = 0; i < count; i++)
            {
                plan.Add(new KitPlacement(KitPart.Ray_Duz, plan.At(KitPlanner.Meters(from) + (i + 0.5) * piecesLength, s, -TrackSink), plan.TurnsAlong(true), piecesLength));
            }

            if (!openStart) AddBuffer(from, center, false);
            if (!openEnd) AddBuffer(to, center, true);
        }

        private bool IsOpenEnd(int wall)
        {
            foreach (KitPlanner.Opening o in plan.Openings) if (o.Wall == wall && o.Low <= 0 && o.High >= plan.Width) return true;
            return false;
        }

        // Tamponun yeri: uca en yakın, hiçbir kapının önüne (1.5 m) gelmeyen t; yoksa -1.
        private int FindBuffer(bool atStart, int center)
        {
            for (int step = 0; step * M / 2 < plan.Length / 2; step++)
            {
                int t = atStart ? M / 10 + BufferLength + step * M / 2 : plan.Length - M / 10 - BufferLength - step * M / 2;
                int t0 = atStart ? t - BufferLength : t - BufferBack, t1 = atStart ? t + BufferBack : t + BufferLength;
                if (clutter.IsFreeOfOpenings(t0, t1, center - TrackHalf, center + TrackHalf)) return t;
            }

            return -1;
        }

        private void AddBuffer(int t, int center, bool forward)
        {
            plan.Add(new KitPlacement(KitPart.Ray_Tampon, plan.At(KitPlanner.Meters(t), KitPlanner.Meters(center), 0), plan.TurnsAlong(forward)));
            int near = forward ? t - BufferBack : t + BufferBack, far = forward ? t + BufferLength : t - BufferLength;
            plan.AddBox(plan.At(KitPlanner.Meters(near), KitPlanner.Meters(center) - 0.675, 0), plan.At(KitPlanner.Meters(far), KitPlanner.Meters(center) + 0.675, 1.0));
        }

        private const int DuctMinHeight = 4 * M, DuctBreakWear = 40, DuctBelow = 83 * M / 100;
        private const int DuctLow = 61 * M / 100, DuctHigh = 129 * M / 100;
        private const double DuctCenter = 0.95, DuctDrop = 0.32;

        // Havalandırma kanalı: kirişlerin altında, yan duvardan 0.95 m; yıpranmışsa yarıda kopuk.
        private void AddDuct(ulong piece, ulong cell, int wear)
        {
            if (plan.IsBunker || plan.Height < DuctMinHeight || plan.HasCeilingHole || plan.CollapseAt >= 0 || SiteRandom.Pick(piece, 20, 100) >= rule.DuctPercent) return;

            int side = SiteRandom.Pick(piece, 21, 2);
            if (!DuctFits(side)) side = 1 - side;
            if (!DuctFits(side)) return;

            ductSide = side;
            double length = KitPlanner.Meters(plan.Length), from = 0.0, to = length;
            bool isBroken = wear >= DuctBreakWear, keepsStart = SiteRandom.Pick(cell, 22, 2) == 0;
            if (isBroken)
            {
                double cut = Math.Round(length * (35 + SiteRandom.Pick(cell, 23, 31)) / 100.0);
                if (keepsStart) to = Math.Max(1.0, cut);
                else from = Math.Min(length - 1.0, cut);
            }

            double y = KitPlanner.Meters(plan.Height) - DuctDrop;
            int count = Math.Max(1, (int)Math.Round(to - from)), turns = plan.TurnsAlong(true);
            double size = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                plan.Add(new KitPlacement(KitPart.Kanal_Duz, plan.AtWall(side, from + (i + 0.5) * size, DuctCenter, y), turns, size));
            }

            foreach (KitPlanner.Frame f in plan.Frames)
            {
                double t = KitPlanner.Meters(f.T);
                if (t > from + 0.05 && t < to - 0.05) plan.Add(new KitPlacement(KitPart.Kanal_Flans, plan.AtWall(side, t, DuctCenter, y), turns));
            }

            if (isBroken) plan.Add(new KitPlacement(KitPart.Kanal_Agiz, plan.AtWall(side, keepsStart ? to : from, DuctCenter, y), plan.TurnsAlong(keepsStart)));
        }

        // Kanalın yanı (-1: yok); fan o duvara gelmez.
        private int ductSide = -1;

        private bool DuctFits(int side)
        {
            int bottom = plan.Height - DuctBelow, low = side == 0 ? DuctLow : plan.Width - DuctHigh, high = side == 0 ? DuctHigh : plan.Width - DuctLow;
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                bool isOpenEnd = o.Wall >= 2 && o.Low <= 0 && o.High >= plan.Width;
                if (!isOpenEnd && o.Top > bottom && (o.Wall == side || o.Wall >= 2 && o.High > low && o.Low < high)) return false;
            }

            // Sarkan kablo kanalın içinden geçmesin.
            foreach ((int _, int cableSide) in plan.Cables) if (cableSide == side) return false;
            return true;
        }

        private const double HandrailEnd = 0.146, HandrailMargin = 0.06;

        // İki kolon arasındaki duvarda; açıklık ya da alçak ızgara olan bölme boş kalır.
        private void AddHandrail(int side)
        {
            int turns = plan.WallTurns(side);
            Vec3 x = KitPlacement.AxisX(turns);
            bool forward = (plan.AlongX ? x.X : x.Z) > 0;
            List<KitPlanner.Frame> frames = plan.Frames;
            for (int i = 1; i < frames.Count; i++)
            {
                KitPlanner.Frame a = frames[i - 1], b = frames[i];
                if (b.T - a.T != Bay || !(side == 0 ? a.Left && b.Left : a.Right && b.Right) || !IsPlainWall(side, a.T, b.T)) continue;

                double from = KitPlanner.Meters(a.T) + KitPlanner.ColumnWidth * 0.5 + HandrailMargin + HandrailEnd;
                double to = KitPlanner.Meters(b.T) - KitPlanner.ColumnWidth * 0.5 - HandrailMargin - HandrailEnd;
                const int Count = 3;
                double size = (to - from) / Count;
                for (int k = 0; k < Count; k++)
                {
                    Vec3 at = plan.AtWall(side, from + (k + 0.5) * size, 0, 0);
                    plan.Add(new KitPlacement(KitPart.Tutamak_Duz, at, turns, size));
                    plan.Add(new KitPlacement(KitPart.Tutamak_Ayak, at, turns));
                }

                // Uç parçası +X'e uzanır; öbür uçtaki aynasıdır.
                plan.Add(new KitPlacement(KitPart.Tutamak_Uc, plan.AtWall(side, to, 0, 0), turns, forward ? 1.0 : -1.0));
                plan.Add(new KitPlacement(KitPart.Tutamak_Uc, plan.AtWall(side, from, 0, 0), turns, forward ? -1.0 : 1.0));
            }
        }

        private bool IsPlainWall(int side, int from, int to)
        {
            if (plan.InCollapse((from + to) / 2, (to - from) / 2)) return false;
            foreach (KitPlanner.Opening o in plan.Openings) if (o.Wall == side && o.High > from && o.Low < to) return false;
            foreach (KitPlacement p in plan.Placements)
            {
                if (p.Part != KitPart.Izgara || p.Turns != (plan.WallTurns(side) & 3)) continue;
                plan.Local(p.Position, out double t, out double _, out double y);
                if (y < 1.5 && t > KitPlanner.Meters(from) && t < KitPlanner.Meters(to)) return false;
            }

            return true;
        }

        private void AddProjector(ulong hash, int middle)
        {
            if (!clutter.TryAddProjector(hash, middle, out KitPlacement placed, out bool _)) return;

            placed.GetBasis(out Vec3 _, out Vec3 _, out Vec3 front);
            Vec3 facing = front * -1.0;
            Lamps.Add(new KitLamp(placed.ToWorld(0, ProjectorHeight, ProjectorFront), KitPlacement.AxisX(placed.Turns), facing, KitLampState.Lit, -1, KitLampKind.Projector));
        }

        private const double ProjectorHeight = 0.3, ProjectorFront = -0.26;
        private const int FanHeight = 26 * M / 10, FanHalf = 45 * M / 100, FanMinHeight = 35 * M / 10, FanServiceGap = M / 4;

        // Uç duvara yakın fanın ışığı karşı duvar yerine uçta patlardı.
        private const int FanToEnd = 3 * M;

        private void AddFan(ulong hash, int middle)
        {
            if (plan.IsBunker || plan.Height < FanMinHeight || plan.InCollapse(middle, FanHalf + M)) return;

            int first = SiteRandom.Pick(hash, 0, 2);
            for (int i = 0; i < 2; i++)
            {
                int side = (first + i) & 1, half = FanHalf + M / 10;
                if (side == ductSide || middle < FanToEnd || middle > plan.Length - FanToEnd || !FanFits(side, middle, half)) continue;

                int turns = plan.WallTurns(side);
                Vec3 at = plan.AtWall(side, KitPlanner.Meters(middle), 0, KitPlanner.Meters(FanHeight));
                plan.Add(new KitPlacement(KitPart.Fan_Govde, at, turns));
                plan.Add(new KitPlacement(KitPart.Fan_Pervane, at, turns));
                Lamps.Add(new KitLamp(at, KitPlacement.AxisX(turns), KitPlacement.AxisZ(turns) * -1.0, KitLampState.Lit, -1, KitLampKind.Fan));
                return;
            }
        }

        private bool FanFits(int side, int t, int half)
        {
            foreach (KitPlanner.Opening o in plan.Openings) if (o.Wall == side && o.High > t - half && o.Low < t + half && o.Top > FanHeight - half) return false;
            foreach (KitPlanner.Frame f in plan.Frames) if ((side == 0 ? f.Left : f.Right) && Math.Abs(f.T - t) < half + M / 4) return false;
            foreach ((int at, int cableSide) in plan.Cables) if (cableSide == side && Math.Abs(at - t) < half + M) return false;
            foreach (KitPlacement p in plan.Placements)
            {
                bool isService = p.Part == KitPart.Kablo_Tava || p.Part == KitPart.Boru_Duz;
                if (p.Part != KitPart.Izgara && p.Part != KitPart.Boru_Vana && !isService || p.Turns != (plan.WallTurns(side) & 3)) continue;
                plan.Local(p.Position, out double pt, out double _, out double y);

                // Alçak tavanda tava ya da boru fanın önünden geçerdi.
                if (isService && y > KitPlanner.Meters(FanHeight + FanHalf + FanServiceGap)) continue;
                if (y > 1.5 && Math.Abs(pt - KitPlanner.Meters(t)) < KitPlanner.Meters(half) + 0.4) return false;
            }

            return true;
        }

        private const double BigDoor = 4.0, LowCeiling = 4.05;

        // Duvardaki alarm (metre): kapı üstünden yukarı, tavana kalan boşluk, kapının yanına uzaklık, kapı yanında en çok yükseklik.
        private const double AlarmAboveDoor = 0.25, AlarmBelowCeiling = 0.12, AlarmBeside = 0.35, AlarmBesideTop = 2.85;
        private const double AlarmRadius = 0.1, AlarmDepth = 0.21;

        /// <summary>Alarm kafasının (ışığın) gövdenin üstünden uzaklığı.</summary>
        public const double AlarmHead = 0.1;

        // Kapının önündeki yerler: kapıdan uzaklık, yana kayma (metre); ilk sığan seçilir.
        private static readonly double[] AlarmAhead = { 0.9, 0.7, 1.15, 1.4, 1.7 }, AlarmAside = { 0.0, 0.5, -0.5, 0.9, -0.9 };

        /// <summary>
        /// Döner alarm: merdiven hücresinin kapılarında, merdivenden ya da ayaktan girilen kapıda ve büyük (ayağa açılan)
        /// kapılarda. Kapının önünde tavana takılır (eksen dikey); tavan yüksekse duvara yatay: kapının üstüne, sığmazsa yanına.
        /// Duvardakinin tabanı duvar yüzündedir, ekseni duvarın normalidir.
        /// </summary>
        public void AddAlarms(StructureCell cell, in KitCellContext context)
        {
            if (context.Coverage != KitCoverage.Stairs && context.Coverage != KitCoverage.Corridor) return;

            foreach (CellPortal portal in cell.Portals)
            {
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                if (portal.Kind == EdgeState.Open && !portal.IsExtraOpening()) continue;
                if (portal.IsExtraOpening() && room.ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;
                if (portal.IsExtraOpening() && CorridorTurn.IsFullHeight(room, room.ExtraOpenings[portal.Socket.OpeningIndex])) continue;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out double width, out double height);
                if (Math.Abs(forward.X) > 0.01 && Math.Abs(forward.Z) > 0.01) continue;
                if (height < 2.0 || context.Coverage != KitCoverage.Stairs && portal.DoorId != context.StairDoor && width < BigDoor) continue;

                var side = new Vec3(forward.Z, 0, -forward.X);
                Vec3 wall = origin - forward * room.WallMeters;
                double ceiling = room.FloorYMeters + room.HeightMeters - origin.Y;
                int turns = KitPlacement.TurnsFacing(forward.X, forward.Z);
                if (TryPlaceCeilingAlarm(cell, room, wall, forward, side, ceiling, out Vec3 at)) AddAlarm(at, turns, side, KitMount.Upright, new Vec3(0, 1, 0));
                else if (TryPlaceWallAlarm(cell, room, wall, forward, side, width, height, ceiling, out at)) AddAlarm(at, turns, side, KitMount.Back, forward);
            }
        }

        private bool TryPlaceCeilingAlarm(StructureCell cell, in PrismRoom room, Vec3 wall, Vec3 forward, Vec3 side, double ceiling, out Vec3 at)
        {
            at = default;
            if (ceiling > LowCeiling || plan.HasCeilingHole) return false;

            foreach (double ahead in AlarmAhead)
            {
                foreach (double aside in AlarmAside)
                {
                    at = wall - forward * ahead + side * aside + new Vec3(0, ceiling, 0);
                    var box = new Aabb(at - new Vec3(AlarmRadius, AlarmDepth, AlarmRadius), at + new Vec3(AlarmRadius, 0, AlarmRadius));
                    if (AlarmFits(cell, room, box, false)) return true;
                }
            }

            return false;
        }

        // Kapının ortasının üstü, olmazsa iki yanı; hepsi duvar yüzünde.
        private bool TryPlaceWallAlarm(StructureCell cell, in PrismRoom room, Vec3 wall, Vec3 forward, Vec3 side, double width, double height, double ceiling, out Vec3 at)
        {
            double highest = ceiling - AlarmBelowCeiling - AlarmRadius;
            at = wall + new Vec3(0, height + AlarmAboveDoor, 0);
            if (height + AlarmAboveDoor <= highest && WallAlarmFits(cell, room, at, forward, side)) return true;

            for (int i = 0; i < 2; i++)
            {
                at = wall + side * ((i == 0 ? 1.0 : -1.0) * (width * 0.5 + AlarmBeside)) + new Vec3(0, Math.Min(AlarmBesideTop, highest), 0);
                if (WallAlarmFits(cell, room, at, forward, side)) return true;
            }

            return false;
        }

        private bool WallAlarmFits(StructureCell cell, in PrismRoom room, Vec3 at, Vec3 forward, Vec3 side)
        {
            const double Skin = 0.001; // Kutu duvarın yüzüne değmesin (yuvarlama payı).
            Vec3 reach = side * AlarmRadius + new Vec3(0, AlarmRadius, 0), a = at - reach - forward * Skin, b = at + reach - forward * AlarmDepth;
            var box = Aabb.Union(new Aabb(a, a), new Aabb(b, b));
            foreach (CellPortal portal in cell.Portals)
            {
                if (portal.IsExtraOpening() && cell.Rooms[portal.RoomIndex].ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 f, out _, out double width, out double height);
                Vec3 half = new Vec3(f.Z, 0, -f.X) * (width * 0.5), p = origin - half, q = origin + half + new Vec3(0, height, 0) - f * (cell.Rooms[portal.RoomIndex].WallMeters + 0.1);
                if (Overlaps(box, Aabb.Union(new Aabb(p, p), new Aabb(q, q)))) return false;
            }

            return AlarmFits(cell, room, box, true);
        }

        // outward: takıldığı yüzeyin içine bakan yön (modelin +Y'si).
        private void AddAlarm(Vec3 at, int turns, Vec3 side, KitMount mount, Vec3 outward)
        {
            plan.Add(new KitPlacement(KitPart.Alarm_Govde, at, turns, mount: mount));
            plan.Add(new KitPlacement(KitPart.Alarm_Kafa, at, turns, mount: mount));
            Lamps.Add(new KitLamp(at - outward * AlarmHead, side, KitPlacement.AxisX(turns), KitLampState.Lit, -1, KitLampKind.Alarm));
        }

        private bool AlarmFits(StructureCell cell, in PrismRoom room, in Aabb box, bool isOnWall)
        {
            double hx = StructureUnits.ToMeters(room.HalfWidth), hz = StructureUnits.ToMeters(room.HalfDepth);
            if (box.Min.X < room.CenterXMeters - hx || box.Max.X > room.CenterXMeters + hx || box.Min.Z < room.CenterZMeters - hz || box.Max.Z > room.CenterZMeters + hz) return false;
            foreach (Aabb column in plan.Boxes) if (Overlaps(box, column)) return false;
            foreach (ConvexSolid solid in cell.Solids) if (Overlaps(box, solid.Bounds)) return false;
            foreach (KitPlacement p in plan.Placements)
            {
                if ((TryGetOverhead(p.Part, out Aabb local) || isOnWall && TryGetOnWall(p.Part, out local)) && Overlaps(box, p.BoundsOf(local))) return false;
            }

            return true;
        }

        private static bool Overlaps(in Aabb a, in Aabb b) =>
            a.Max.X > b.Min.X && a.Min.X < b.Max.X && a.Max.Y > b.Min.Y && a.Min.Y < b.Max.Y && a.Max.Z > b.Min.Z && a.Min.Z < b.Max.Z;

        // Duvardaki alarmın önüne gelebilecek öbür parçalar (modelin ölçüsü, küçük payla).
        private static bool TryGetOnWall(KitPart part, out Aabb box)
        {
            switch (part)
            {
                case KitPart.Kiris_Uc:
                case KitPart.Kiris_Orta:
                case KitPart.Kiris_Orta_Kirik:
                    box = new Aabb(new Vec3(0, -0.35, -0.2), new Vec3(1, 0, 0.2));
                    return true;
                case KitPart.Kablo_Tava_Ayak:
                case KitPart.Kablo_Demet:
                case KitPart.Boru_Dirsek:
                case KitPart.Boru_Kelepce:
                case KitPart.Boru_Vana:
                    box = new Aabb(new Vec3(-0.25, -0.25, -0.36), new Vec3(0.25, 0.11, 0));
                    return true;
                case KitPart.Izgara:
                case KitPart.Lamba_Floresan_Bozuk:
                    box = new Aabb(new Vec3(-0.62, -0.28, -0.16), new Vec3(0.62, 0.22, 0));
                    return true;
                case KitPart.Duvar_Krater:
                case KitPart.Fan_Govde:
                    box = new Aabb(new Vec3(-0.62, -0.47, -0.22), new Vec3(0.62, 0.47, 0.2));
                    return true;
                default:
                    box = default;
                    return false;
            }
        }

        // Tavandaki parçaların yaklaşık kutusu (modelin ekseninde, küçük payla).
        private static bool TryGetOverhead(KitPart part, out Aabb box)
        {
            double x, z, below, above;
            switch (part)
            {
                case KitPart.Lamba_Floresan:
                    (x, z, below, above) = (0.7, 0.2, 0.2, 0.2); // Tavana yatırılır: kutu iki eksende de payladır.
                    break;
                case KitPart.Lamba_Tavan_Bozuk:
                    (x, z, below, above) = (0.7, 0.55, 0.2, 0.2);
                    break;
                case KitPart.Ampul_Ciplak:
                    (x, z, below, above) = (0.15, 0.15, 0.7, 0);
                    break;
                case KitPart.Kanal_Duz:
                case KitPart.Kanal_Flans:
                case KitPart.Kanal_Agiz:
                    (x, z, below, above) = (0.6, 0.4, 0.35, 0.35);
                    break;
                case KitPart.Tavan_Krater_A:
                case KitPart.Tavan_Krater_B:
                    (x, z, below, above) = (0.82, 0.62, 0.47, 0.2);
                    break;
                case KitPart.Kablo_Tava:
                case KitPart.Boru_Duz:
                    (x, z, below, above) = (0.5, 0.25, 0.2, 0.2);
                    break;
                case KitPart.Kablo_Sarkan_A:
                case KitPart.Kablo_Sarkan_B:
                case KitPart.Kablo_Sarkan_C:
                    (x, z, below, above) = (1.05, 0.3, 1.3, 0);
                    break;
                default:
                    box = default;
                    return false;
            }

            box = new Aabb(new Vec3(-x, -below, -z), new Vec3(x, above, z));
            return true;
        }

        private void AddWater(ulong hash, int start, int wearShare)
        {
            if (rule.PuddlePercent <= 0) return;

            // Kümeler: her üç bölmeden biri ıslak (iki kat), ikisi kuru (yarım); ortalama değişmez.
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                int cluster = SiteRandom.Pick(hash, 100 + bay / BaysPerCluster, 3) == 0 ? 200 : 50;
                int draw = 1000 + 16 * bay;
                if (SiteRandom.Pick(hash, draw, 1000000) >= rule.PuddlePercent * wearShare * cluster) continue;

                int at = Math.Max(M, Math.Min(plan.Length - M, t + SiteRandom.Pick(hash, draw + 1, 2 * M) - M));
                int s = M / 2 + SiteRandom.Pick(hash, draw + 2, Math.Max(1, plan.Width - M));
                AddPuddle(SiteRandom.Draw(hash, draw + 3), KitPlanner.Meters(at), KitPlanner.Meters(s));
            }

            for (int i = 0; i < waters.Count; i++) if (TryFindDrip(waters[i], out Vec3 drip)) waters[i] = waters[i].WithDrip(drip);
        }

        // Değen birikintiler tek şekle birleşir; birleşen şekil başkasına da değebilir.
        private void AddMerged(KitWater water)
        {
            for (int i = waters.Count - 1; i >= 0; i--)
            {
                if (!water.Touches(waters[i])) continue;

                water = waters[i].Merge(water);
                waters.RemoveAt(i);
                i = waters.Count;
            }

            waters.Add(water);
        }

        // Suyun üstünden geçen boru ya da sarkan kablo: altındaki en içerideki nokta.
        private bool TryFindDrip(KitWater water, out Vec3 drip)
        {
            const double Inside = 0.75, Step = 0.25;
            drip = default;
            double best = Inside, y = water.Center.Y;
            foreach (KitPlacement p in plan.Placements)
            {
                bool isPipe = p.Part == KitPart.Boru_Duz, isCable = p.Part >= KitPart.Kablo_Sarkan_A && p.Part <= KitPart.Kablo_Sarkan_C;
                if (!isPipe && !isCable) continue;

                for (double x = isPipe ? -0.5 : 0.0; x <= 0.5; x += isPipe ? Step : 1.0)
                {
                    Vec3 at = p.ToWorld(x, 0, isCable ? -0.12 : 0);
                    double ratio = water.Ratio(at.X, at.Z);
                    if (ratio >= best) continue;
                    best = ratio;
                    drip = new Vec3(at.X, y, at.Z);
                }
            }

            return best < Inside;
        }

        private void AddPuddle(ulong hash, double t, double s)
        {
            double along = 0.7 + 1.3 * Unit(hash, 0), across = 0.5 + 0.28 * KitPlanner.Meters(plan.Width) * Unit(hash, 1);
            across = Math.Min(across, 2.2);
            if (IsBlocked(t, s)) return;

            double p1 = Tau * Unit(hash, 2), p2 = Tau * Unit(hash, 3), p3 = Tau * Unit(hash, 4);
            var rim = new Vec3[RimPoints];
            for (int i = 0; i < RimPoints; i++)
            {
                double a = Tau * i / RimPoints;
                double wave = 1.0 + 0.2 * Math.Sin(2 * a + p1) + 0.14 * Math.Sin(3 * a + p2) + 0.1 * Math.Sin(5 * a + p3);
                double dt = Math.Cos(a) * along, ds = Math.Sin(a) * across, length = Math.Sqrt(dt * dt + ds * ds), wanted = length * wave, reach = 0.0;
                dt /= length;
                ds /= length;
                while (reach < wanted && !IsBlocked(t + dt * (reach + RimStep), s + ds * (reach + RimStep))) reach += RimStep;
                if (reach < MinRim) return; // Duvar dibinde ince şerit kalmasın.

                reach = Math.Min(reach, wanted);
                rim[i] = plan.At(t + dt * reach, s + ds * reach, 0);
            }

            AddMerged(new KitWater(new[] { new KitWater.Blob(plan.At(t, s, 0), rim) }));
        }

        private bool IsBlocked(double t, double s)
        {
            double width = KitPlanner.Meters(plan.Width), gap = WallGap + KitPlanner.Meters(plan.Inset);
            if (plan.CollapseAt >= 0 && Math.Abs(t - KitPlanner.Meters(plan.CollapseAt)) < 2.9) return true;
            if (t < WallGap || t > KitPlanner.Meters(plan.Length) - WallGap || s < gap || s > width - gap) return true;

            foreach ((int low, int high) in plan.FloorHoles) if (t > KitPlanner.Meters(low) - 0.3 && t < KitPlanner.Meters(high) + 0.3) return true;
            foreach (KitPlanner.Frame f in plan.Frames)
            {
                if (Math.Abs(t - KitPlanner.Meters(f.T)) > KitPlanner.ColumnWidth * 0.5 + ColumnGap) continue;
                if (f.Left && s < KitPlanner.ColumnDepth + ColumnGap || f.Right && s > width - KitPlanner.ColumnDepth - ColumnGap) return true;
            }

            return false;
        }

        private const double Tau = Math.PI * 2.0;

        private static double Unit(ulong hash, int draw) => WorldHash.ToUnitDouble(SiteRandom.Draw(hash, draw));
    }
}
