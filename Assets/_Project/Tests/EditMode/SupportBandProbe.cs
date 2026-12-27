using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Ölçüm (eşik yok): taşıyıcı ayağın iç dolgu (Catwalks) bandının plan ve katı üretim süresi, iki boy için.
    /// Bantlar arka planda üretilir; büyük kapının beklemesi bu süreye bağlıdır (DESIGN.md bölüm 19).
    /// </summary>
    public class SupportBandProbe
    {
        [Test]
        public void Olcum_AyakBandSuresi()
        {
            TestContext.WriteLine($"bant {WorldSettings.Default.InteriorBandMeters} m");
            foreach (FacilitySupportSize size in FacilitySupportRule.Default.Sizes)
            {
                var layout = new FacilitySupportLayout(size.DiameterMeters, size.Sides, size.IntervalMeters, 2, 10, 5);
                var shape = new FacilitySupportShape(layout);
                var frame = new GrowthFrame(0, 0, 0);
                var interior = (ShaftInterior)shape.Build(new ulong[] { 1 }, frame, 0, 0, 0, 0, new PortalLink[0])[0].Interior;
                for (int b = 0; b < 3; b++)
                {
                    var w = Stopwatch.StartNew();
                    InteriorBand band = interior.PlanBand(b);
                    double plan = w.Elapsed.TotalMilliseconds;
                    var solids = InteriorSolids.Create(band);
                    TestContext.WriteLine($"{layout}: bant {b}: plan {plan:F0} ms, katı {w.Elapsed.TotalMilliseconds - plan:F0} ms, {band.Pieces.Count} parça, {solids.Length} katı");
                }
            }
        }
    }
}
