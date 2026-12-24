using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bant planını katılara çevirir. Yalnızca geometri: kararların hepsi planda (tamsayı) verilmiştir; bant
    /// çerçevesinin dönüşü burada double ile uygulanır.
    /// <para>
    /// Plaka: yürünen kutu. Merdiven: yalnızca çizilen basamaklar (ayrıntı) + yalnızca çarpışan düz eğik yüzey;
    /// uzak görünümde (LOD) eğik yüzey çizilir. Korkuluklar ayrıntıdır; plakanın açıklık olmayan her kenarında,
    /// merdivenin ve bağlantı köprüsünün iki uzun kenarında bulunur.
    /// </para>
    /// </summary>
    public static class InteriorSolids
    {
        /// <summary>Basamak kutusunun yüzeyin altına inen kısmı (metre).</summary>
        public const double StepUndersideMeters = 0.15;

        /// <summary>Alçak uçtaki yumuşak geçişin sahanlığa uzanan boyu (1/16 m; 0.5 m).</summary>
        public const int FilletUnits = 8;

        // tan(15°): geçiş kamasının eğimi (yalnızca geometri, karar değil).
        private const double FilletSlope = 0.2679491924311227;

        public static ConvexSolid[] Create(InteriorBand band)
        {
            if (band == null) throw new ArgumentNullException(nameof(band));

            InteriorBandSpec spec = band.Spec;
            return Create(band.Pieces, band.Openings, spec.CenterX, spec.CenterZ, spec.AxisX, spec.AxisZ,
                InteriorStyle.For(spec.Layout).RailCentimeters, spec.LandingEdge);
        }

        /// <summary>
        /// Parçaları, çerçevesi (centerX, centerZ) ve +X yönü (axisX, axisZ) verilen dünyaya katı olarak koyar;
        /// +Z yönü +X'in 90 derece saat yönünün tersine dönmüşüdür. connectorEnd: bağlantı köprüsünün katısının
        /// bittiği gerçek X (rampanın iç kenarı); verilmezse X1 - ConnectorOverlap.
        /// </summary>
        public static ConvexSolid[] Create(
            IReadOnlyList<InteriorPiece> pieces, IReadOnlyList<InteriorOpening> openings, double centerX, double centerZ,
            double axisX, double axisZ, int railCentimeters, double connectorEnd = double.NaN)
        {
            var result = new List<ConvexSolid>();
            var frame = new Frame(centerX, centerZ, axisX, axisZ);
            double rail = railCentimeters / 100.0 * StructureUnits.PerMeter;
            var cuts = new List<InteriorOpening>();
            for (int i = 0; i < pieces.Count; i++)
            {
                InteriorPiece piece = pieces[i];
                switch (piece.Kind)
                {
                    case InteriorPieceKind.Tower:
                        result.Add(frame.Box(piece.X0, piece.X1, piece.Z0, piece.Z1, piece.YStart, piece.YEnd - piece.YStart,
                            false, SolidRole.Both, false));
                        break;
                    case InteriorPieceKind.Plinth:
                        AddPlinth(frame, piece, result);
                        break;
                    case InteriorPieceKind.Deck:
                        result.Add(frame.Box(piece.X0, piece.X1, piece.Z0, piece.Z1, piece.YStart - InteriorPlanner.SlabThickness,
                            InteriorPlanner.SlabThickness, true, SolidRole.Both, false));
                        cuts.Clear();
                        for (int k = 0; k < openings.Count; k++)
                        {
                            if (openings[k].Piece == i) cuts.Add(openings[k]);
                        }

                        AddDeckRails(frame, piece, cuts, rail, result);
                        break;
                    case InteriorPieceKind.Connector:
                        // Katı ve korkuluklar rampanın iç kenarında biter; orada sahanlığın korkuluk açıklığına değer.
                        double end = double.IsNaN(connectorEnd) ? piece.X1 - InteriorPlanner.ConnectorOverlap : connectorEnd;
                        result.Add(frame.Box(piece.X0, end, piece.Z0, piece.Z1, piece.YStart - InteriorPlanner.SlabThickness,
                            InteriorPlanner.SlabThickness, true, SolidRole.Both, false));
                        result.Add(frame.Rail(piece.X0, end, piece.Z0, piece.Z0 + rail, piece.YStart, piece.YStart));
                        result.Add(frame.Rail(piece.X0, end, piece.Z1 - rail, piece.Z1, piece.YStart, piece.YStart));
                        break;
                    case InteriorPieceKind.Stair:
                        AddStair(frame, piece, rail, result);
                        break;
                }
            }

            return result.ToArray();
        }

        // Plakanın altı tek kutu. Merdivenin altı: basamak başına yalnızca çizilen bir sütun (tepesi basamak
        // kutusunun altında) ve çarpışma için tek dışbükey kama (tabandan eğik plakanın altına; "Ground"). Oyuncu
        // sütunların basamaklı tepesine hiç değmez, merdivenin altına yandan giremez.
        private static void AddPlinth(in Frame frame, in InteriorPiece piece, List<ConvexSolid> result)
        {
            if (piece.Rise == 0)
            {
                double height = piece.YStart - InteriorPlanner.SlabThickness - piece.Base;
                if (height > 1e-6)
                {
                    result.Add(frame.Box(piece.X0, piece.X1, piece.Z0, piece.Z1, piece.Base, height, false, SolidRole.Both, false));
                }

                return;
            }

            int steps = InteriorPlanner.StepCount(piece.Rise);
            double stepHeight = Math.Abs((double)piece.Rise) / steps;
            double under = StepUndersideMeters * StructureUnits.PerMeter;
            for (int i = 0; i < steps; i++)
            {
                double low = i / (double)steps;
                double high = (i + 1) / (double)steps;
                double t0 = piece.Rise >= 0 ? low : 1.0 - high;
                double t1 = piece.Rise >= 0 ? high : 1.0 - low;
                double height = piece.SurfaceLow + stepHeight * i - under - piece.Base;
                if (height <= 1e-6) continue;

                result.Add(frame.StairBox(piece, t0, t1, 0.0, 1.0, piece.Base, piece.Base, height, false, SolidRole.Visual, false));
            }

            // Kama: üstü eğik çarpışma plakasının altı. Alçak uç tabana değiyorsa kama orada biter (yükseklik 0).
            double startTop = piece.YStart - InteriorPlanner.SlabThickness - piece.Base;
            double endTop = piece.YEnd - InteriorPlanner.SlabThickness - piece.Base;
            if (Math.Max(startTop, endTop) <= 1e-6) return;

            double tStart = 0.0;
            double tEnd = 1.0;
            if (startTop < 0.0) tStart = -startTop / (endTop - startTop);
            if (endTop < 0.0) tEnd = startTop / (startTop - endTop);
            double h0 = Math.Max(0.0, startTop + (endTop - startTop) * tStart);
            double h1 = Math.Max(0.0, startTop + (endTop - startTop) * tEnd);
            result.Add(frame.StairWedge(piece, tStart, tEnd, piece.Base, h0, h1));
        }

        private static void AddDeckRails(
            in Frame frame, in InteriorPiece piece, List<InteriorOpening> cuts, double rail, List<ConvexSolid> result)
        {
            for (int side = 0; side < 4; side++)
            {
                piece.GetSide(side, out int from, out int to);
                double start = from;
                double finish = to;

                // ±Z kenarları köşelerde ±X korkuluklarına değmesin diye kısalır (aynı yüzler üst üste binmesin).
                if (side % 2 == 1)
                {
                    start += rail;
                    finish -= rail;
                }

                double cursor = start;
                while (cursor < finish)
                {
                    // cursor'dan sonra başlayan en yakın açıklık.
                    double nextFrom = finish;
                    double nextTo = finish;
                    for (int k = 0; k < cuts.Count; k++)
                    {
                        InteriorOpening cut = cuts[k];
                        if (cut.Side != side || cut.To <= cursor) continue;
                        if (cut.From < nextFrom)
                        {
                            nextFrom = Math.Max(cut.From, cursor);
                            nextTo = cut.To;
                        }
                    }

                    if (nextFrom > cursor) AddSideRail(frame, piece, side, cursor, Math.Min(nextFrom, finish), rail, result);
                    cursor = Math.Max(cursor, nextTo);
                    if (nextFrom >= finish) break;
                }
            }
        }

        private static void AddSideRail(
            in Frame frame, in InteriorPiece piece, int side, double from, double to, double rail, List<ConvexSolid> result)
        {
            if (to - from < 1e-6) return;

            int y = piece.YStart;
            switch (side)
            {
                case 0: result.Add(frame.Rail(piece.X1 - rail, piece.X1, from, to, y, y)); break;
                case 1: result.Add(frame.Rail(from, to, piece.Z1 - rail, piece.Z1, y, y)); break;
                case 2: result.Add(frame.Rail(piece.X0, piece.X0 + rail, from, to, y, y)); break;
                default: result.Add(frame.Rail(from, to, piece.Z0, piece.Z0 + rail, y, y)); break;
            }
        }

        private static void AddStair(in Frame frame, in InteriorPiece piece, double rail, List<ConvexSolid> result)
        {
            int steps = InteriorPlanner.StepCount(piece.Rise);
            double rise = piece.Rise;
            double stepHeight = Math.Abs(rise) / steps;
            double under = StepUndersideMeters * StructureUnits.PerMeter;

            // t: ebeveyn tarafından (0) çocuk tarafına (1); s: genişlik boyunca (0-1).
            for (int i = 0; i < steps; i++)
            {
                // Basamaklar alçak uçtan sayılır; en üstteki üst plakayla aynı hizadadır.
                double low = i / (double)steps;
                double high = (i + 1) / (double)steps;
                double t0 = rise >= 0 ? low : 1.0 - high;
                double t1 = rise >= 0 ? high : 1.0 - low;
                double top = piece.SurfaceLow + stepHeight * (i + 1);
                result.Add(frame.StairBox(piece, t0, t1, 0.0, 1.0, top - stepHeight - under, top - stepHeight - under,
                    stepHeight + under, false, SolidRole.Visual, true));
            }

            double thickness = InteriorPlanner.SlabThickness;
            result.Add(frame.StairBox(piece, 0.0, 1.0, 0.0, 1.0, piece.YStart - thickness, piece.YEnd - thickness,
                thickness, true, SolidRole.Collision, false));

            AddFillet(frame, piece, result);

            double width = piece.Direction % 2 == 0 ? piece.Z1 - piece.Z0 : piece.X1 - piece.X0;
            double edge = rail / width;
            double railHeight = InteriorPlanner.RailHeightMeters * StructureUnits.PerMeter;
            result.Add(frame.StairBox(piece, 0.0, 1.0, 0.0, edge, piece.YStart, piece.YEnd, railHeight, false, SolidRole.Both, true));
            result.Add(frame.StairBox(piece, 0.0, 1.0, 1.0 - edge, 1.0, piece.YStart, piece.YEnd, railHeight, false, SolidRole.Both, true));
        }

        /// <summary>
        /// Alçak uçta, yalnızca çarpışan 15 derecelik kama: sahanlıkta FilletUnits önce başlar, merdivenin eğik
        /// yüzeyine onu kestiği yerde katılır. 30 derecelik kırığı iki ~15 derecelik kırığa böler; yukarı yürürken
        /// kapsül kırığa çarpıp hız kaybetmez. Yüzeyin en çok f × tan15 (~0.13 m) üstündedir (bir basamaktan az).
        /// </summary>
        private static void AddFillet(in Frame frame, in InteriorPiece piece, List<ConvexSolid> result)
        {
            double run = InteriorPlanner.Length(piece);
            double slope = Math.Abs((double)piece.Rise) / run;
            if (slope <= FilletSlope) return;

            double f = FilletUnits;
            double into = f * FilletSlope / (slope - FilletSlope);
            double height = (f + into) * FilletSlope;
            double low = Math.Min(piece.YStart, piece.YEnd);
            if (piece.Rise < 0) result.Add(frame.StairWedge(piece, 1.0 - into / run, 1.0 + f / run, low, height, 0.0));
            else result.Add(frame.StairWedge(piece, -f / run, into / run, low, 0.0, height));
        }

        // Bant çerçevesinden (1/16 m) dünyaya (metre).
        private readonly struct Frame
        {
            private readonly double centerX;
            private readonly double centerZ;
            private readonly double axisX;
            private readonly double axisZ;

            public Frame(double centerX, double centerZ, double axisX, double axisZ)
            {
                this.centerX = centerX;
                this.centerZ = centerZ;
                this.axisX = axisX;
                this.axisZ = axisZ;
            }

            // +X' = axis, +Z' = axis'in 90 derece saat yönü tersine dönmüşü.
            public Vec3 At(double x, double z, double y) => new Vec3(
                centerX + (x * axisX - z * axisZ) / StructureUnits.PerMeter,
                y / StructureUnits.PerMeter,
                centerZ + (x * axisZ + z * axisX) / StructureUnits.PerMeter);

            public ConvexSolid Box(
                double x0, double x1, double z0, double z1, double bottom, double height, bool isWalkable, SolidRole role,
                bool isDetail) =>
                ConvexSolid.CreateSlab(At(x0, z0, bottom), At(x0, z1, bottom), At(x1, z0, bottom), At(x1, z1, bottom),
                    height / StructureUnits.PerMeter, isWalkable, true, true, role, isDetail);

            public ConvexSolid Rail(double x0, double x1, double z0, double z1, double yStart, double yEnd) =>
                Box(x0, x1, z0, z1, yStart, InteriorPlanner.RailHeightMeters * StructureUnits.PerMeter, false,
                    SolidRole.Both, true);

            // Merdivenin [t0, t1] × [s0, s1] parçası; alt yüz ebeveyn ucunda bottomStart, çocuk ucunda bottomEnd
            // yüksekliğindedir (arada doğrusal).
            public ConvexSolid StairBox(
                in InteriorPiece piece, double t0, double t1, double s0, double s1, double bottomStart, double bottomEnd,
                double height, bool isWalkable, SolidRole role, bool isDetail)
            {
                double y0 = bottomStart + (bottomEnd - bottomStart) * t0;
                double y1 = bottomStart + (bottomEnd - bottomStart) * t1;
                Point(piece, t0, s0, out double ax, out double az);
                Point(piece, t0, s1, out double bx, out double bz);
                Point(piece, t1, s0, out double cx, out double cz);
                Point(piece, t1, s1, out double dx, out double dz);
                return ConvexSolid.CreateSlab(At(ax, az, y0), At(bx, bz, y0), At(cx, cz, y1), At(dx, dz, y1),
                    height / StructureUnits.PerMeter, isWalkable, true, true, role, isDetail);
            }

            // Merdivenin [t0, t1] parçasının altında, base yüksekliğinde tabanlı, yalnızca çarpışan kama.
            public ConvexSolid StairWedge(in InteriorPiece piece, double t0, double t1, double bottom, double h0, double h1)
            {
                Point(piece, t0, 0.0, out double ax, out double az);
                Point(piece, t0, 1.0, out double bx, out double bz);
                Point(piece, t1, 0.0, out double cx, out double cz);
                Point(piece, t1, 1.0, out double dx, out double dz);
                return ConvexSolid.CreateWedge(At(ax, az, bottom), At(bx, bz, bottom), At(cx, cz, bottom), At(dx, dz, bottom),
                    h0 / StructureUnits.PerMeter, h1 / StructureUnits.PerMeter, true, SolidRole.Collision, false);
            }

            private static void Point(in InteriorPiece piece, double t, double s, out double x, out double z)
            {
                switch (piece.Direction)
                {
                    case 0: x = piece.X0 + (piece.X1 - piece.X0) * t; z = piece.Z0 + (piece.Z1 - piece.Z0) * s; break;
                    case 2: x = piece.X1 - (piece.X1 - piece.X0) * t; z = piece.Z0 + (piece.Z1 - piece.Z0) * s; break;
                    case 1: z = piece.Z0 + (piece.Z1 - piece.Z0) * t; x = piece.X0 + (piece.X1 - piece.X0) * s; break;
                    default: z = piece.Z1 - (piece.Z1 - piece.Z0) * t; x = piece.X0 + (piece.X1 - piece.X0) * s; break;
                }
            }
        }
    }
}
