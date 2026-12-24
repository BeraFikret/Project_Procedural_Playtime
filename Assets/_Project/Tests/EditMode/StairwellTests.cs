using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class StairwellTests
    {
        private static readonly WorldSettings Settings = WorldSettings.Default;

        private static IEnumerable<(Site Site, StairwellChain Chain)> Chains(int radius)
        {
            foreach (SiteCoord coord in SiteTestKit.Square(radius))
            {
                Site site = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                foreach (StairwellChain chain in site.Stairwells) yield return (site, chain);
            }
        }

        [Test]
        public void Stairwells_HaveTheAgreedSizes_AndEveryDoorIsLinked()
        {
            int wells = 0, branches = 0;
            double depth = 0.0;
            foreach ((Site site, StairwellChain chain) in Chains(3))
            {
                Stairwell well = chain.Stairwell;
                wells++;
                branches += chain.BranchRooms.Count;
                double meters = (well.TopY - well.FloorY) / 16.0;
                depth += meters;
                Assert.That(well.Width / 16.0, Is.InRange(8.0, 16.0), $"{site}");
                Assert.That(well.Length / 16.0, Is.InRange(well.Width / 16.0, 24.0), $"{site}");
                Assert.That(meters, Is.InRange(20.0, 120.0 + well.Rise / 16.0), $"{site}: 20-120 m derin");
                Assert.That(chain.BranchRooms.Count, Is.InRange(0, 3));
                Assert.That(well.DoorLandings.Count, Is.EqualTo(chain.BranchRooms.Count + 1));
                Assert.That(chain.Corridor.FloorY, Is.EqualTo(well.TopY), "giriş koridoru en üst sahanlık hizasında");

                // Kol koridoru ve odası kapının sahanlığı hizasında; her kapının bir bağlantısı var.
                Assert.That(site.TryGetCell(well.Id, out StructureCell cell), $"{site}: boşluğun hücresi yok");
                var slots = new HashSet<int>();
                foreach (CellPortal portal in cell.Portals)
                {
                    Assert.That(portal.HasLink, $"{site}: boşluğun {portal.Slot} kapısı bağlantısız");
                    slots.Add(portal.Slot);
                }

                for (int i = 0; i < well.DoorLandings.Count; i++)
                {
                    Assert.That(slots.Contains(well.PortalSlots[i]), $"{site}: kapı {i} bağlantısız");
                    if (i == 0) continue;
                    int y = well.LandingY(well.DoorLandings[i]);
                    Assert.That((chain.BranchCorridors[i - 1].FloorY, chain.BranchRooms[i - 1].FloorY), Is.EqualTo((y, y)));
                }

                Assert.That(cell.Portals.Count, Is.EqualTo(well.DoorLandings.Count), $"{site}: fazladan kapı yok");
            }

            TestContext.WriteLine($"{wells} merdiven boşluğu, {branches} kol, ortalama derinlik {depth / Math.Max(1, wells):F0} m");
            Assert.That(wells, Is.GreaterThan(20));
            Assert.That(branches, Is.GreaterThan(wells / 2));
        }

        [Test]
        public void Zigzag_IsWalkable_WithinSlope_AndHasHeadroom()
        {
            int checkedWells = 0;
            foreach ((Site site, StairwellChain chain) in Chains(2))
            {
                Stairwell well = chain.Stairwell;
                checkedWells++;
                int walkable = 0, flights = 0;
                foreach (InteriorPiece p in well.Pieces)
                {
                    if (p.IsWalkable) walkable++;
                    if (p.Kind != InteriorPieceKind.Stair) continue;

                    flights++;
                    double angle = Math.Atan2(Math.Abs(p.Rise), InteriorPlanner.Length(p)) * 180.0 / Math.PI;
                    Assert.That(angle, Is.LessThanOrEqualTo(32.0), $"{site}: {p}");
                    Assert.That(p.Rise, Is.EqualTo(-well.Rise), "her kol bir kat iner");
                }

                Assert.That(flights, Is.EqualTo(well.Flights));
                Assert.That(InteriorProbe.CountReachable(well.Pieces, well.Openings, 0), Is.EqualTo(walkable), $"{site}: zikzak kopuk");
                Assert.That(InteriorProbe.FindHeadroomProblem(well.Pieces), Is.Null, $"{site}");

                // Son kol zemine iner.
                InteriorPiece last = well.Pieces[0];
                foreach (InteriorPiece p in well.Pieces) if (p.Kind == InteriorPieceKind.Stair) last = p;
                Assert.That(last.YEnd, Is.EqualTo(well.FloorY));

                // Zeminde: ya üstünde 2.5 m boşluk var ya da kaide doludur.
                for (int a = 4; a < well.Length; a += 8)
                {
                    for (int b = 4; b < well.Width; b += 8)
                    {
                        bool filled = false;
                        double clearance = double.MaxValue;
                        foreach (InteriorPiece p in well.Pieces)
                        {
                            if (a <= p.X0 || a >= p.X1 || b <= p.Z0 || b >= p.Z1) continue;
                            if (p.Kind == InteriorPieceKind.Plinth) filled = true;
                            InteriorProbe.OccupiedAt(p, a, b, out double low, out _);
                            clearance = Math.Min(clearance, low - well.FloorY);
                        }

                        if (!filled) Assert.That(clearance, Is.GreaterThanOrEqualTo(InteriorPlanner.Headroom), $"{site}: zemin ({a}, {b})");
                    }
                }

                // Kapı önü: sahanlık derinliği boyunca kapı genişliğinde 2.4 m yükseklik boş.
                for (int i = 0; i < well.DoorLandings.Count; i++)
                {
                    int landing = well.DoorLandings[i];
                    int y = well.LandingY(landing);
                    bool west = Stairwell.LandingEdge(landing) == Stairwell.West;
                    double a = west ? 1 : well.Length - 1;
                    for (double b = well.Width / 2.0 - 14; b <= well.Width / 2.0 + 14; b += 7)
                    {
                        foreach (InteriorPiece p in well.Pieces)
                        {
                            if (a <= p.X0 || a >= p.X1 || b <= p.Z0 || b >= p.Z1) continue;
                            InteriorProbe.OccupiedAt(p, a, b, out double low, out double high);
                            bool clear = high <= y || low >= y + PrismRoom.DoorHeightMeters * 16;
                            if (p.Kind != InteriorPieceKind.Plinth && p.YStart == y) continue; // kapının kendi sahanlığı
                            Assert.That(clear, $"{site}: kapı {i} önünde {p}");
                        }
                    }
                }
            }

            Assert.That(checkedWells, Is.GreaterThan(5));
        }

        [Test]
        public void LocalFrame_MatchesTheBuiltTube()
        {
            foreach ((Site site, StairwellChain chain) in Chains(1))
            {
                Stairwell well = chain.Stairwell;
                var footprint = new RoomFootprint();
                footprint.Compute(well.Rooms[0]);
                Vec3 along = footprint.Inner[1] - footprint.Inner[0];
                Vec3 across = footprint.Inner[3] - footprint.Inner[0];
                Assert.That(Math.Sqrt(Vec3.Dot(along, along)) * 16, Is.EqualTo(well.Length).Within(1e-3), $"{site}");
                Assert.That(Math.Sqrt(Vec3.Dot(across, across)) * 16, Is.EqualTo(well.Width).Within(1e-3), $"{site}");
                // Köşeler 1/65536 m'ye oturtulur: yön ancak o kadar kesin.
                Assert.That(across.X, Is.EqualTo(-well.AxisZ * well.Width / 16.0).Within(1e-4), "+b, +a'nın saat yönü tersine dönmüşü");
                Assert.That(across.Z, Is.EqualTo(well.AxisX * well.Width / 16.0).Within(1e-4));

                // Giriş kapısı batı kenarında, koridorun doğu ucu oraya değer.
                Assert.That(well.Rooms[0].GetEdge(Stairwell.West), Is.EqualTo(EdgeState.Door));
                foreach (PrismRoom room in well.Rooms)
                {
                    Assert.That(room.YawDegrees % 45, Is.Zero);
                    Assert.That(room.HasCeiling, Is.EqualTo(room.FloorY + room.Height == well.TopY + Stairwell.TopClearance));
                }
            }
        }

        [Test]
        public void Ascii_ZigzagSection()
        {
            foreach ((Site site, StairwellChain chain) in Chains(2))
            {
                Stairwell well = chain.Stairwell;
                if (well.Flights < 6 || chain.BranchRooms.Count == 0) continue;

                int bottom = Math.Max(well.FloorY, well.TopY - 6 * well.Rise - 16);
                TestContext.WriteLine($"{site}: merdiven boşluğu {well.Length / 16.0}x{well.Width / 16.0} m, kat {well.Rise / 16.0} m, " +
                                      $"{well.Flights} kol, kapılar sahanlık {string.Join(", ", well.DoorLandings)}; yandan (uzun eksen yatay 0.5 m, " +
                                      "dikey 0.5 m): = sahanlık, / \\ kol, % kaide");
                TestContext.WriteLine(InteriorProbe.SectionView(well.Pieces, 0, well.Length, bottom, well.TopY + 16, 8, 8));
                TestContext.WriteLine("Dip:");
                TestContext.WriteLine(InteriorProbe.SectionView(well.Pieces, 0, well.Length, well.FloorY - 8, well.FloorY + 4 * well.Rise, 8, 8));
                return;
            }

            Assert.Fail("Çizilecek merdiven boşluğu bulunamadı.");
        }
    }
}
