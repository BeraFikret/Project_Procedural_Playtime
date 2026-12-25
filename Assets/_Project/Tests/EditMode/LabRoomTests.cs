using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>M6b aşama B: iki katlı odalar, izleme galerisi ve adlandırılmış mobilya yuvaları.</summary>
    public class LabRoomTests
    {
        [Test]
        public void TallRooms_FaceAGalleryAbove_AndNothingOverlapsTheirUpperHalf()
        {
            var source = new SiteStructureSource();
            int tall = 0, pairs = 0, floors = 0, rooms = 0, withGallery = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(2))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (LabBlock block in site.LabBlocks)
                {
                    for (int f = 0; f < block.FloorCount; f++)
                    {
                        foreach (StructureCell cell in block.GetFloor(f).Cells) rooms += cell.Kind == CellKind.Lab ? 1 : 0;
                    }

                    for (int f = 0; f + 1 < block.FloorCount; f++)
                    {
                        floors++;
                        if (!block.IsTallPair(f)) continue;

                        pairs++;
                        LabFloor upper = block.GetFloor(f), lower = block.GetFloor(f + 1);
                        foreach (StructureCell cell in lower.Cells)
                        {
                            if (cell.Rooms[0].Height != LabBlock.TallRoomHeight) continue;

                            tall++;
                            int windows = 0;
                            for (int p = 0; p < cell.Portals.Count; p++)
                            {
                                CellPortal portal = cell.Portals[p];
                                if (portal.Kind != EdgeState.Window) continue;

                                windows++;
                                CellPortal back = SiteTestKit.Partner(source, SiteTestKit.Seed, cell, p, out StructureCell gallery);
                                SiteTestKit.AssertAligned(cell, portal, gallery, back);
                                Assert.That(block.TryDescribe(gallery.Id, out _, out LabRoomType kind) && kind == block.Catalog.GalleryRoom,
                                    $"{block} kat {f}: galeri izleme odası değil");
                                Assert.That(gallery.Rooms[0].FloorY, Is.EqualTo(block.FloorY(f)), "galeri üst katta");
                            }

                            Assert.That(windows, Is.LessThanOrEqualTo(1), $"{block} kat {f + 1}: {cell} galeri penceresi");
                            withGallery += windows;

                            // Üst kattaki hiçbir hücre iki katlı odanın üst yarısına girmez.
                            Vec3[] polygon = SiteTestKit.OuterPolygon(cell);
                            foreach (StructureCell other in upper.Cells)
                            {
                                if (!other.Bounds.TouchesRegion(cell.Bounds)) continue;
                                Assert.That(SiteTestKit.Separation(polygon, SiteTestKit.OuterPolygon(other)), Is.GreaterThan(-1e-6),
                                    $"{block}: {cell} ile üst kattaki {other} çakışıyor");
                            }
                        }
                    }
                }
            }

            double share = 100.0 * tall / Math.Max(1, rooms);
            TestContext.Out.WriteLine($"{floors} kat çifti adayı, {pairs} iki katlı çift, {tall} iki katlı oda / {rooms} oda " +
                $"({share:F1}%), galerili {withGallery}");
            // Plan (kullanıcı kararı 4): odaların ~%15'i iki katlı.
            Assert.That(share, Is.InRange(10.0, 20.0), "iki katlı oda oranı");
            Assert.That(withGallery, Is.GreaterThan(tall / 5), "iki katlı odaların bir kısmı galeriye bakar");
        }

        [Test]
        public void Furniture_StaysInsideItsRoom_KeepsTheDoorClear_AndDoesNotOverlap()
        {
            var source = new SiteStructureSource();
            var byName = new Dictionary<string, int>();
            int rooms = 0, furnished = 0, slots = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (LabBlock block in site.LabBlocks)
                {
                    for (int f = 0; f < block.FloorCount; f++)
                    {
                        LabFloor floor = block.GetFloor(f);
                        var perCell = floor.Furniture.GroupBy(s => s.CellId).ToDictionary(g => g.Key, g => g.ToList());
                        foreach (StructureCell cell in floor.Cells)
                        {
                            if (cell.Kind != CellKind.Lab) continue;

                            rooms++;
                            if (!perCell.TryGetValue(cell.Id, out List<FurnitureSlot> list)) continue;

                            furnished++;
                            PrismRoom room = cell.Rooms[0];
                            double hx = room.HalfWidthMeters, hz = StructureUnits.ToMeters(room.HalfDepth);
                            double cx = room.CenterXMeters, cz = room.CenterZMeters;
                            int front = room.GetEdge(2) == EdgeState.Door ? 2 : 0;
                            for (int i = 0; i < list.Count; i++)
                            {
                                FurnitureSlot slot = list[i];
                                slots++;
                                byName[slot.Name] = byName.TryGetValue(slot.Name, out int n) ? n + 1 : 1;
                                Assert.That(LabCatalog.Default.FurnitureNames, Does.Contain(slot.Name));
                                Assert.That(slot.Height, Is.LessThan(room.HeightMeters));
                                Assert.That(slot.Center.Y, Is.EqualTo(room.FloorYMeters).Within(1e-9));

                                double x0 = slot.Center.X - slot.SizeX / 2, x1 = slot.Center.X + slot.SizeX / 2;
                                double z0 = slot.Center.Z - slot.SizeZ / 2, z1 = slot.Center.Z + slot.SizeZ / 2;
                                string label = $"{block} kat {f} {cell}: {slot}";
                                Assert.That(x0 >= cx - hx + 0.1 && x1 <= cx + hx - 0.1 && z0 >= cz - hz + 0.1 && z1 <= cz + hz - 0.1,
                                    $"{label} odanın dışında");

                                // Kapı önündeki şerit boş.
                                double clear = LabFurniturePlanner.DoorClearance / 100.0;
                                if (front == 2) Assert.That(z1, Is.LessThanOrEqualTo(cz + hz - clear + 1e-9), $"{label} kapı önünde");
                                else Assert.That(z0, Is.GreaterThanOrEqualTo(cz - hz + clear - 1e-9), $"{label} kapı önünde");

                                // Gri kutu yuvayla aynı yerde.
                                Aabb box = cell.Solids[slot.SolidIndex].Bounds;
                                Assert.That(box.Min.X, Is.EqualTo(x0).Within(1e-6), label);
                                Assert.That(box.Max.Z, Is.EqualTo(z1).Within(1e-6), label);
                                Assert.That(box.Max.Y - box.Min.Y, Is.EqualTo(slot.Height).Within(1e-6), label);

                                // Kapılı yan duvarın (süit) önü boş: duvardan 1.3 m içeri, kapının iki yanında 0.9 m.
                                for (int side = 1; side <= 3; side += 2)
                                {
                                    if (room.GetEdge(side) != EdgeState.Door) continue;

                                    double wall = side == 1 ? cx + hx : cx - hx;
                                    bool clearOfWall = side == 1 ? x1 <= wall - clear + 1e-9 : x0 >= wall + clear - 1e-9;
                                    bool besideDoor = z1 <= cz - 0.9 + 1e-9 || z0 >= cz + 0.9 - 1e-9;
                                    Assert.That(clearOfWall || besideDoor, $"{label} yan kapının önünde");
                                }

                                for (int j = i + 1; j < list.Count; j++)
                                {
                                    FurnitureSlot other = list[j];
                                    bool apart = Math.Abs(slot.Center.X - other.Center.X) >= (slot.SizeX + other.SizeX) / 2 - 1e-6 ||
                                                 Math.Abs(slot.Center.Z - other.Center.Z) >= (slot.SizeZ + other.SizeZ) / 2 - 1e-6;
                                    Assert.That(apart, $"{label} ile {other} çakışıyor");
                                }
                            }
                        }
                    }
                }
            }

            var text = new StringBuilder($"{rooms} oda, mobilyalı {furnished} ({100.0 * furnished / Math.Max(1, rooms):F1}%), {slots} yuva:");
            foreach (KeyValuePair<string, int> pair in byName.OrderByDescending(p => p.Value)) text.Append($" {pair.Key} {pair.Value}");
            TestContext.Out.WriteLine(text.ToString());
            Assert.That(furnished, Is.GreaterThan(rooms * 9 / 10), "odaların en az %90'ı mobilyalı");
            Assert.That(byName.Count, Is.GreaterThanOrEqualTo(15), "adların çoğu kullanılıyor");
        }

        [Test]
        public void Furniture_IsDeterministic_AndIndependentOfFloorOrder()
        {
            Site a = new SiteStructureSource().GetSite(SiteTestKit.Seed, SiteCoord.Root);
            Site b = SiteGenerator.Generate(SiteTestKit.Seed, Core.Generation.WorldSettings.Default, SiteCoord.Root);
            for (int i = 0; i < a.LabBlocks.Count; i++)
            {
                LabBlock blockA = a.LabBlocks[i], blockB = b.LabBlocks[i];
                var textA = new string[blockA.FloorCount];
                for (int f = 0; f < blockA.FloorCount; f++) textA[f] = Describe(blockA.GetFloor(f));
                for (int f = blockB.FloorCount - 1; f >= 0; f--)
                {
                    Assert.That(Describe(blockB.GetFloor(f)), Is.EqualTo(textA[f]), $"blok {i} kat {f}");
                }
            }
        }

        [Test]
        public void PrefetchedFloors_AreIdenticalToSynchronousOnes()
        {
            Site a = SiteGenerator.Generate(SiteTestKit.Seed, Core.Generation.WorldSettings.Default, SiteCoord.Root);
            Site b = SiteGenerator.Generate(SiteTestKit.Seed, Core.Generation.WorldSettings.Default, SiteCoord.Root);
            int prefetched = 0;
            foreach (LabBlock block in a.LabBlocks) block.Prefetch(block.Bounds);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (LabBlock block in a.LabBlocks)
            {
                while (block.PendingFloorCount > 0 && clock.ElapsedMilliseconds < 60000) System.Threading.Thread.Sleep(5);
                prefetched += block.PrefetchedFloorCount;
            }

            int floors = 0;
            for (int i = 0; i < a.LabBlocks.Count; i++)
            {
                LabBlock blockA = a.LabBlocks[i], blockB = b.LabBlocks[i];
                for (int f = 0; f < blockA.FloorCount; f++)
                {
                    floors++;
                    Assert.That(blockA.IsFloorReady(f), $"blok {i} kat {f} arka planda üretilmedi");
                    Assert.That(DescribeCells(blockA.GetFloor(f)) + Describe(blockA.GetFloor(f)),
                        Is.EqualTo(DescribeCells(blockB.GetFloor(f)) + Describe(blockB.GetFloor(f))), $"blok {i} kat {f}");
                }
            }

            TestContext.Out.WriteLine($"{floors} kat, {prefetched} tanesi arka planda üretildi");
            Assert.That(prefetched, Is.EqualTo(floors));
        }

        private static string DescribeCells(LabFloor floor)
        {
            var text = new StringBuilder();
            foreach (StructureCell cell in floor.Cells)
            {
                text.Append(cell.Id.ToString("X")).Append(cell.Kind).Append(cell.Bounds).Append(cell.Portals.Count)
                    .Append(cell.Solids.Count).Append(';');
            }

            return text.ToString();
        }

        private static string Describe(LabFloor floor)
        {
            var text = new StringBuilder();
            foreach (FurnitureSlot slot in floor.Furniture) text.Append(slot.CellId.ToString("X")).Append(slot).Append(';');
            return text.ToString();
        }
    }
}
