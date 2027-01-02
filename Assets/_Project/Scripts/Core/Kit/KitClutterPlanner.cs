using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Koridor zeminindeki eşya kümeleri (DESIGN.md bölüm 22): duvar dibinde, kapı önlerinden 1.5 m uzakta. Koridorda baştan
    /// sona boş bir şerit ayrılır (en az 1.4 m); hiçbir eşya ona girmez. Bütün yer seçimi tamsayıdır. Thread-safe değildir.
    /// </summary>
    internal sealed class KitClutterPlanner
    {
        private const int M = KitPlanner.M, Cm = M / 100;
        private const int Lane = M * 14 / 10, OpeningClear = M * 15 / 10;
        private const int WallGap = 14 * Cm, Spacing = 3 * Cm, MaxDepth = 22 * M / 10;
        private const int LightGap = 29 * Cm, LightClear = 6 * M;
        private const int ColliderFrom = 30, Tries = 8, MattressMeters = 300;

        private static readonly KitItem[][] Items =
        {
            new[] { new KitItem(KitPart.Moloz_Yigin, -70, 69, -42, 51, 51) },
            new[] { new KitItem(KitPart.Kablo_Yigin_A, -54, 53, -39, 42, 9), new KitItem(KitPart.Kablo_Yigin_B, -79, 50, -50, 54, 9) },
            new[] { new KitItem(KitPart.Beton_Parca, -28, 43, -23, 22, 23) },
            new[] { new KitItem(KitPart.Koli, -25, 25, -19, 19, 36), new KitItem(KitPart.Koli_Acik, -37, 42, -32, 19, 50) },
            new[] { new KitItem(KitPart.Palet, -60, 60, -44, 44, 15) },
            new[] { new KitItem(KitPart.Varil, -30, 30, -29, 29, 90) },
            new[] { new KitItem(KitPart.Masa, -65, 65, -33, 33, 75) },
            new[] { new KitItem(KitPart.Masa_Yigin, -65, 75, -37, 43, 151) },
            new[] { new KitItem(KitPart.Sandalye, -20, 20, -20, 24, 89) },
            new[] { new KitItem(KitPart.Yatak, -94, 94, -45, 45, 25) },
        };

        private static readonly KitItem Scatter = new KitItem(KitPart.Moloz_Serpinti, -88, 68, -34, 57, 6);
        private static readonly KitItem Projector = new KitItem(KitPart.Projektor, -22, 41, -24, 81, 44);

        // Küçük açılar: derece ve binde kosinüs, sinüs (yer kararı kayan noktalı trigonometriye bağlı olmasın).
        private static readonly (int Degrees, int Cos, int Sin)[] Yaws =
        {
            (0, 1000, 0), (6, 995, 105), (-6, 995, 105), (12, 979, 208), (-12, 979, 208), (19, 946, 326), (-19, 946, 326),
        };

        private readonly KitPlanner plan;
        private readonly List<(int T0, int T1, int S0, int S1)> taken = new List<(int, int, int, int)>(64);
        private readonly List<(int T0, int T1, int S0, int S1)> items = new List<(int, int, int, int)>(32);
        private readonly int[] weights = new int[10];

        // Yan duvardan eşyaya ayrılan derinlik (0: o yanda eşya yok).
        private readonly int[] depth = new int[2];
        private ulong hash;
        private bool hasMattress;

        public KitClutterPlanner(KitPlanner plan)
        {
            this.plan = plan;
        }

        /// <summary>Koridoru hazırlar: boş şerit, kapı önleri, kolonlar. trackSide: rayın yanı (-1: yok), trackLow/High: s aralığı.</summary>
        public void Begin(ulong hash, int trackSide, int trackLow, int trackHigh)
        {
            this.hash = hash;
            taken.Clear();
            items.Clear();
            int width = plan.Width, column = (int)(KitPlanner.ColumnDepth * M), laneLow;
            if (trackSide >= 0) laneLow = trackSide == 0 ? trackHigh + Spacing : trackLow - Spacing - Lane;
            else if (width >= 4 * M) laneLow = (width - Lane) / 2;
            else laneLow = SiteRandom.Pick(hash, 1, 2) == 0 ? width - column - Lane : column;

            depth[0] = Math.Min(MaxDepth, laneLow);
            depth[1] = Math.Min(MaxDepth, width - laneLow - Lane);
            if (trackSide >= 0) taken.Add((0, plan.Length, trackLow - Spacing, trackHigh + Spacing));
            taken.Add((0, plan.Length, laneLow, laneLow + Lane));
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                if (o.Wall == 0) taken.Add((o.Low, o.High, 0, OpeningClear));
                else if (o.Wall == 1) taken.Add((o.Low, o.High, width - OpeningClear, width));
                else if (o.Wall == 2) taken.Add((0, OpeningClear, o.Low, o.High));
                else taken.Add((plan.Length - OpeningClear, plan.Length, o.Low, o.High));
            }

            foreach (KitPlanner.Frame f in plan.Frames)
            {
                int half = M / 4 + Spacing;
                if (f.Left) taken.Add((f.T - half, f.T + half, 0, column + Spacing));
                if (f.Right) taken.Add((f.T - half, f.T + half, width - column - Spacing, width));
            }

            foreach ((int low, int high) in plan.FloorHoles) taken.Add((low - M / 2, high + M / 2, 0, width));
            fixedTaken = taken.Count;
            hasMattress = SiteRandom.Pick(hash, 2, MattressMeters * M) >= plan.Length;
        }

        /// <summary>Bir bölmeye küme: 2-4 parça, duvar dibinde.</summary>
        public void AddCluster(int middle, int bay, KitDecorRule rule)
        {
            ulong h = SiteRandom.Draw(hash, 1000 + bay);
            int side = depth[0] < M / 2 ? 1 : depth[1] < M / 2 ? 0 : SiteRandom.Pick(h, 0, 2);
            if (depth[side] < M / 2) return;

            // Moloz kırık kolon ya da kirişin dibine gelir (yoksa kopuğuyla birlikte), kablo yığını sarkan kablonun altına.
            int broken = FindBroken(middle, side), cable = FindCable(middle, side);
            if (broken < 0 && cable < 0 && depth[1 - side] >= M / 2 && HasSource(middle, 1 - side))
            {
                side = 1 - side;
                broken = FindBroken(middle, side);
                cable = FindCable(middle, side);
            }

            int count = 2 + SiteRandom.Pick(h, 1, 3);
            int anchor = middle + SiteRandom.Pick(h, 2, 2 * M) - M;
            for (int i = 0; i < count; i++)
            {
                int draw = 100 + 40 * i;
                int kind = i == 0 && broken >= 0 && Weight(rule, KitClutter.Rubble) > 0 ? (int)KitClutter.Rubble
                    : i == 0 && cable >= 0 && Weight(rule, KitClutter.Cables) > 0 ? (int)KitClutter.Cables
                    : PickKind(SiteRandom.Draw(h, draw), rule, cable >= 0);
                if (kind < 0) return;

                KitItem[] options = Items[kind];
                KitItem item = options[SiteRandom.Pick(h, draw + 1, options.Length)];
                int around = kind == (int)KitClutter.Cables ? cable : anchor;
                if (kind == (int)KitClutter.Rubble)
                {
                    AddRubble(SiteRandom.Draw(h, draw + 2), item, broken >= 0 ? broken : cable >= 0 ? cable : anchor, side, broken);
                    continue;
                }

                if (!TryPlace(SiteRandom.Draw(h, draw + 2), item, around, side, out KitPlacement placed)) continue;

                if (kind == (int)KitClutter.Mattress) hasMattress = true;
                if (kind == (int)KitClutter.Pallet && placed.Mount == KitMount.Upright && SiteRandom.Pick(h, draw + 4, 2) == 0)
                {
                    // Paletin üstünde koli; paletin kutusunun içindedir.
                    plan.Add(new KitPlacement(KitPart.Koli, placed.Position + new Vec3(0, 0.144, 0), placed.Turns, yaw: placed.Yaw));
                }
            }
        }

        /// <summary>Kopukların yeri (moloz onsuz konmaz).</summary>
        public KitBreachPlanner Breaches { get; set; }

        // Moloz yığını: üstünde tavan kopuğu, yanında duvar kopuğu ya da kırık kolon/kiriş. Hiçbiri yoksa moloz da yoktur.
        private void AddRubble(ulong h, in KitItem item, int around, int side, int broken)
        {
            int keptItems = items.Count, keptTaken = taken.Count, mark = plan.Mark();
            if (!TryPlace(h, item, around, side, out KitPlacement placed)) return;

            plan.Local(placed.Position, out double t, out double s, out double _);
            int at = (int)Math.Round(t * M), across = (int)Math.Round(s * M);
            bool hasCeiling = Breaches.TryAddCeiling(SiteRandom.Draw(h, 501), at, across);
            bool hasWall = Breaches.TryAddWall(SiteRandom.Draw(h, 502), at, side);
            bool isBroken = broken >= 0 && Math.Abs(broken - at) <= 2 * M;
            if (!hasCeiling && !hasWall && !isBroken)
            {
                plan.Revert(mark);
                items.RemoveRange(keptItems, items.Count - keptItems);
                taken.RemoveRange(keptTaken, taken.Count - keptTaken);
                return;
            }

            AddScatter(SiteRandom.Draw(h, 503), at, across);
        }

        // Yığının çevresine yassı serpinti: yığına değebilir, yola, raya ve kapı önüne giremez.
        private void AddScatter(ulong h, int t, int s)
        {
            for (int i = 0; i < Tries; i++)
            {
                int turn = SiteRandom.Pick(h, 2 * i, 4), at = t + SiteRandom.Pick(h, 2 * i + 1, 2 * M) - M;
                Scatter.Extent(plan.AlongX, turn, 0, 1000, 0, out int t0, out int t1, out int s0, out int s1);
                int across = Math.Max(WallGap + plan.Inset - s0, Math.Min(plan.Width - WallGap - plan.Inset - s1, s));
                if (at + t0 < WallGap || at + t1 > plan.Length - WallGap) continue;

                bool ok = true;
                for (int k = 0; k < fixedTaken && ok; k++)
                {
                    (int a0, int a1, int b0, int b1) = taken[k];
                    ok = at + t1 <= a0 || at + t0 >= a1 || across + s1 <= b0 || across + s0 >= b1;
                }

                if (!ok) continue;
                plan.Add(new KitPlacement(Scatter.Part, plan.At(KitPlanner.Meters(at), KitPlanner.Meters(across), 0), turn));
                return;
            }
        }

        private int fixedTaken;

        /// <summary>Koridoru kapatan yıkıntının bölgesi: eşya, su ve ışık önü girmez.</summary>
        public void Reserve(int t0, int t1)
        {
            taken.Add((t0, t1, 0, plan.Width));
            items.Add((t0, t1, 0, plan.Width));
        }

        /// <summary>Koridor boyunca bakan projektör; önünde en az 6 m boşluk kalır. forward: artan t yönüne mi bakar?</summary>
        public bool TryAddProjector(ulong h, int middle, out KitPlacement placed, out bool forward)
        {
            placed = default;
            forward = false;
            for (int i = 0; i < 4; i++)
            {
                int side = (SiteRandom.Pick(h, 1, 2) + i) & 1;
                forward = (SiteRandom.Pick(h, 0, 2) == 0) == (i < 2);
                if (depth[side] < M / 2) continue;

                // Modelin önü -Z'dir: +Z bakılan yönün tersine döner.
                if (TryPlace(SiteRandom.Draw(h, 2 + i), Projector, middle, side, out placed, plan.TurnsAlong(!forward) + 1, forward ? 1 : -1)) return true;
            }

            return false;
        }

        /// <summary>Bölmede kırık kolon, kırık kiriş ya da sarkan kablo var mı (küme oraya daha sık gelir)?</summary>
        public bool HasSource(int middle) => HasSource(middle, 0) || HasSource(middle, 1);

        private bool HasSource(int middle, int side) => FindBroken(middle, side) >= 0 || FindCable(middle, side) >= 0;

        private int FindBroken(int middle, int side)
        {
            foreach (KitPlanner.Frame f in plan.Frames)
            {
                if (Math.Abs(f.T - middle) <= KitPlanner.FrameSpacing / 2 && (f.BrokenBeam || (side == 0 ? f.BrokenLeft : f.BrokenRight))) return f.T;
            }

            return -1;
        }

        private int FindCable(int middle, int side)
        {
            foreach ((int t, int cableSide) in plan.Cables) if (cableSide == side && Math.Abs(t - middle) <= KitPlanner.FrameSpacing / 2) return t;
            return -1;
        }

        private static int Weight(KitDecorRule rule, KitClutter kind) => (int)kind < rule.Weights.Length ? rule.Weights[(int)kind] : 0;

        private int PickKind(ulong h, KitDecorRule rule, bool hasCable)
        {
            int total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                int w = i < rule.Weights.Length ? rule.Weights[i] : 0;
                if (i == (int)KitClutter.Cables && !hasCable || i == (int)KitClutter.Mattress && hasMattress) w = 0;
                weights[i] = w;
                total += w;
            }

            if (total == 0) return -1;
            int pick = SiteRandom.Pick(h, 0, total);
            for (int i = 0; i < weights.Length; i++)
            {
                pick -= weights[i];
                if (pick < 0) return i;
            }

            return -1;
        }

        private bool TryPlace(ulong h, KitItem upright, int around, int side, out KitPlacement placed, int turns = -1, int ahead = 0)
        {
            placed = default;
            bool isFixed = turns >= 0;
            for (int i = 0; i < Tries; i++)
            {
                int draw = 8 * i;
                KitItem item = i < Tries / 2 ? Pose(h, upright) : upright;

                // Sırtüstü projektör tavana bakar: önünde boşluk aranmaz.
                if (item.Mount == KitMount.Back) ahead = 0;
                var yaw = isFixed ? Yaws[0] : Yaws[SiteRandom.Pick(h, draw, Yaws.Length)];

                // Uzun parçalar duvara paralel; kısalar her yöne dönebilir.
                int turn = isFixed ? turns : plan.WallTurns(side) + (item.X1 - item.X0 > 100 ? 2 * SiteRandom.Pick(h, draw + 1, 2) : SiteRandom.Pick(h, draw + 1, 4));
                item.Extent(plan.AlongX, turn, yaw.Degrees, yaw.Cos, yaw.Sin, out int t0, out int t1, out int s0, out int s1);
                // Işığın önü (ahead) kolonlara da değmesin.
                int gap = (ahead != 0 ? LightGap : WallGap) + plan.Inset, room = depth[side] - gap - (s1 - s0);
                if (room < 0) continue;

                int offset = gap + SiteRandom.Pick(h, draw + 2, Math.Min(room, M / 2) + 1);
                int s = side == 0 ? offset - s0 : plan.Width - offset - s1;
                int t = around + SiteRandom.Pick(h, draw + 3, 28 * M / 10) - 14 * M / 10;
                if (t + t0 < WallGap || t + t1 > plan.Length - WallGap || IsTaken(t + t0, t + t1, s + s0, s + s1)) continue;

                if (ahead != 0)
                {
                    int from = ahead > 0 ? t + t1 : t + t0 - LightClear, to = from + LightClear;
                    if (from < 0 || to > plan.Length || IsLightBlocked(from, to, s + s0, s + s1)) continue;
                    taken.Add((from, to, s + s0, s + s1));
                }

                items.Add((t + t0, t + t1, s + s0, s + s1));
                taken.Add((t + t0 - Spacing, t + t1 + Spacing, s + s0 - Spacing, s + s1 + Spacing));
                placed = new KitPlacement(item.Part, plan.At(KitPlanner.Meters(t), KitPlanner.Meters(s), item.Lift / 100.0), turn, mount: item.Mount, yaw: yaw.Degrees);
                plan.Add(placed);
                if (item.Height > ColliderFrom && !KitItem.IsMovable(item.Part) && !KitItem.IsRubble(item.Part))
                {
                    plan.AddBox(plan.At(KitPlanner.Meters(t + t0), KitPlanner.Meters(s + s0), 0), plan.At(KitPlanner.Meters(t + t1), KitPlanner.Meters(s + s1), item.Height / 100.0));
                }

                return true;
            }

            return false;
        }

        /// <summary>Devrik duruşların payı (yüzde); yıpranmayla artar.</summary>
        public int PosePercent { get; set; }

        // Aynı eşyanın duruşu: çoğu zaman dik, kimi devrik, yan ya da ters.
        private KitItem Pose(ulong h, in KitItem item)
        {
            KitMount[] poses = KitItem.PosesOf(item.Part);
            ulong draw = SiteRandom.Draw(h, 7001);
            if (poses.Length == 0 || SiteRandom.Pick(draw, 0, 100) >= PosePercent) return item;
            return item.Posed(poses[SiteRandom.Pick(draw, 1, poses.Length)]);
        }

        private bool IsLightBlocked(int t0, int t1, int s0, int s1)
        {
            foreach ((int a0, int a1, int b0, int b1) in items) if (t1 > a0 && t0 < a1 && s1 > b0 && s0 < b1) return true;
            return false;
        }

        private bool IsTaken(int t0, int t1, int s0, int s1)
        {
            foreach ((int a0, int a1, int b0, int b1) in taken)
            {
                if (t1 > a0 && t0 < a1 && s1 > b0 && s0 < b1) return true;
            }

            return false;
        }

        /// <summary>Aralık kapı önü ve sabit engellerden uzak mı (ray tamponu)?</summary>
        public bool IsFreeOfOpenings(int t0, int t1, int s0, int s1)
        {
            foreach (KitPlanner.Opening o in plan.Openings)
            {
                int low = Math.Max(0, o.Low), high = o.High;
                bool hit = o.Wall == 0 ? t1 > low && t0 < high && s0 < OpeningClear
                    : o.Wall == 1 ? t1 > low && t0 < high && s1 > plan.Width - OpeningClear
                    : o.Wall == 2 ? t0 < OpeningClear && s1 > low && s0 < high
                    : t1 > plan.Length - OpeningClear && s1 > low && s0 < high;
                if (hit) return false;
            }

            return true;
        }
    }
}
