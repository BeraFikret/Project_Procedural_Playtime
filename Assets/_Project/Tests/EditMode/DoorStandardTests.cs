using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Kapı model standardı (M7 aşama 3): ölçüler, kayma ve açık kanatların duvardan taşmaması.</summary>
    public sealed class DoorStandardTests
    {
        private const double Eps = 1e-9;

        [Test]
        public void DoorParts_MatchTheStandard()
        {
            var boxes = new List<CoverBox>();
            CoverStandard.FrameBoxes(CoverStyle.SlidingPair, 1.8, 2.4, 0.3, false, boxes);
            Assert.That(boxes.Count, Is.EqualTo(3), "iki direk ve üst kiriş");
            foreach (CoverBox box in boxes)
            {
                Assert.That(box.Center.Z - box.Size.Z * 0.5, Is.EqualTo(-0.3).Within(Eps), "çerçeve dış yüzden 0.3 içeride biter");
                Assert.That(box.Center.Z + box.Size.Z * 0.5, Is.EqualTo(-0.1).Within(Eps), "çerçeve dış yüzden 0.1 içeride başlar");
            }

            Assert.That(boxes[0].Size.X, Is.EqualTo(0.1).Within(Eps));
            Assert.That(boxes[2].Size.Y, Is.EqualTo(0.1).Within(Eps));
            CoverStandard.ClearOpening(CoverStyle.SlidingPair, 1.8, 2.4, out double clearWidth, out double clearHeight);
            Assert.That(clearWidth, Is.EqualTo(1.6).Within(Eps), "net geçiş genişliği");
            Assert.That(clearHeight, Is.EqualTo(2.3).Within(Eps), "net geçiş yüksekliği");

            CoverStandard.LeafBoxes(CoverStyle.SlidingPair, 1.8, 2.4, boxes);
            Assert.That(boxes.Count, Is.EqualTo(2));
            foreach (CoverBox leaf in boxes)
            {
                Assert.That(leaf.Size.X, Is.EqualTo(0.9).Within(Eps));
                Assert.That(leaf.Size.Y, Is.EqualTo(2.4).Within(Eps));
                Assert.That(leaf.Size.Z, Is.EqualTo(0.1).Within(Eps));
                Assert.That(leaf.Center.Z, Is.EqualTo(-0.05).Within(Eps), "kanat dış yüzden 0-0.1 içeride");
            }

            Assert.That(CoverStandard.LeafShift(CoverStyle.SlidingPair, 1.8, 0, 1.0), Is.EqualTo(-0.8).Within(Eps), "sol kanat sola 0.8");
            Assert.That(CoverStandard.LeafShift(CoverStyle.SlidingPair, 1.8, 1, 1.0), Is.EqualTo(0.8).Within(Eps), "sağ kanat sağa 0.8");

            // Açıkken kanat direğin arkasında kalır: net geçişi kesmez.
            Assert.That(boxes[0].MaxX - 0.8, Is.LessThanOrEqualTo(-0.8 + Eps));
            Assert.That(boxes[1].MinX + 0.8, Is.GreaterThanOrEqualTo(0.8 - Eps));
        }

        [Test]
        public void VentParts_MatchTheStandard()
        {
            var boxes = new List<CoverBox>();
            CoverStandard.FrameBoxes(CoverStyle.SlidingSingle, 1.0, 1.0, 0.3, false, boxes);
            Assert.That(boxes.Count, Is.EqualTo(4), "dört kenar");
            Assert.That(boxes[0].Size.X, Is.EqualTo(0.06).Within(Eps));
            Assert.That(boxes[3].Size.Y, Is.EqualTo(0.06).Within(Eps));

            CoverStandard.LeafBoxes(CoverStyle.SlidingSingle, 1.0, 1.0, boxes);
            Assert.That(boxes.Count, Is.EqualTo(1));
            Assert.That(boxes[0].Size.X, Is.EqualTo(0.88).Within(Eps));
            Assert.That(boxes[0].Size.Y, Is.EqualTo(0.88).Within(Eps));
            Assert.That(boxes[0].Size.Z, Is.EqualTo(0.04).Within(Eps));
            Assert.That(boxes[0].Center.Z, Is.EqualTo(-0.12).Within(Eps), "kapak dış yüzden 0.1-0.14 içeride");
            Assert.That(boxes[0].Center.Y, Is.EqualTo(0.5).Within(Eps), "pivot açıklığın altında");
        }

        [Test]
        public void PartnerFrame_SitsInTheOtherWall_AndThinWallsHaveNone()
        {
            var boxes = new List<CoverBox>();
            CoverStandard.FrameBoxes(CoverStyle.SlidingPair, 1.8, 2.4, 0.25, true, boxes);
            Assert.That(boxes[0].Center.Z - boxes[0].Size.Z * 0.5, Is.EqualTo(0.1).Within(Eps));
            Assert.That(boxes[0].Center.Z + boxes[0].Size.Z * 0.5, Is.EqualTo(0.25).Within(Eps), "ince duvarda çerçeve duvarın içinde kalır");

            CoverStandard.FrameBoxes(CoverStyle.SlidingPair, 1.8, 2.4, 0.0, true, boxes);
            Assert.That(boxes, Is.Empty, "öbür taraf yoksa çerçeve yok");
        }

        [Test]
        public void TwoDoors_TooCloseForTheirLeaves_AreRejected()
        {
            // 7 m duvar: kapılar 2.5 m arayla (eski test yerleşimi) açık kanatlara yer bırakmaz.
            PrismRoom room = PrismRoom.CreateRectangle(1, 0, 0, 64, 56, 0, 0, 48, wallCentimeters: 25)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, -16, 0, 180, 240));
            string problem = room.WhyNotOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, 24, 0, 180, 240));
            Assert.That(problem, Does.Contain("kayma payı"));

            // ±1.75 m (aralarında 1.7 m: iki 0.8 m kayma ve pay) yeterli.
            PrismRoom spaced = PrismRoom.CreateRectangle(1, 0, 0, 64, 56, 0, 0, 48, wallCentimeters: 25)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, -28, 0, 180, 240));
            Assert.That(spaced.WhyNotOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, 28, 0, 180, 240)), Is.Null);
        }

        [Test]
        public void AnOpenLeaf_DoesNotLeaveTheWallCorner()
        {
            // 4.5 m duvar (15 cm), kapı 0.75 m yanda: köşe payına uyar ama açık kanat 0.75 + 0.9 + 0.8 = 2.45 m ile
            // dış yüzün 2.4 m'lik yarısını geçer.
            PrismRoom room = PrismRoom.CreateRectangle(1, 0, 0, 64, 36, 0, 0, 48, wallCentimeters: 15);
            string problem = room.WhyNotOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, 12, 0, 180, 240));
            Assert.That(problem, Does.Contain("köşe"));
        }

        [Test]
        public void EveryDoorInTheWorld_HasRoomForItsOpenLeaves()
        {
            var source = new SiteStructureSource();
            int checkedDoors = 0;
            double worst = double.MaxValue;
            string worstName = null;
            foreach (SiteCoord coord in SiteTestKit.Square(2))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (StructureCell cell in site.Cells) Check(cell, ref checkedDoors, ref worst, ref worstName);
                if (Math.Abs(coord.X) > 1 || Math.Abs(coord.Z) > 1) continue;

                foreach (LabBlock block in site.LabBlocks)
                {
                    for (int f = 0; f < block.FloorCount; f++)
                    {
                        foreach (StructureCell cell in block.GetFloor(f).Cells) Check(cell, ref checkedDoors, ref worst, ref worstName);
                    }
                }
            }

            TestContext.WriteLine($"{checkedDoors} kapı; en dar pay {worst:F3} m ({worstName})");
            Assert.That(checkedDoors, Is.GreaterThan(1000));
            Assert.That(worst, Is.GreaterThanOrEqualTo(-1e-6), $"açık kanat duvardan taşıyor: {worstName}");
        }

        // Pay = dış yüzün yarı boyu - (kapağın merkezden uzaklığı + yarı genişlik + kayma). Kanat dış yüzden 0-0.1
        // içeride; dışbükey köşede o derinlikte duvar hep en az dış yüz kadar uzar, dikdörtgende köşe kare doludur.
        private static void Check(StructureCell cell, ref int count, ref double worst, ref string worstName)
        {
            for (int p = 0; p < cell.Portals.Count; p++)
            {
                CellPortal portal = cell.Portals[p];
                if (portal.Kind != EdgeState.Door || !portal.OwnsDoor) continue;

                CoverStyle style = DoorPlacement.CoverOf(cell, portal);
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                int index = portal.Socket.OpeningIndex;
                if (index >= 0 && room.ExtraOpenings[index].Surface != OpeningSurface.Wall) continue;

                int edge = index >= 0 ? room.ExtraOpenings[index].Edge : portal.Edge;
                RoomFootprint footprint = cell.GetFootprint(portal.RoomIndex);
                Vec3 a = footprint.Outer[edge], b = footprint.Outer[(edge + 1) % footprint.Outer.Length];
                Vec3 d = b - a;
                double half = Math.Sqrt(Vec3.Dot(d, d)) * 0.5;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out _, out _, out double width, out _);
                Vec3 fromMiddle = origin - footprint.OuterMiddle(edge);
                double along = Math.Abs(fromMiddle.X * d.X + fromMiddle.Z * d.Z) / (half * 2.0);
                CoverStandard.SideClearance(style, width, out double left, out double right);
                double margin = half - (along + width * 0.5 + Math.Max(left, right));
                count++;
                if (margin < worst)
                {
                    worst = margin;
                    worstName = $"{cell.Kind} {cell.Id:X} kenar {edge} ({room.Shape}, duvar {room.WallCentimeters} cm, kenar {half * 2.0:F3} m)";
                }
            }
        }
    }
}
