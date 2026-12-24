using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Şaft duvarına yapışık tek, monoton sarmal rampayı planlar. İstenen her portalda tam o yükseklikte düz
    /// bir iniş platformu bırakır; aradaki kenarlara inişi eşit dağıtır (eğim en çok 20 derece; yetmezse
    /// araya tam tur eklenir). Son portaldan sonra M4b ritmiyle (kat başına eğimli kenarlar + platform)
    /// zemine iner. Tek portallı plan M4b'nin sabit rampasıyla birebir aynıdır.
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

            int next = sorted[0].Edge;
            void Add(double startY, double endY, bool isLanding)
            {
                output.Add(new RampSegment(
                    next, startY / StructureUnits.PerMeter, endY / StructureUnits.PerMeter, isLanding));
                next = spec.NextEdge(next);
            }

            // Portallar arası: inişi kenarlara eşit dağıt; kenar yetmezse tam tur ekle.
            int y = sorted[0].Y;
            Add(y, y, true);
            for (int i = 1; i < sorted.Length; i++)
            {
                RampPortal portal = sorted[i];
                int drop = y - portal.Y;
                int needed = drop > 0 ? spec.SlopedEdgesFor(drop) : 0;
                int count = spec.StepsBetween(next, portal.Edge);
                while (count < needed) count += spec.Sides;

                for (int k = 0; k < count; k++)
                {
                    Add(y - drop * k / (double)count, y - drop * (k + 1) / (double)count, false);
                }

                y = portal.Y;
                Add(y, y, true);
            }

            // Son portaldan zemine M4b ritmi; son katın inişi zemine kadar olan kısa parçadır.
            while (y > spec.FloorY)
            {
                int rise = Math.Min(spec.LevelRise, y - spec.FloorY);
                int count = spec.SlopedEdgesFor(rise);
                for (int k = 0; k < count; k++)
                {
                    Add(y - rise * k / (double)count, y - rise * (k + 1) / (double)count, false);
                }

                y -= rise;
                if (y > spec.FloorY) Add(y, y, true);
            }

            error = CheckClearance(spec, output);
            if (error == null) return true;

            output.Clear();
            return false;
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
            for (int i = 0; i + spec.Sides < segments.Count; i++)
            {
                RampSegment upper = segments[i];
                RampSegment lower = segments[i + spec.Sides];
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
