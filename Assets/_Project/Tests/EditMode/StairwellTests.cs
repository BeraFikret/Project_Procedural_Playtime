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

        // M8'e kadar merdiven boşlukları oda kollarından gelirdi; artık büyüme parçasıdır. Sınıfın kendisi burada
        // doğrudan kurulur: uzunluk 8-24 m, genişlik 5-16 m, 2-8 kol, dönüklük 45°'nin katı, 1-3 alt kapı.
        private static IEnumerable<(string Site, Stairwell Well)> Wells(int count)
        {
            int made = 0;
            for (int i = 0; made < count; i++)
            {
                ulong h = Core.Hashing.WorldHash.Mix64((ulong)i * 0x9E3779B97F4A7C15UL + 12345UL);
                int length = 128 + 32 * (int)(h % 9);                  // 8-24 m, 2 m adım
                int width = 80 + 16 * (int)((h >> 8) % 12);            // 5-16 m, 1 m adım
                if (width > length || !Stairwell.AreValid(length, width)) continue;

                int flights = 2 + (int)((h >> 16) % 7);
                var doors = new List<int> { 0 };
                for (int landing = 2; landing <= flights && doors.Count < 4; landing += 1 + (int)((h >> (24 + landing)) % 2))
                {
                    doors.Add(landing);
                }

                int yaw = 45 * (int)((h >> 40) % 8);
                Stairwell well;
                try
                {
                    well = new Stairwell(h | (1UL << 63), (int)(h >> 44) % 200 - 100.0, (int)(h >> 52) % 200 - 100.0, yaw,
                        length, width, -16 * (int)((h >> 32) % 64), flights, ((h >> 60) & 1) == 1, doors);
                }
                catch (System.ArgumentException)
                {
                    // Dikeyde birbirine çok yakın kapılar geçersiz birleşimdir (sınıf reddeder); üretici atlar.
                    continue;
                }

                made++;
                yield return ($"boşluk {made} ({length / 16.0}x{width / 16.0} m, {flights} kol, yaw {yaw})", well);
            }
        }

        [Test]
        public void Stairwells_HaveTheAgreedSizes_AndAPortalForEveryDoor()
        {
            int wells = 0, doors = 0;
            double depth = 0.0;
            foreach ((string site, Stairwell well) in Wells(60))
            {
                wells++;
                doors += well.DoorLandings.Count;
                double meters = (well.TopY - well.FloorY) / 16.0;
                depth += meters;
                Assert.That(well.Width / 16.0, Is.InRange(5.0, 16.0), site);
                Assert.That(well.Length / 16.0, Is.InRange(well.Width / 16.0, 24.0), site);
                Assert.That(well.FloorY, Is.EqualTo(well.TopY - well.Flights * well.Rise), site);

                // Her kapının bir portalı var, numarası PortalSlots'ta; fazladan kapı yok.
                StructureCell cell = well.ToCell(null);
                var slots = new HashSet<int>();
                foreach (CellPortal portal in cell.Portals)
                {
                    Assert.That(portal.Kind, Is.EqualTo(EdgeState.Door), site);
                    slots.Add(portal.Slot);
                }

                for (int i = 0; i < well.DoorLandings.Count; i++)
                {
                    Assert.That(slots.Contains(well.PortalSlots[i]), $"{site}: kapı {i} portalsız");
                }

                Assert.That(cell.Portals.Count, Is.EqualTo(well.DoorLandings.Count), $"{site}: fazladan kapı yok");
            }

            TestContext.WriteLine($"{wells} merdiven boşluğu, {doors} kapı, ortalama derinlik {depth / Math.Max(1, wells):F0} m");
        }

        [Test]
        public void Zigzag_IsWalkable_WithinSlope_AndHasHeadroom()
        {
            int checkedWells = 0;
            foreach ((string site, Stairwell well) in Wells(40))
            {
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
            foreach ((string site, Stairwell well) in Wells(20))
            {
                var footprint = new RoomFootprint();
                footprint.Compute(well.Rooms[0]);
                Vec3 along = footprint.Inner[1] - footprint.Inner[0];
                Vec3 across = footprint.Inner[3] - footprint.Inner[0];
                Assert.That(Math.Sqrt(Vec3.Dot(along, along)) * 16, Is.EqualTo(well.Length).Within(1e-3), $"{site}");
                Assert.That(Math.Sqrt(Vec3.Dot(across, across)) * 16, Is.EqualTo(well.Width).Within(1e-3), $"{site}");
                // Köşeler 1/65536 m'ye oturtulur: yön ancak o kadar kesin.
                Assert.That(across.X, Is.EqualTo(-well.AxisZ * well.Width / 16.0).Within(1e-4), "+b, +a'nın saat yönü tersine dönmüşü");
                Assert.That(across.Z, Is.EqualTo(well.AxisX * well.Width / 16.0).Within(1e-4));

                // Giriş kapısı batı kenarında.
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
            foreach ((string site, Stairwell well) in Wells(40))
            {
                if (well.Flights < 6 || well.DoorLandings.Count < 2) continue;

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
