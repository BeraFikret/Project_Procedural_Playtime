using System;
using System.Collections.Generic;
using System.Text;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// İç dolgu testlerinin bağımsız ölçümleri: planın kendi kurallarını kullanmadan örnek noktalarla boşluk,
    /// yürüme komşuluğu ve ASCII çizimler.
    /// </summary>
    public static class InteriorProbe
    {
        /// <summary>Parçanın (x, z) noktasındaki yürünen yüzeyi (1/16 m); merdivende doğrusal.</summary>
        public static double SurfaceAt(in InteriorPiece piece, double x, double z)
        {
            if (piece.Kind != InteriorPieceKind.Stair && piece.Kind != InteriorPieceKind.Plinth) return piece.YStart;

            double t;
            switch (piece.Direction)
            {
                case 0: t = (x - piece.X0) / (piece.X1 - piece.X0); break;
                case 2: t = (piece.X1 - x) / (piece.X1 - piece.X0); break;
                case 1: t = (z - piece.Z0) / (piece.Z1 - piece.Z0); break;
                default: t = (piece.Z1 - z) / (piece.Z1 - piece.Z0); break;
            }

            return piece.YStart + (piece.YEnd - piece.YStart) * t;
        }

        /// <summary>Parçanın o noktada kapladığı dikey aralık (alt, üst): plaka, basamak, korkuluk payı dahil.</summary>
        public static void OccupiedAt(in InteriorPiece piece, double x, double z, out double low, out double high)
        {
            switch (piece.Kind)
            {
                case InteriorPieceKind.Tower:
                    low = piece.YStart;
                    high = piece.YEnd;
                    return;
                case InteriorPieceKind.Plinth:
                    low = piece.Base;
                    high = SurfaceAt(piece, x, z);
                    return;
                default:
                    double surface = SurfaceAt(piece, x, z);
                    low = surface - InteriorPlanner.SlabThickness;
                    high = surface + InteriorPlanner.RailUnits;
                    if (piece.Kind != InteriorPieceKind.Stair) return;

                    // Basamak kutusunun altı: alçak uçtan sayılan basamağın tepesinin bir basamak ve 0.15 m altı.
                    int steps = InteriorPlanner.StepCount(piece.Rise);
                    double stepHeight = Math.Abs((double)piece.Rise) / steps;
                    double fromLow = (surface - piece.SurfaceLow) / Math.Abs((double)piece.Rise);
                    int index = Math.Min(steps - 1, (int)Math.Floor(fromLow * steps));
                    double stepBottom = piece.SurfaceLow + index * stepHeight - InteriorSolids.StepUndersideMeters * 16.0;
                    low = Math.Min(low, stepBottom);
                    return;
            }
        }

        /// <summary>
        /// Her yürünen yüzeyin üstünde 2.5 m boş mu? Yüzeyde 0.5 m'lik ızgarayla örneklenir; başka bir parçanın
        /// ayak izi içine düşen noktada o parçanın kapladığı aralık (yüzey, yüzey + 2.5 m) ile kesişmemelidir.
        /// Sorun varsa açıklaması, yoksa null.
        /// </summary>
        public static string FindHeadroomProblem(IReadOnlyList<InteriorPiece> pieces)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                InteriorPiece p = pieces[i];
                if (!p.IsWalkable) continue;

                for (double x = p.X0 + 1; x < p.X1; x += 8)
                {
                    for (double z = p.Z0 + 1; z < p.Z1; z += 8)
                    {
                        double surface = SurfaceAt(p, x, z);
                        for (int k = 0; k < pieces.Count; k++)
                        {
                            InteriorPiece q = pieces[k];
                            if (k == i || x <= q.X0 || x >= q.X1 || z <= q.Z0 || z >= q.Z1) continue;
                            if (q.Kind == InteriorPieceKind.Plinth && q.Parent == i) continue;

                            OccupiedAt(q, x, z, out double low, out double high);
                            if (high > surface && low < surface + InteriorPlanner.Headroom)
                            {
                                return $"{i} ({p}) noktası ({x}, {z}) y {surface}: {k} ({q}) [{low}, {high}] çakışıyor";
                            }
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Plan geometrisinden komşuluk: iki yürünen parça bir kenar boyunca (pozitif uzunlukta) değiyor, o
        /// noktada yüzeyleri aynı ve plakaların o kenarı açık. Bağlantı köprüsünden erişilen parça sayısı.
        /// </summary>
        public static int CountReachable(IReadOnlyList<InteriorPiece> pieces, IReadOnlyList<InteriorOpening> openings, int start)
        {
            var seen = new bool[pieces.Count];
            var queue = new Queue<int>();
            seen[start] = true;
            queue.Enqueue(start);
            int count = 1;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                for (int k = 0; k < pieces.Count; k++)
                {
                    if (seen[k] || !pieces[k].IsWalkable || !AreJoined(pieces, openings, i, k)) continue;

                    seen[k] = true;
                    count++;
                    queue.Enqueue(k);
                }
            }

            return count;
        }

        public static bool AreJoined(IReadOnlyList<InteriorPiece> pieces, IReadOnlyList<InteriorOpening> openings, int a, int b)
        {
            for (int side = 0; side < 4; side++)
            {
                if (!Touch(pieces[a], pieces[b], side, out double from, out double to)) continue;

                // Değme çizgisinin ortasında iki yüzey aynı yükseklikte ve iki taraf da açık olmalı.
                double mid = (from + to) * 0.5;
                double line = SideLine(pieces[a], side);
                double ya = side % 2 == 0 ? SurfaceAt(pieces[a], line, mid) : SurfaceAt(pieces[a], mid, line);
                double yb = side % 2 == 0 ? SurfaceAt(pieces[b], line, mid) : SurfaceAt(pieces[b], mid, line);
                if (Math.Abs(ya - yb) > 1e-6) continue;
                if (IsOpen(pieces, openings, a, side, from, to) && IsOpen(pieces, openings, b, (side + 2) % 4, from, to)) return true;
            }

            return false;
        }

        // Plaka değilse (merdiven, bağlantı köprüsü) uçları her zaman açıktır; plakada açıklık aralığı kapsamalı.
        private static bool IsOpen(
            IReadOnlyList<InteriorPiece> pieces, IReadOnlyList<InteriorOpening> openings, int piece, int side, double from, double to)
        {
            if (pieces[piece].Kind != InteriorPieceKind.Deck) return true;

            foreach (InteriorOpening o in openings)
            {
                if (o.Piece == piece && o.Side == side && o.From <= from + 1e-9 && o.To >= to - 1e-9) return true;
            }

            return false;
        }

        /// <summary>a'nın side kenarı b'nin karşı kenarına pozitif uzunlukta değiyor mu?</summary>
        public static bool Touch(in InteriorPiece a, in InteriorPiece b, int side, out double from, out double to)
        {
            bool alongZ = side % 2 == 0;
            from = alongZ ? Math.Max(a.Z0, b.Z0) : Math.Max(a.X0, b.X0);
            to = alongZ ? Math.Min(a.Z1, b.Z1) : Math.Min(a.X1, b.X1);
            if (to - from <= 0) return false;

            switch (side)
            {
                case 0: return a.X1 == b.X0;
                case 1: return a.Z1 == b.Z0;
                case 2: return a.X0 == b.X1;
                default: return a.Z0 == b.Z1;
            }
        }

        public static double SideLine(in InteriorPiece piece, int side) =>
            side == 0 ? piece.X1 : side == 1 ? piece.Z1 : side == 2 ? piece.X0 : piece.Z0;

        /// <summary>Bant çerçevesinden dünyaya (metre).</summary>
        public static Vec3 ToWorld(in InteriorBandSpec spec, double x, double z, double y) => new Vec3(
            spec.CenterX + (x * spec.AxisX - z * spec.AxisZ) / 16.0, y / 16.0,
            spec.CenterZ + (x * spec.AxisZ + z * spec.AxisX) / 16.0);

        /// <summary>Nokta dışbükey katının içinde mi (bütün yüzlerin arkasında)?</summary>
        public static bool Contains(ConvexSolid solid, Vec3 p)
        {
            foreach (ConvexFace face in solid.Faces)
            {
                if (Vec3.Dot(p - face.Corner(0), face.Normal) > 1e-6) return false;
            }

            return true;
        }

        /// <summary>Üstten bant planı: harf yüksekliği (her harf 2 m), oklar merdivenin çıkış yönü, C bağlantı, # kule.</summary>
        public static string PlanView(InteriorBand band, int cell)
        {
            InteriorBandSpec s = band.Spec;
            int reach = s.IsRound ? s.Radius : Math.Max(s.HalfX, s.HalfZ);
            reach = Math.Max(reach, s.LandingX);
            int n = 2 * reach / cell + 1;
            var builder = new StringBuilder();
            for (int zi = n - 1; zi >= 0; zi--)
            {
                for (int xi = 0; xi < n; xi++)
                {
                    int x = -reach + xi * cell + cell / 2;
                    int z = -reach + zi * cell + cell / 2;
                    bool inside = s.IsRound
                        ? (long)x * x + (long)z * z <= (long)s.Radius * s.Radius
                        : Math.Abs(x) <= s.HalfX && Math.Abs(z) <= s.HalfZ;
                    char c = inside ? '.' : ' ';
                    double best = double.MinValue;
                    foreach (InteriorPiece p in band.Pieces)
                    {
                        if (x < p.X0 || x >= p.X1 || z < p.Z0 || z >= p.Z1 || p.SurfaceHigh <= best) continue;

                        best = p.SurfaceHigh;
                        c = Symbol(p, s.Bottom);
                    }

                    builder.Append(c);
                }

                builder.Append('\n');
            }

            return builder.ToString();
        }

        /// <summary>
        /// Yandan kesit: yatay eksen X (bant çerçevesi ya da merdiven boşluğunun uzun ekseni), dikey Y; Z boyunca
        /// izdüşüm. = plaka, / \ merdiven, # kule, % kaide, C bağlantı.
        /// </summary>
        public static string SectionView(IReadOnlyList<InteriorPiece> pieces, int x0, int x1, int y0, int y1, int cellX, int cellY)
        {
            var builder = new StringBuilder();
            for (int y = y1 - cellY / 2; y >= y0; y -= cellY)
            {
                for (int x = x0 + cellX / 2; x < x1; x += cellX)
                {
                    char c = ' ';
                    foreach (InteriorPiece p in pieces)
                    {
                        if (x < p.X0 || x >= p.X1) continue;

                        double zMid = (p.Z0 + p.Z1) * 0.5;
                        OccupiedAt(p, x, zMid, out double low, out double high);
                        double top = p.Kind == InteriorPieceKind.Tower || p.Kind == InteriorPieceKind.Plinth ? high : SurfaceAt(p, x, zMid);
                        double bottom = p.Kind == InteriorPieceKind.Tower || p.Kind == InteriorPieceKind.Plinth ? low : top - cellY;
                        if (y < bottom || y >= top + (p.Kind == InteriorPieceKind.Tower ? 0 : 0.5)) continue;

                        char mark = p.Kind == InteriorPieceKind.Tower ? '#'
                            : p.Kind == InteriorPieceKind.Plinth ? '%'
                            : p.Kind == InteriorPieceKind.Connector ? 'C'
                            : p.Kind == InteriorPieceKind.Stair ? ((p.Direction == 0) == (p.Rise > 0) ? '/' : '\\')
                            : '=';
                        if (c == ' ' || mark != '%') c = mark;
                    }

                    builder.Append(c);
                }

                builder.Append('\n');
            }

            return builder.ToString();
        }

        private static char Symbol(in InteriorPiece p, int bottom)
        {
            switch (p.Kind)
            {
                case InteriorPieceKind.Tower: return '#';
                case InteriorPieceKind.Connector: return 'C';
                case InteriorPieceKind.Stair:
                    // Ok, merdivenin yukarı çıktığı yön.
                    int up = p.Rise > 0 ? p.Direction : (p.Direction + 2) % 4;
                    return ">^<v"[up];
                default:
                    return (char)('a' + Math.Max(0, Math.Min(25, (p.YStart - bottom) / 32)));
            }
        }
    }
}
