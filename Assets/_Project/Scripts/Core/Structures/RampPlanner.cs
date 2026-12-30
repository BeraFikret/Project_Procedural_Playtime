using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Şaft duvarına yapışık tek, monoton sarmal rampayı planlar. İstenen her portalda tam o yükseklikte düz
    /// bir iniş platformu bırakır. İki portal arası parçalara bölünür, aralarına düz ara sahanlık girer (şaft
    /// içi dolgu bunlara bağlanır): parçalar en çok LevelRise (14 m) olur, ama ara sahanlık eğimi M4b ritminin
    /// (14 m / 4 kenar) üstüne çıkaracaksa daha az sahanlık konur. Eğimli kenarlar parçalara eşit dağılır,
    /// eğim en çok 20 derecedir. Son portaldan sonra M4b ritmiyle zemine iner. Tek portallı plan
    /// M4b'nin sabit rampasıyla birebir aynıdır. Dikdörtgen şaftta köşeler hep düzdür (sahanlık sayılmaz).
    /// Tabansız şaftta (ShaftSpec.HasFloor false) rampa son portalın sahanlığında biter.
    /// <para>
    /// Kararlar tamsayıdır: kenar sayıları SlopedEdgesFor'dan gelir. Tur arası boşluk denetimi yalnızca
    /// tamsayı oranlarından gelen double'larla yapılır (trigonometri yok).
    /// </para>
    /// </summary>
    public static class RampPlanner
    {
        /// <summary>Bir turun rampası ile altındaki tur arasındaki en az net boşluk (metre).</summary>
        public const double MinTurnClearanceMeters = 4.0;

        // Yuvarlama payı (metre).
        private const double Tolerance = 1e-9;

        /// <summary>Planı döndürür; talep karşılanamıyorsa ArgumentException atar.</summary>
        public static RampSegment[] Plan(ShaftSpec spec, IReadOnlyList<RampPortal> portals)
        {
            var result = new List<RampSegment>();
            if (!TryPlan(spec, portals, result, out string error)) throw new ArgumentException(error, nameof(portals));
            return result.ToArray();
        }

        /// <summary>
        /// output'u temizleyip yukarıdan aşağıya dilimlerle doldurur. Talep karşılanamıyorsa false döner,
        /// output boş kalır ve error nedenini söyler.
        /// </summary>
        public static bool TryPlan(
            ShaftSpec spec, IReadOnlyList<RampPortal> portals, List<RampSegment> output, out string error)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (portals == null) throw new ArgumentNullException(nameof(portals));
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            error = Validate(spec, portals, out RampPortal[] sorted);
            if (error != null) return false;

            int next = spec.PathEdgeOfRoomEdge(sorted[0].Edge);
            void Add(double startY, double endY, bool isLanding)
            {
                output.Add(new RampSegment(
                    next, startY / StructureUnits.PerMeter, endY / StructureUnits.PerMeter, isLanding));
                next = spec.NextEdge(next);
            }

            // count eğimli kenarla from'dan to'ya iner; dikdörtgenin köşeleri araya düz girer.
            void AddSloped(int from, int to, int count)
            {
                int drop = from - to;
                for (int k = 0; k < count;)
                {
                    if (spec.IsCornerPathEdge(next))
                    {
                        Add(from - drop * k / (double)count, from - drop * k / (double)count, false);
                        continue;
                    }

                    Add(from - drop * k / (double)count, from - drop * (k + 1) / (double)count, false);
                    k++;
                }
            }

            // Ara sahanlık bir koldadır (köşe değil): şaft içi dolgu ona bağlanır.
            void AddLanding(int at)
            {
                while (spec.IsCornerPathEdge(next)) Add(at, at, false);
                Add(at, at, true);
            }

            // Portallar arası: parça sayısı ve toplam eğimli kenar ChoosePieces'tan; kenarlar parçalara eşit dağılır.
            int y = sorted[0].Y;
            Add(y, y, true);
            for (int i = 1; i < sorted.Length; i++)
            {
                RampPortal portal = sorted[i];
                int target = spec.PathEdgeOfRoomEdge(portal.Edge);
                int drop = y - portal.Y;
                ChoosePieces(spec, next, y, portal.Y, target, out int pieces, out int extra);
                for (int j = 0; j < pieces; j++)
                {
                    int from = y - (int)((long)drop * j / pieces);
                    int to = y - (int)((long)drop * (j + 1) / pieces);
                    AddSloped(from, to, PieceEdges(spec, drop, pieces, extra, j));
                    if (j < pieces - 1) AddLanding(to);
                }

                // Kalan yalnızca köşeler (dikdörtgen) ya da aynı yükseklikteki kapıya giden düz kenarlardır.
                while (next != target)
                {
                    if (drop > 0 && !spec.IsCornerPathEdge(next)) throw new InvalidOperationException("Rampa kapının kenarına varamıyor.");
                    Add(portal.Y, portal.Y, false);
                }
                y = portal.Y;
                Add(y, y, true);
            }

            // Son portaldan zemine M4b ritmi; son katın inişi zemine kadar olan kısa parçadır. Tabansız şaftta rampa
            // en alttaki portalın sahanlığında biter.
            while (spec.HasFloor && y > spec.FloorY)
            {
                int rise = Math.Min(spec.LevelRise, y - spec.FloorY);
                AddSloped(y, y - rise, spec.SlopedEdgesFor(rise));
                y -= rise;
                if (y > spec.FloorY) AddLanding(y);
            }

            error = CheckClearance(spec, output);
            if (error == null) return true;

            output.Clear();
            return false;
        }

        /// <summary>
        /// İki portal arası: parça sayısı (ara sahanlık = parça - 1) ve fazla kenar (her parçanın 20 derecelik en
        /// azının üstüne eşit dağıtılan). En çok ceil(iniş / LevelRise) parçadan başlanır; her parça sayısı için
        /// yolun kapının kenarına vardığı en küçük fazla bulunur. Eğim M4b ritmini aşmayan ilk (en çok sahanlıklı)
        /// seçenek alınır; hiçbiri olmazsa tek parça (sahanlıksız) en yumuşak seçenektir.
        /// </summary>
        private static void ChoosePieces(ShaftSpec spec, int start, int fromY, int toY, int target, out int pieces, out int extra)
        {
            int drop = fromY - toY;
            if (drop <= 0)
            {
                pieces = 1;
                extra = 0;
                return;
            }

            for (pieces = (drop + spec.LevelRise - 1) / spec.LevelRise; pieces > 1; pieces--)
            {
                extra = ExtraEdges(spec, start, drop, pieces, target);
                if (IsWithinRhythm(spec, drop, pieces, extra)) return;
            }

            pieces = 1;
            extra = ExtraEdges(spec, start, drop, 1, target);
        }

        // j. parçanın eğimli kenarı: kendi en azı (20 derece, SlopedEdgesFor) artı fazlanın eşit payı.
        private static int PieceEdges(ShaftSpec spec, int drop, int pieces, int extra, int j)
        {
            int share = (int)((long)extra * (j + 1) / pieces - (long)extra * j / pieces);
            int piece = PieceDrop(drop, pieces, j);
            return (piece > 0 ? spec.SlopedEdgesFor(piece) : 0) + share;
        }

        // j. parçanın inişi (tamsayı, eşit bölme).
        private static int PieceDrop(int drop, int pieces, int j) =>
            (int)((long)drop * (j + 1) / pieces - (long)drop * j / pieces);

        // Her parçanın kenar başına inişi, M4b katının (LevelRise / SlopedEdgesFor(LevelRise)) kadar ya da azı mı?
        private static bool IsWithinRhythm(ShaftSpec spec, int drop, int pieces, int extra)
        {
            long rhythmEdges = spec.SlopedEdgesFor(spec.LevelRise);
            for (int j = 0; j < pieces; j++)
            {
                if (PieceDrop(drop, pieces, j) * rhythmEdges > (long)spec.LevelRise * PieceEdges(spec, drop, pieces, extra, j)) return false;
            }

            return true;
        }

        /// <summary>
        /// Yolun kapının kenarına varması için gereken en küçük fazla kenar. Eğimli kenarlar ve ara sahanlıklar
        /// birer kol (çokgende kenar, dikdörtgende köşe olmayan yol kenarı) harcar; köşeler araya kendiliğinden
        /// girer. Yani varış kolu = başlangıç kolu + (eğimli toplam + parça - 1), kol sayısına göre modüler.
        /// </summary>
        private static int ExtraEdges(ShaftSpec spec, int start, int drop, int pieces, int target)
        {
            int least = 0;
            for (int j = 0; j < pieces; j++)
            {
                int piece = PieceDrop(drop, pieces, j);
                if (piece > 0) least += spec.SlopedEdgesFor(piece);
            }

            bool rectangle = spec.Form == ShaftForm.Rectangle;
            int arms = rectangle ? spec.PathEdgeCount / 2 : spec.PathEdgeCount;
            int first = spec.IsCornerPathEdge(start) ? spec.NextEdge(start) : start;
            int steps = spec.StepsBetween(first, target) / (rectangle ? 2 : 1);
            int consumed = least + pieces - 1;
            return ((steps - consumed) % arms + arms) % arms;
        }

        // Yükseğe göre sıralar ve talebi denetler; sorun yoksa null.
        private static string Validate(ShaftSpec spec, IReadOnlyList<RampPortal> portals, out RampPortal[] sorted)
        {
            sorted = null;
            if (portals.Count == 0) return "En az bir portal gerekir.";

            sorted = new RampPortal[portals.Count];
            for (int i = 0; i < portals.Count; i++)
            {
                RampPortal portal = portals[i];
                if (portal.Edge < 0 || portal.Edge >= spec.Sides) return $"{portal}: böyle bir kenar yok.";
                if (portal.Y <= spec.FloorY || portal.Y >= spec.TopY)
                {
                    return $"{portal}: platform zeminle duvar üstü arasında olmalı.";
                }

                sorted[i] = portal;
            }

            // Önce yüksek olan; eşitlikte küçük kenar. Sıralama tamdır, sonuç girdinin sırasına bağlı değildir.
            Array.Sort(sorted, (a, b) => a.Y != b.Y ? b.Y.CompareTo(a.Y) : a.Edge.CompareTo(b.Edge));
            for (int i = 1; i < sorted.Length; i++)
            {
                if (sorted[i].Edge == sorted[i - 1].Edge && sorted[i].Y == sorted[i - 1].Y)
                {
                    return $"{sorted[i]}: aynı portal iki kez istendi.";
                }
            }

            return null;
        }

        // Aynı kenardan bir tur sonra geçen dilim, en az boşluk + rampa kalınlığı kadar aşağıda olmalı.
        private static string CheckClearance(ShaftSpec spec, List<RampSegment> segments)
        {
            double needed = MinTurnClearanceMeters + StructureUnits.CentimetersToMeters(spec.RampThicknessCentimeters);
            int turn = spec.PathEdgeCount;
            for (int i = 0; i + turn < segments.Count; i++)
            {
                RampSegment upper = segments[i];
                RampSegment lower = segments[i + turn];
                if (upper.StartY - lower.StartY < needed - Tolerance || upper.EndY - lower.EndY < needed - Tolerance)
                {
                    return $"Kenar {upper.Edge}: y {upper.StartY:F2} ile bir tur altı {lower.StartY:F2} arası " +
                           $"{needed:F1} m'den az; aynı kenarda ya da bir turda çok yakın portallar.";
                }
            }

            return null;
        }
    }
}
