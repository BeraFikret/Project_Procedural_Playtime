using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;
using static ProjectProceduralPlaytime.Core.Sites.SiteRules;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Komşu şaftlara giden trunk'lar. Kapı yüksekliği kenarın kendi kararıdır (SiteTrunks, iki uçtan aynı).
    /// Trunk hücresi kenarın sahibindedir (doğu ve kuzey). İki uzun duvarında yaklaşık her
    /// TrunkDoorSpacingMeters'ta bir yan kapı vardır (M8); arkaları kapı açılınca büyür.
    /// </summary>
    public sealed class TrunkLayer : SiteLayer
    {
        public override string Id => "trunks";

        public override int Order => 10;

        public override int Channel => (int)HashChannel.TrunkEast;

        // Yan kapı: uçlara en az 4 m; kapının yarısı ve açık kanadın kayması (0.9 + 0.8 m) payıyla.
        private const int SideDoorEndMargin = 64;
        private const int SideDoorHalfReach = 28;
        private const int SideDoorJitterSteps = 5;
        private const int SideDoorJitterStep = 16;
        private const int South = 0;
        private const int North = 2;

        protected override void Plan(SiteContext context)
        {
            int worldSeed = context.WorldSeed;
            SiteCoord coord = context.Coord;
            long half = context.Half;
            context.TrunkPortalStart = context.Portals.Count;
            for (int d = 0; d < 4; d++)
            {
                var direction = (SiteDirection)d;
                if (!SiteTree.HasLink(worldSeed, context.Settings, coord, direction)) continue;

                SiteTree.Canonical(coord, direction, out SiteCoord owner, out bool eastWest);
                int y = SiteTrunks.TrunkY(worldSeed, context.Settings, owner, eastWest);
                context.Links.Add(new SiteLink(direction, SiteTree.IsTreeEdge(worldSeed, coord, direction), y,
                    SiteTrunks.TrunkId(worldSeed, owner, eastWest), owner == coord));
                context.Portals.Add(new RampPortal(context.Shape.DoorEdge(2 * d), y));

                int angle = SiteMath.AngleOf(direction);
                long middle = half / 2;
                context.Reserved.Add(ReservedShape.Box(
                    IntTrig.Scale(middle, IntTrig.Cos(angle)), IntTrig.Scale(middle, IntTrig.Sin(angle)), middle,
                    CorridorReserveAcross, angle, y - FloorSlab, y + CorridorHeight + CeilingSlab));
            }
        }

        protected override void Connect(SiteContext context)
        {
            List<SiteLink> links = context.Links;
            for (int i = 0; i < links.Count; i++)
            {
                RampPortal portal = context.Portals[context.TrunkPortalStart + i];
                int slot = context.Shaft.PortalSlots[context.TrunkPortalStart + i];
                if (slot != SlotOnShaft(context.WorldSeed, context.Settings, context.Coord, portal.Edge, portal.Y))
                {
                    throw new InvalidOperationException($"{context.Coord}: trunk kapısının numarası beklenenden farklı.");
                }

                SiteLink link = links[i];
                int end = link.IsOwned ? West : East;
                context.ShaftLinks.Add(new PortalLink(link.TrunkId, end, context.Shape.Id, slot, DefaultState(link.TrunkId, end)));
            }
        }

        protected override void Build(SiteContext context)
        {
            List<SiteLink> links = context.Links;
            for (int i = 0; i < links.Count; i++)
            {
                if (!links[i].IsOwned) continue;

                StructureCell trunk = CreateTrunk(context.WorldSeed, context.Settings, context.Coord, context.Shape,
                    context.CenterX, context.CenterZ, links[i], context.Shaft.PortalSlots[context.TrunkPortalStart + i]);
                context.Trunks.Add(trunk);
                context.Cells.Add(trunk);
            }
        }

        private static StructureCell CreateTrunk(
            int worldSeed, WorldSettings settings, SiteCoord coord, in ShaftShape shape, double centerX, double centerZ,
            in SiteLink link, int slot)
        {
            SiteDirection direction = link.Direction;
            SiteCoord other = coord.Step(direction);
            ShaftShape otherShape = SiteShafts.ShapeOf(worldSeed, settings, other);
            int otherEdge = otherShape.DoorEdge(2 * (int)SiteMath.Opposite(direction));

            var footprint = new RoomFootprint();
            footprint.Compute(shape.BareRoom(centerX, centerZ));
            Vec3 a = footprint.OuterMiddle(shape.DoorEdge(2 * (int)direction));
            footprint.Compute(otherShape.BareRoom(SiteMath.CenterX(settings, other), SiteMath.CenterZ(settings, other)));
            Vec3 b = footprint.OuterMiddle(otherEdge);

            // a ve b dış yüzlerdir; iç yarı uzunluk trunk'ın kendi duvarı kadar kısadır.
            double halfLength = (direction == SiteDirection.East ? b.X - a.X : b.Z - a.Z) * 0.5 - PrismRoom.WallThicknessMeters;
            PrismRoom trunk = PrismRoom.CreateRectangle(
                    link.TrunkId, 0, 0, CorridorHalfWidth, CorridorHalfWidth, SiteMath.AngleOf(direction), link.Y,
                    CorridorHeight)
                .WithExactHalfWidth(halfLength)
                .WithEdge(West, EdgeState.Door)
                .WithEdge(East, EdgeState.Door)
                .MovedToExact((a.X + b.X) * 0.5, (a.Z + b.Z) * 0.5);
            trunk = WithSideDoors(trunk, halfLength, settings.TrunkDoorSpacingMeters * StructureUnits.PerMeter,
                WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SkeletonDoors) ^ link.TrunkId);

            int otherSlot = SlotOnShaft(worldSeed, settings, other, otherEdge, link.Y);
            PortalLink[] trunkLinks =
            {
                new PortalLink(link.TrunkId, West, shape.Id, slot, DefaultState(link.TrunkId, West)),
                new PortalLink(link.TrunkId, East, otherShape.Id, otherSlot, DefaultState(link.TrunkId, East)),
            };
            return new StructureCell(link.TrunkId, CellKind.Trunk, trunk, null, trunkLinks);
        }

        // İki uzun duvara eşit aralıklı yan kapılar; kuzey duvarı yarım aralık kaydırılır. Konumlar kenar
        // ortasından tamsayı (1/16 m), 0.25 m ızgarasında; oynama ±2 m.
        private static PrismRoom WithSideDoors(PrismRoom trunk, double halfLengthMeters, int spacing, ulong hash)
        {
            int reach = (int)Math.Floor(halfLengthMeters * StructureUnits.PerMeter) - SideDoorEndMargin - SideDoorHalfReach;
            reach = reach / Socket.Grid * Socket.Grid;
            if (reach < 0) return trunk;

            int draw = 0;
            foreach (int edge in new[] { South, North })
            {
                int shift = edge == North ? spacing / 2 : 0;
                int count = (2 * reach - shift) / spacing + 1;
                int first = -(count - 1) * spacing / 2 + shift / 2;
                first = Coordinates.WorldMath.FloorDiv(first, Socket.Grid) * Socket.Grid;
                for (int i = 0; i < count; i++)
                {
                    int jitter = (SiteRandom.Pick(hash, ++draw, SideDoorJitterSteps) - SideDoorJitterSteps / 2) * SideDoorJitterStep;
                    int offset = Math.Max(-reach, Math.Min(reach, first + i * spacing + jitter));
                    trunk = trunk.WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, edge, offset, 0, 180, 240));
                }
            }

            return trunk;
        }

    }
}
