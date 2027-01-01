using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Gri odanın takımı (DESIGN.md bölüm 23): duvara yaslananlar arka yüzleriyle duvarda, ortadakiler ortada. Kapıların
    /// önü 1.5 m boştur; her eşyadan sonra 1.2 m'lik yürüme yolu taranır, yolu kapatan eşya konmaz. Yer seçimi tamsayıdır.
    /// Thread-safe değildir.
    /// </summary>
    internal sealed class KitRoomPlanner
    {
        private const int M = KitPlanner.M, Cm = M / 100;
        private const int DoorClear = 15 * M / 10, DoorSide = M / 10, Spacing = 3 * Cm, LooseGap = 5 * Cm;
        private const int Cell = M / 5, Body = 6 * M / 10, WallStep = M / 4;

        private static readonly KitItem Table = new KitItem(KitPart.Ameliyat_Masasi, -115, 90, -35, 29, 95);
        private static readonly KitItem Tray = new KitItem(KitPart.Alet_Sehpasi, -30, 30, -23, 23, 97);
        private static readonly KitItem Drip = new KitItem(KitPart.Serum_Askisi, -23, 27, -27, 27, 193);
        private static readonly KitItem Drain = new KitItem(KitPart.Zemin_Gideri, -25, 25, -25, 25, 1);
        private static readonly KitItem Medicine = new KitItem(KitPart.Ilac_Dolabi, -45, 45, -42, 0, 185);
        private static readonly KitItem Sink = new KitItem(KitPart.Lavabo, -28, 28, -44, 0, 110);
        private static readonly KitItem Radiator = new KitItem(KitPart.Radyator, -54, 54, -17, 0, 66);
        private static readonly KitItem Xray = new KitItem(KitPart.Rontgen_Panosu, -45, 45, -8, 0, 30);
        private static readonly KitItem Gas = new KitItem(KitPart.Gaz_Tupu, -11, 13, -11, 11, 150);
        private static readonly KitItem Screen = new KitItem(KitPart.Paravan, -93, 92, -12, 12, 171);
        private static readonly KitItem Chair = new KitItem(KitPart.Baglama_Koltugu, -40, 40, -41, 49, 149);
        private static readonly KitItem Cage = new KitItem(KitPart.Kafes, -63, 63, -63, 63, 200);
        private static readonly KitItem Bucket = new KitItem(KitPart.Kova, -15, 15, -18, 15, 29);
        private static readonly KitItem Bed = new KitItem(KitPart.Hasta_Yatagi, -87, 87, -41, 41, 94);
        private static readonly KitItem Wheelchair = new KitItem(KitPart.Tekerlekli_Sandalye, -32, 32, -54, 40, 98);
        private static readonly KitItem Desk = new KitItem(KitPart.Calisma_Masasi, -75, 75, -38, 38, 77);
        private static readonly KitItem Seat = new KitItem(KitPart.Sandalye, -20, 20, -20, 24, 89);
        private static readonly KitItem Files = new KitItem(KitPart.Dosya_Dolabi, -23, 23, -89, 0, 132);
        private static readonly KitItem Locker = new KitItem(KitPart.Metal_Dolap, -60, 60, -82, 0, 182);
        private static readonly KitItem Pallet = new KitItem(KitPart.Palet, -60, 60, -44, 44, 15);
        private static readonly KitItem Barrel = new KitItem(KitPart.Varil, -30, 30, -29, 29, 90);
        private static readonly KitItem Box = new KitItem(KitPart.Koli, -25, 25, -19, 19, 36);
        private static readonly KitItem OpenBox = new KitItem(KitPart.Koli_Acik, -37, 42, -32, 19, 50);

        // Küçük açılar: derece, binde kosinüs ve sinüs.
        private static readonly (int Degrees, int Cos, int Sin)[] Yaws = { (0, 1000, 0), (7, 993, 122), (-7, 993, 122), (15, 966, 259), (-15, 966, 259), (24, 914, 407), (-24, 914, 407) };

        private readonly KitPlanner plan;
        private readonly List<(int T0, int T1, int S0, int S1)> taken = new List<(int, int, int, int)>(32);
        private readonly List<(int T0, int T1, int S0, int S1)> solid = new List<(int, int, int, int)>(32);
        private bool[] free = new bool[1600], seen = new bool[1600];
        private readonly List<int> queue = new List<int>(1600);
        private ulong hash;
        private int wear;

        public KitRoomPlanner(KitPlanner plan)
        {
            this.plan = plan;
        }

        /// <summary>Takımın kendi ışıkları; yerleşimlerle aynı sırada.</summary>
        public List<KitLamp> Lamps { get; } = new List<KitLamp>(4);

        /// <summary>İşkence odasının koltuğun üstündeki tek lambası var mı, nerede?</summary>
        public Vec3? Bulb { get; private set; }

        /// <summary>Tavan lambaları sönük mü (ameliyathane, işkence odası)?</summary>
        public bool IsDark { get; private set; }

        public void Clear()
        {
            Lamps.Clear();
            Bulb = null;
            IsDark = false;
        }

        /// <summary>Takımı koyar; oda küçükse ya da takımın aslı sığmazsa boş kalır ve false döner.</summary>
        public bool Add(KitRoomSet set, ulong roomHash, int pieceWear)
        {
            if (set == KitRoomSet.None || plan.Width < 5 * M || plan.Height < 28 * M / 10 || plan.HasCeilingHole || plan.FloorHoles.Count > 0) return false;

            hash = roomHash;
            wear = pieceWear;
            taken.Clear();
            solid.Clear();
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                int low = o.Low - DoorSide, high = o.High + DoorSide;
                taken.Add(o.Wall == 0 ? (low, high, 0, DoorClear) : o.Wall == 1 ? (low, high, plan.Width - DoorClear, plan.Width)
                    : o.Wall == 2 ? (0, DoorClear, low, high) : (plan.Length - DoorClear, plan.Length, low, high));
            }

            int mark = plan.Mark();
            bool ok = set == KitRoomSet.Surgery ? AddSurgery() : set == KitRoomSet.Torture ? AddTorture() : set == KitRoomSet.Ward ? AddWard()
                : set == KitRoomSet.Office ? AddOffice() : set == KitRoomSet.Lockers ? AddLockers() : AddStorage();
            if (ok) return true;

            plan.Revert(mark);
            Clear();
            return false;
        }

        // ---------- Takımlar ----------

        private bool AddSurgery()
        {
            int turn = plan.TurnsAlong(Pick(1, 2) == 0) + Pick(2, 2), t = plan.Length / 2, s = plan.Width / 2;
            if (!TryCenter(Table, turn, t, s, false, out KitPlacement table)) return false;

            // Lamba kafasının altı (yerel x 0.2) masanın ortasıdır (yerel x -0.12).
            Vec3 ax = KitPlacement.AxisX(turn);
            var mount = new KitPlacement(KitPart.Ameliyat_Lambasi, table.Position + ax * -0.32 + new Vec3(0, KitPlanner.Meters(plan.Height), 0), turn);
            plan.Add(mount);
            Lamps.Add(new KitLamp(mount.ToWorld(0.2, -1.1, 0), ax, new Vec3(0, -1, 0), KitLampState.Lit, -1, KitLampKind.Surgical));
            IsDark = true;

            int side = Pick(3, 2) == 0 ? 1 : -1;
            TryBeside(Tray, table, 0.35, side * 0.72, 10);
            TryBeside(Drip, table, -0.55, -side * 0.72, 11);
            TryFlat(Drain, table.ToWorld(-1.55, 0, 0), turn);
            TryWall(Medicine, 20, 0);
            TryWall(Sink, 21, 0);
            TryWall(Radiator, 22, 0);
            if (!IsMissing(23) && TryWall(Xray, 23, 150, out KitPlacement board))
            {
                Lamps.Add(new KitLamp(board.ToWorld(0, 0, -0.12), KitPlacement.AxisX(board.Turns), KitPlacement.AxisZ(board.Turns) * -1.0, KitLampState.Lit, -1, KitLampKind.Xray));
            }

            TryWall(Gas, 24, 0, true);
            TryWall(Screen, 25, 0, true);
            return true;
        }

        private bool AddTorture()
        {
            int turn = Pick(1, 4), t = plan.Length / 2, s = plan.Width / 2;
            if (!TryCenter(Chair, turn, t, s, false, out KitPlacement chair)) return false;

            IsDark = true;
            Bulb = chair.Position + new Vec3(0, KitPlanner.Meters(plan.Height), 0);
            TryBeside(Tray, chair, Pick(3, 2) == 0 ? 0.85 : -0.85, 0.1, 10);
            TryBeside(Bucket, chair, 0.2, -0.8, 11);
            TryFlat(Drain, chair.ToWorld(0, 0, -0.9), turn);
            int hook = Pick(4, 4);
            Vec3 at = chair.ToWorld(hook < 2 ? 1.3 : -1.3, KitPlanner.Meters(plan.Height), (hook & 1) == 0 ? 0.7 : -0.7);
            plan.Add(new KitPlacement(KitPart.Zincir_Kanca, at, turn));
            TryWall(Cage, 20, 0, true);
            return true;
        }

        private bool AddWard()
        {
            const int Pitch = 15 * M / 10;
            int first = Pick(1, 2), wanted = 2 + Pick(2, 4);
            for (int i = 0; i < 2; i++)
            {
                int side = (first + i) & 1, count = Math.Min(wanted, (plan.Length - M) / Pitch + 1), mark = plan.Mark(), beds = 0;
                int keptTaken = taken.Count, keptSolid = solid.Count;

                // Yatakların başı duvara dayalı: modelin x ekseni duvara diktir.
                int turn = plan.WallTurns(side) + 1, start = (plan.Length - (count - 1) * Pitch) / 2;
                for (int k = 0; k < count; k++)
                {
                    int t = start + k * Pitch;
                    if (IsMissing(40 + k) || !TryAgainst(Bed, side, t, turn, 2 * Cm, 0, out _)) continue;
                    beds++;
                    if (k + 1 < count)
                    {
                        if ((k & 1) == 0) TryAgainst(Screen, side, t + Pitch / 2, turn, LooseGap, 0, out _);
                        else TryAgainst(Pose(Drip, 50 + k), side, t + Pitch / 2, turn, LooseGap, 0, out _);
                    }
                }

                if (beds >= 2)
                {
                    TryWall(Wheelchair, 20, 0, true);
                    TryWall(Radiator, 21, 0);
                    TryWall(Sink, 22, 0);
                    return true;
                }

                plan.Revert(mark);
                taken.RemoveRange(keptTaken, taken.Count - keptTaken);
                solid.RemoveRange(keptSolid, solid.Count - keptSolid);
            }

            return false;
        }

        private bool AddOffice()
        {
            int wanted = 1 + Pick(1, plan.Width >= 7 * M ? 3 : 2), desks = 0;
            for (int i = 0; i < wanted; i++)
            {
                if (!TryWall(Desk, 10 + i, 0, out KitPlacement desk, true)) continue;

                desks++;
                if (!IsMissing(60 + i)) plan.Add(new KitPlacement(KitPart.Monitor, desk.ToWorld(Pick(70 + i, 60) / 100.0 - 0.3, 0.77, 0.05), desk.Turns));
                TryBeside(Seat, new KitPlacement(KitPart.Sandalye, desk.Position, desk.Turns + 2), 0, 0.68, 80 + i);
            }

            if (desks == 0) return false;

            int files = 1 + Pick(2, 3);
            for (int i = 0; i < files; i++) TryWall(Files, 20 + i, 0);
            TryWall(Radiator, 24, 0);
            return true;
        }

        private bool AddLockers()
        {
            int first = Pick(1, 2), total = 0;
            for (int i = 0; i < 2 && total < 3; i++)
            {
                int side = (first + i) & 1, count = plan.Length / (121 * Cm), start = (plan.Length - (count - 1) * 121 * Cm) / 2;
                for (int k = 0; k < count; k++)
                {
                    if (!IsMissing(40 + 16 * i + k) && TryAgainst(Locker, side, start + k * 121 * Cm, plan.WallTurns(side), 0, 0, out _, 0)) total++;
                }
            }

            if (total < 2) return false;

            TryWall(Seat, 20, 0, true);
            TryWall(Bucket, 21, 0, true);
            TryWall(Radiator, 22, 0);
            return true;
        }

        private bool AddStorage()
        {
            int placed = 0, count = 7 + Pick(1, 6);
            for (int i = 0; i < count; i++)
            {
                int kind = Pick(100 + i, 10);
                KitItem item = kind < 3 ? Pallet : kind < 5 ? Barrel : kind < 7 ? Box : kind < 8 ? OpenBox : Gas;
                if (!TryWall(item, 20 + i, 0, out KitPlacement at, true)) continue;

                placed++;
                if (item.Part != KitPart.Palet || at.Mount != KitMount.Upright || Pick(140 + i, 3) == 0) continue;
                plan.Add(new KitPlacement(KitPart.Koli, at.ToWorld(-0.28, 0.144, 0), at.Turns));
                if (Pick(160 + i, 2) == 0) plan.Add(new KitPlacement(KitPart.Koli, at.ToWorld(0.3, 0.144, 0.05), at.Turns + 1));
            }

            return placed >= 3;
        }

        // ---------- Yerleştirme ----------

        private int Pick(int draw, int count) => SiteRandom.Pick(hash, draw, count);

        // Yıpranmış odada eksik parça.
        private bool IsMissing(int draw) => Pick(500 + draw, 400) < wear;

        private KitItem Pose(in KitItem item, int draw)
        {
            KitMount[] poses = KitItem.PosesOf(item.Part);
            if (poses.Length == 0 || Pick(600 + draw, 100) >= PosePercent(wear)) return item;
            return item.Posed(poses[Pick(700 + draw, poses.Length)]);
        }

        /// <summary>Devrik duruşların payı (yüzde).</summary>
        internal static int PosePercent(int wear) => 8 + wear / 2;

        private bool TryCenter(in KitItem item, int turn, int t, int s, bool isLoose, out KitPlacement placed)
        {
            item.Extent(plan.AlongX, turn, 0, 1000, 0, out int t0, out int t1, out int s0, out int s1);
            return TryPut(item, t - (t0 + t1) / 2, s - (s0 + s1) / 2, turn, 0, 0, isLoose ? Spacing : 0, out placed);
        }

        // Bir parçanın yanına (onun ekseninde x, z); yıpranmışsa kaymış ya da devrik, sığmazsa hiç.
        private void TryBeside(in KitItem upright, in KitPlacement host, double x, double z, int draw)
        {
            if (IsMissing(draw)) return;

            KitItem item = Pose(upright, draw);
            for (int i = 0; i < 6; i++)
            {
                double far = 1.0 + 0.12 * i;
                Vec3 at = host.ToWorld(x * far, 0, z * far);
                plan.Local(at, out double t, out double s, out double _);
                int yaw = Pick(800 + draw + 40 * i, 100) < 30 + wear / 2 ? Pick(801 + draw + 40 * i, Yaws.Length) : 0;
                if (TryPut(item, (int)Math.Round(t * M), (int)Math.Round(s * M), host.Turns, yaw, 0, Spacing, out _)) return;
            }
        }

        // Yerde yatan ızgara: yürümeye engel değildir.
        private void TryFlat(in KitItem item, Vec3 at, int turn)
        {
            plan.Local(at, out double t, out double s, out double _);
            int a = (int)Math.Round(t * M), b = (int)Math.Round(s * M), half = item.X1 * Cm;
            if (a - half < 0 || a + half > plan.Length || b - half < 0 || b + half > plan.Width) return;
            for (int i = 0; i < plan.Openings.Count; i++) // Listenin başı kapı önleridir.
            {
                (int a0, int a1, int b0, int b1) = taken[i];
                if (a + half > a0 && a - half < a1 && b + half > b0 && b - half < b1) return;
            }

            plan.Add(new KitPlacement(item.Part, plan.At(KitPlanner.Meters(a), KitPlanner.Meters(b), 0), turn));
        }

        private bool TryWall(in KitItem item, int draw, int height, bool isLoose = false) => !IsMissing(draw) && TryWall(item, draw, height, out _, isLoose);

        // Dört duvarda, hash'ten başlayarak ilk sığan yere. isLoose: duvara değmeden, önü rastgele duruşta.
        private bool TryWall(in KitItem upright, int draw, int height, out KitPlacement placed, bool isLoose = false)
        {
            KitItem item = isLoose ? Pose(upright, draw) : upright;
            int wall = Pick(900 + draw, 4), start = Pick(1000 + draw, 64);
            for (int w = 0; w < 4; w++)
            {
                int side = (wall + w) & 3, length = side < 2 ? plan.Length : plan.Width, count = length / WallStep;
                for (int k = 0; k < count; k++)
                {
                    int at = (start + k) % count * WallStep + WallStep / 2;
                    if (TryAgainst(item, side, at, TurnTo(side), isLoose ? LooseGap : 0, height, out placed)) return true;
                }
            }

            placed = default;
            return false;
        }

        // Arkası (+Z) duvara dönük: 0 ve 1 yan duvarlar, 2 baş, 3 son.
        private int TurnTo(int wall) => wall < 2 ? plan.WallTurns(wall) : plan.TurnsAlong(wall == 3) + 1;

        // Parçayı duvara, ortası duvar boyunca u'da olacak biçimde dayar.
        private bool TryAgainst(in KitItem item, int wall, int u, int turn, int gap, int height, out KitPlacement placed, int spacing = Spacing)
        {
            item.Extent(plan.AlongX, turn, 0, 1000, 0, out int t0, out int t1, out int s0, out int s1);

            // Extent dışa 1 birim yuvarlar; duvara dayanan yüz tam duvardadır.
            int t = wall == 2 ? gap - t0 - 1 : wall == 3 ? plan.Length - gap - t1 + 1 : u - (t0 + t1) / 2;
            int s = wall == 0 ? gap - s0 - 1 : wall == 1 ? plan.Width - gap - s1 + 1 : u - (s0 + s1) / 2;
            return TryPut(item, t, s, turn, 0, height, spacing, out placed);
        }

        private bool TryPut(in KitItem item, int t, int s, int turn, int yawIndex, int height, int spacing, out KitPlacement placed)
        {
            placed = default;
            (int degrees, int cos, int sin) = Yaws[yawIndex];
            item.Extent(plan.AlongX, turn, degrees, cos, sin, out int t0, out int t1, out int s0, out int s1);
            if (t + t0 < -1 || t + t1 > plan.Length + 1 || s + s0 < -1 || s + s1 > plan.Width + 1) return false;
            foreach ((int a0, int a1, int b0, int b1) in taken)
            {
                if (t + t1 + spacing > a0 && t + t0 - spacing < a1 && s + s1 + spacing > b0 && s + s0 - spacing < b1) return false;
            }

            var box = (t + t0, t + t1, s + s0, s + s1);
            solid.Add(box);
            if (!IsWalkable())
            {
                solid.RemoveAt(solid.Count - 1);
                return false;
            }

            taken.Add(box);
            placed = new KitPlacement(item.Part, plan.At(KitPlanner.Meters(t), KitPlanner.Meters(s), (height + item.Lift) / 100.0), turn, mount: item.Mount, yaw: degrees);
            plan.Add(placed);
            if (!KitItem.IsMovable(item.Part))
            {
                double low = item.Part == KitPart.Lavabo ? 0.5 : height == 0 ? 0.0 : (height - item.Height) / 100.0;
                plan.AddBox(plan.At(KitPlanner.Meters(t + t0), KitPlanner.Meters(s + s0), low), plan.At(KitPlanner.Meters(t + t1), KitPlanner.Meters(s + s1), (height + item.Height) / 100.0));
            }

            return true;
        }

        // 1.2 m'lik gövde bütün kapılara ve boş yerin çoğuna ulaşıyor mu? Karelerin ortası yoklanır.
        private bool IsWalkable()
        {
            int columns = plan.Length / Cell, rows = plan.Width / Cell, total = columns * rows, open = 0;
            if (free.Length < total)
            {
                free = new bool[total];
                seen = new bool[total];
            }

            for (int i = 0; i < total; i++)
            {
                int t = i % columns * Cell + Cell / 2, s = i / columns * Cell + Cell / 2;
                bool ok = t >= Body && t <= plan.Length - Body && s >= Body && s <= plan.Width - Body;
                for (int k = 0; ok && k < solid.Count; k++)
                {
                    (int a0, int a1, int b0, int b1) = solid[k];
                    long dt = Math.Max(0, Math.Max(a0 - t, t - a1)), ds = Math.Max(0, Math.Max(b0 - s, s - b1));
                    if (dt * dt + ds * ds < (long)Body * Body) ok = false;
                }

                free[i] = ok;
                seen[i] = false;
                if (ok) open++;
            }

            queue.Clear();
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                int start = DoorCell(o, columns, rows);
                if (!free[start]) return false;
                if (queue.Count == 0) Flood(start, columns, rows);
                else if (!seen[start]) return false;
            }

            return queue.Count * 10 >= open * 8;
        }

        private int DoorCell(in KitPlanner.Opening o, int columns, int rows)
        {
            int middle = (Math.Max(0, o.Low) + o.High) / 2, t, s;
            (t, s) = o.Wall == 0 ? (middle, 8 * M / 10) : o.Wall == 1 ? (middle, plan.Width - 8 * M / 10) : o.Wall == 2 ? (8 * M / 10, middle) : (plan.Length - 8 * M / 10, middle);
            return Math.Max(0, Math.Min(rows - 1, s / Cell)) * columns + Math.Max(0, Math.Min(columns - 1, t / Cell));
        }

        private void Flood(int start, int columns, int rows)
        {
            queue.Add(start);
            seen[start] = true;
            for (int head = 0; head < queue.Count; head++)
            {
                int i = queue[head], x = i % columns, y = i / columns;
                if (x > 0) Visit(i - 1);
                if (x + 1 < columns) Visit(i + 1);
                if (y > 0) Visit(i - columns);
                if (y + 1 < rows) Visit(i + columns);
            }
        }

        private void Visit(int i)
        {
            if (seen[i] || !free[i]) return;
            seen[i] = true;
            queue.Add(i);
        }
    }
}
