using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Sahanlık kapıları (M8): dev şaftta ortalama ~28 m, orta şaftta ~14 m inişte bir kapı (dikey). Rapor için iki
    /// kapı arasındaki ortalama YÜRÜME mesafesi (rampa boyunca) şaft boyuna göre yazılır.
    /// </summary>
    public sealed class LandingLayerTests
    {
        private const int Range = 3;

        [Test]
        public void ShaftDoors_AverageTheirVerticalSpacing_AndReportTheWalkingDistance()
        {
            var source = new SiteStructureSource();
            var vertical = new Dictionary<ShaftSize, List<double>>();
            var walking = new Dictionary<string, List<double>>();
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                Shaft shaft = site.Shaft;

                // Kapılı sahanlıklar: şaft hücresindeki kapıların eşik yükseklikleri (rampa dönüş sahanlıkları sayılmaz).
                var doorYs = new HashSet<int>();
                foreach (CellPortal portal in site.ShaftCell.Portals)
                {
                    if (portal.Kind == EdgeState.Door) doorYs.Add(portal.Socket.Y);
                }

                double half = StructureUnits.ToMeters(shaft.Spec.RampWidth) * 0.5;
                double walked = 0.0;
                double lastY = double.NaN;
                for (int i = 0; i < shaft.Segments.Count; i++)
                {
                    RampSegment segment = shaft.Segments[i];
                    if (segment.IsLanding && doorYs.Contains((int)Math.Round(segment.StartY * 16.0)))
                    {
                        if (!double.IsNaN(lastY))
                        {
                            Add(vertical, site.Shape.Size, lastY - segment.StartY);
                            Add(walking, $"{site.Shape.Size} {Bucket(site.Shape.DepthMeters)}", walked);
                        }

                        lastY = segment.StartY;
                        walked = 0.0;
                        continue;
                    }

                    // Dikdörtgenin köşe sahanlığı: rampa genişliği kadar kare (ortasından dönülür).
                    double xz = 2.0 * half;
                    if (!shaft.Spec.IsCornerPathEdge(segment.Edge))
                    {
                        shaft.GetSegmentLine(i, half, out Vec3 a, out Vec3 b);
                        xz = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                    }

                    double dy = segment.StartY - segment.EndY;
                    walked += Math.Sqrt(xz * xz + dy * dy);
                }
            }

            foreach (KeyValuePair<ShaftSize, List<double>> pair in vertical)
            {
                TestContext.WriteLine($"{pair.Key}: {pair.Value.Count} aralık, ortalama dikey {pair.Value.Average():F1} m " +
                                      $"(en az {pair.Value.Min():F1}, en çok {pair.Value.Max():F1})");
            }

            foreach (KeyValuePair<string, List<double>> pair in walking.OrderBy(p => p.Key))
            {
                TestContext.WriteLine($"  yürüme {pair.Key}: {pair.Value.Count} aralık, ortalama {pair.Value.Average():F0} m");
            }

            // Ortalama, istenen aralığın etrafında: sığmayan yerde aralık açılır (ortalama büyür), daralmaz.
            WorldSettings settings = source.Settings;
            Assert.That(vertical[ShaftSize.Giant].Average(), Is.InRange(settings.GiantShaftDoorSpacingMeters * 0.8, settings.GiantShaftDoorSpacingMeters * 1.6));
            Assert.That(vertical[ShaftSize.Medium].Average(), Is.InRange(settings.MediumShaftDoorSpacingMeters * 0.8, settings.MediumShaftDoorSpacingMeters * 1.6));
        }

        private static string Bucket(double depth) =>
            depth < 300 ? "< 300 m" : depth < 1000 ? "300-1000 m" : depth < 2000 ? "1000-2000 m" : "≥ 2000 m";

        private static void Add<T>(Dictionary<T, List<double>> map, T key, double value)
        {
            if (!map.TryGetValue(key, out List<double> list)) map[key] = list = new List<double>();
            list.Add(value);
        }
    }
}
