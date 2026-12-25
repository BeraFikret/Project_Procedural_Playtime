using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Structures;
using static ProjectProceduralPlaytime.Core.Sites.SiteRules;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Komşu şaftlara giden trunk'lar. Kapı yüksekliği kenarın kendi kararıdır (SiteTrunks, iki uçtan aynı); kol
    /// koridorları onların şeridine giremez. Trunk hücresi kenarın sahibindedir (doğu ve kuzey).
    /// </summary>
    public sealed class TrunkLayer : SiteLayer
    {
        public override string Id => "trunks";

        public override int Order => 10;

        public override int Channel => (int)HashChannel.TrunkEast;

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

            int otherSlot = SlotOnShaft(worldSeed, settings, other, otherEdge, link.Y);
            PortalLink[] trunkLinks =
            {
                new PortalLink(link.TrunkId, West, shape.Id, slot, DefaultState(link.TrunkId, West)),
                new PortalLink(link.TrunkId, East, otherShape.Id, otherSlot, DefaultState(link.TrunkId, East)),
            };
            return new StructureCell(link.TrunkId, CellKind.Trunk, trunk, null, trunkLinks);
        }

    }
}
