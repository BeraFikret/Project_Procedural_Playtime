using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Koridorun ikinci katı (DESIGN.md bölüm 22): zemindeki su, ray, havalandırma, tutamak, projektör, fan, acil lamba ve
    /// eşya kümeleri (KitClutterPlanner). Birinci kitin kararlarını yalnızca okur, kendi hash
    /// kanallarını kullanır. Seçimler tamsayıdır; suyun kenar çizgisi yalnızca görünümdür. Thread-safe değildir.
    /// </summary>
    internal sealed class KitDecorPlanner
    {
        private const int M = KitPlanner.M;
        private const int Bay = KitPlanner.FrameSpacing;

        private const int RimPoints = 28, BaysPerCluster = 3;
        private const double RimStep = 0.06, WallGap = 0.03, ColumnGap = 0.05, MinRim = 0.12;
        private const int FilmMinLength = 8 * M;

        private readonly KitPlanner plan;
        private readonly List<KitWater> waters = new List<KitWater>(16);
        private readonly KitClutterPlanner clutter;
        private KitDecorRule rule = KitDecorRule.None;

        public KitDecorPlanner(KitPlanner plan)
        {
            this.plan = plan;
            clutter = new KitClutterPlanner(plan);
        }

        public KitWater[] Waters => waters.Count == 0 ? Array.Empty<KitWater>() : waters.ToArray();

        /// <summary>Lamba durumlarından sonra eklenecek ışıklar (acil lamba, projektör, fan).</summary>
        public List<KitLamp> Lamps { get; } = new List<KitLamp>(8);

        public void Clear()
        {
            waters.Clear();
            Lamps.Clear();
        }

        /// <param name="wearShare">Parçanın yıpranmasının alanınkine oranı (yüzde, 50-150).</param>
        public void AddCorridor(ulong cellId, in KitCellContext context, KitDecorRule rule, int start, int wearShare)
        {
            this.rule = rule;
            AddWater(plan.History.HashOf(cellId, HashChannel.KitWater), start, wearShare);

            // Parça boyunca süren kararlar parçanın, ötekiler hücrenin hash'inden.
            ulong piece = plan.History.HashOf(context.PieceId, HashChannel.KitFixtures), cell = plan.History.HashOf(cellId, HashChannel.KitFixtures);
            AddTrack(piece, context.IsTrackway, out int trackSide, out int trackLow, out int trackHigh);
            AddDuct(piece, cell, context.Piece.Wear);
            for (int side = 0; side < 2; side++)
            {
                if (SiteRandom.Pick(cell, 1 + side, 100) < rule.HandrailPercent) AddHandrail(side);
            }

            clutter.Begin(plan.History.HashOf(cellId, HashChannel.KitClutter), trackSide, trackLow, trackHigh);
            ulong lights = SiteRandom.Draw(plan.History.HashOf(cellId, HashChannel.KitDecorLamps), 90000);
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                if (IsRolled(lights, 4 * bay, rule.ProjectorMeters)) AddProjector(SiteRandom.Draw(lights, 4 * bay + 1), t);
                if (IsRolled(lights, 4 * bay + 2, rule.FanMeters)) AddFan(SiteRandom.Draw(lights, 4 * bay + 3), t);
            }

            ulong clusters = plan.History.HashOf(cellId, HashChannel.KitClutter);
            for (int t = start - Bay / 2, bay = 0; t - Bay / 2 < plan.Length; t += Bay, bay++)
            {
                if (SiteRandom.Pick(clusters, 100 + bay, 10000) < rule.ClusterPercent * wearShare * (clutter.HasSource(t) ? 2 : 1)) clutter.AddCluster(t, bay, rule);
            }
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
            if (plan.Height < DuctMinHeight || plan.HasCeilingHole || SiteRandom.Pick(piece, 20, 100) >= rule.DuctPercent) return;

            int side = SiteRandom.Pick(piece, 21, 2);
            if (!DuctFits(side)) side = 1 - side;
            if (!DuctFits(side)) return;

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

            Vec3 facing = KitPlacement.AxisZ(placed.Turns) * -1.0;
            Lamps.Add(new KitLamp(placed.ToWorld(0, ProjectorHeight, ProjectorFront), KitPlacement.AxisX(placed.Turns), facing, KitLampState.Lit, -1, KitLampKind.Projector));
        }

        private const double ProjectorHeight = 0.3, ProjectorFront = -0.26;
        private const int FanHeight = 26 * M / 10, FanHalf = 45 * M / 100, FanMinHeight = 35 * M / 10;

        private void AddFan(ulong hash, int middle)
        {
            if (plan.Height < FanMinHeight) return;

            int first = SiteRandom.Pick(hash, 0, 2);
            for (int i = 0; i < 2; i++)
            {
                int side = (first + i) & 1, half = FanHalf + M / 10;
                if (middle - half < 0 || middle + half > plan.Length || !FanFits(side, middle, half)) continue;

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
                if (p.Part != KitPart.Izgara && p.Part != KitPart.Boru_Vana || p.Turns != (plan.WallTurns(side) & 3)) continue;
                plan.Local(p.Position, out double pt, out double _, out double y);
                if (y > 1.5 && Math.Abs(pt - KitPlanner.Meters(t)) < KitPlanner.Meters(half) + 0.4) return false;
            }

            return true;
        }

        private const double EmergencyHeight = 2.5, EmergencyHalf = 0.13, BigDoor = 4.0;

        /// <summary>
        /// Acil lamba: merdiven hücresinin kapılarında, merdivenden ya da ayaktan girilen kapıda ve büyük (ayağa açılan)
        /// kapılarda; kapının yanında, içeride.
        /// </summary>
        public void AddEmergency(StructureCell cell, in KitCellContext context)
        {
            if (context.Coverage != KitCoverage.Stairs && context.Coverage != KitCoverage.Corridor) return;

            foreach (CellPortal portal in cell.Portals)
            {
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                if (portal.Kind == EdgeState.Open && !portal.IsExtraOpening()) continue;
                if (portal.IsExtraOpening() && room.ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out double width, out double height);
                if (Math.Abs(forward.X) > 0.01 && Math.Abs(forward.Z) > 0.01) continue;
                if (height < 2.0 || context.Coverage != KitCoverage.Stairs && portal.DoorId != context.StairDoor && width < BigDoor) continue;

                // Kapıdan yüksekse köşesine sokulur; değilse açıklığın dışında durur.
                double beyond = height <= EmergencyHeight - 0.09 ? 0.11 : EmergencyHalf + 0.25;
                var side = new Vec3(forward.Z, 0, -forward.X);
                Vec3 wall = origin - forward * room.WallMeters + new Vec3(0, EmergencyHeight, 0);
                for (int i = 0; i < 2; i++)
                {
                    Vec3 at = wall + side * ((i == 0 ? 1.0 : -1.0) * (width * 0.5 + beyond));
                    var placement = new KitPlacement(KitPart.Acil_Lamba, at, KitPlacement.TurnsFacing(forward.X, forward.Z));
                    if (!EmergencyFits(cell, room, placement)) continue;

                    plan.Add(placement);
                    Lamps.Add(new KitLamp(at - forward * 0.14, side, forward * -1.0, KitLampState.Lit, -1, KitLampKind.Emergency));
                    break;
                }
            }
        }

        private bool EmergencyFits(StructureCell cell, in PrismRoom room, in KitPlacement p)
        {
            Aabb box = p.BoundsOf(new Aabb(new Vec3(-0.13, -0.08, -0.12), new Vec3(0.13, 0.08, 0)));
            if (box.Max.Y > room.FloorYMeters + room.HeightMeters - 0.05) return false;

            double hx = StructureUnits.ToMeters(room.HalfWidth) + 0.01, hz = StructureUnits.ToMeters(room.HalfDepth) + 0.01;
            if (box.Min.X < room.CenterXMeters - hx || box.Max.X > room.CenterXMeters + hx || box.Min.Z < room.CenterZMeters - hz || box.Max.Z > room.CenterZMeters + hz) return false;
            foreach (Aabb column in plan.Boxes)
            {
                if (box.Max.X > column.Min.X && box.Min.X < column.Max.X && box.Max.Y > column.Min.Y && box.Min.Y < column.Max.Y && box.Max.Z > column.Min.Z && box.Min.Z < column.Max.Z) return false;
            }

            foreach (ConvexSolid solid in cell.Solids)
            {
                Aabb b = solid.Bounds;
                if (box.Max.X > b.Min.X && box.Min.X < b.Max.X && box.Max.Y > b.Min.Y && box.Min.Y < b.Max.Y && box.Max.Z > b.Min.Z && box.Min.Z < b.Max.Z) return false;
            }

            return true;
        }

        private void AddWater(ulong hash, int start, int wearShare)
        {
            if (plan.Length >= FilmMinLength && SiteRandom.Pick(hash, 0, 10000) < rule.FilmPercent * wearShare)
            {
                if (plan.FloorHoles.Count == 0) AddFilm();
                return;
            }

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

            waters.Add(KitWater.Puddle(plan.At(t, s, 0), rim));
        }

        private bool IsBlocked(double t, double s)
        {
            double width = KitPlanner.Meters(plan.Width);
            if (t < WallGap || t > KitPlanner.Meters(plan.Length) - WallGap || s < WallGap || s > width - WallGap) return true;

            foreach ((int low, int high) in plan.FloorHoles) if (t > KitPlanner.Meters(low) - 0.3 && t < KitPlanner.Meters(high) + 0.3) return true;
            foreach (KitPlanner.Frame f in plan.Frames)
            {
                if (Math.Abs(t - KitPlanner.Meters(f.T)) > KitPlanner.ColumnWidth * 0.5 + ColumnGap) continue;
                if (f.Left && s < KitPlanner.ColumnDepth + ColumnGap || f.Right && s > width - KitPlanner.ColumnDepth - ColumnGap) return true;
            }

            return false;
        }

        private void AddFilm()
        {
            double length = KitPlanner.Meters(plan.Length), width = KitPlanner.Meters(plan.Width);
            var sills = new List<Aabb>();
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                if (o.Wall >= 2) continue;
                sills.Add(Box(plan.AtWall(o.Wall, KitPlanner.Meters(o.Low), 0, 0), plan.AtWall(o.Wall, KitPlanner.Meters(o.High), 0, 0)));
            }

            sills.Add(Box(plan.At(0, 0, 0), plan.At(0, width, 0)));
            sills.Add(Box(plan.At(length, 0, 0), plan.At(length, width, 0)));
            waters.Add(KitWater.Film(Box(plan.At(0, 0, 0), plan.At(length, width, 0)), sills.ToArray()));
        }

        private const double Tau = Math.PI * 2.0;

        private static Aabb Box(Vec3 a, Vec3 b) => Aabb.Union(new Aabb(a, a), new Aabb(b, b));

        private static double Unit(ulong hash, int draw) => WorldHash.ToUnitDouble(SiteRandom.Draw(hash, draw));
    }
}
