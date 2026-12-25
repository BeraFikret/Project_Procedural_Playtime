using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Kapağın (kapı kanadı, vent ızgarası, zemin/tavan kapağı) yeri: açıklığın dış yüzdeki alt kenarının
    /// ortası, dışarı bakan yön, kanadın "yukarı" yönü ve ölçüsü (metre). Kanat origin'den Up yönünde Height
    /// kadar, yanlara Width / 2 kadar uzanır.
    /// </summary>
    public static class DoorPlacement
    {
        /// <summary>Kapağın biçimi: asıl kapı çift kanat; ek açıklık türünden.</summary>
        public static CoverStyle CoverOf(StructureCell owner, in CellPortal portal)
        {
            int index = portal.Socket.OpeningIndex;
            if (index < 0) return portal.Kind == EdgeState.Door ? CoverStyle.SlidingPair : CoverStyle.None;
            return owner.Rooms[portal.RoomIndex].ExtraOpenings[index].Cover;
        }

        /// <summary>Açıklığın bu hücre tarafındaki duvar (ya da plaka) kalınlığı (metre).</summary>
        public static double Depth(StructureCell cell, in CellPortal portal)
        {
            PrismRoom room = cell.Rooms[portal.RoomIndex];
            int index = portal.Socket.OpeningIndex;
            if (index < 0) return room.WallMeters;

            OpeningSurface surface = room.ExtraOpenings[index].Surface;
            return surface == OpeningSurface.Floor ? PrismRoom.FloorThicknessMeters
                : surface == OpeningSurface.Ceiling ? PrismRoom.CeilingThicknessMeters
                : room.WallMeters;
        }

        public static void Get(
            StructureCell owner, in CellPortal portal, out Vec3 origin, out Vec3 forward, out Vec3 up, out double width,
            out double height)
        {
            PrismRoom room = owner.Rooms[portal.RoomIndex];
            RoomFootprint footprint = owner.GetFootprint(portal.RoomIndex);
            int index = portal.Socket.OpeningIndex;
            if (index < 0)
            {
                room.GetOpeningHeights(portal.Edge, out double sill, out double lintel);
                Vec3 middle = footprint.OuterMiddle(portal.Edge);
                origin = new Vec3(middle.X, sill, middle.Z);
                forward = footprint.Normals[portal.Edge];
                up = new Vec3(0.0, 1.0, 0.0);
                width = portal.Kind == EdgeState.Window ? PrismRoom.WindowWidthMeters : PrismRoom.DoorWidthMeters;
                height = lintel - sill;
                return;
            }

            RoomOpening opening = room.ExtraOpenings[index];
            width = opening.Width / 100.0;
            height = opening.Height / 100.0;
            if (opening.Surface == OpeningSurface.Wall)
            {
                Vec3 middle = footprint.OuterMiddle(opening.Edge) + footprint.Along(opening.Edge) * StructureUnits.ToMeters(opening.Offset);
                origin = new Vec3(middle.X, room.FloorYMeters + StructureUnits.ToMeters(opening.Sill), middle.Z);
                forward = footprint.Normals[opening.Edge];
                up = new Vec3(0.0, 1.0, 0.0);
                return;
            }

            // Delik: kanat plakanın dış yüzünde yatar; "yukarısı" dünya +Z'dir, alt kenarı deliğin güney kenarı.
            StructureGeometryBuilder.GetHole(room, opening, out double x0, out double x1, out double z0, out double z1);
            bool isFloor = opening.Surface == OpeningSurface.Floor;
            double y = isFloor
                ? room.FloorYMeters - PrismRoom.FloorThicknessMeters
                : room.FloorYMeters + room.HeightMeters + PrismRoom.CeilingThicknessMeters;
            origin = new Vec3((x0 + x1) * 0.5, y, z0);
            forward = new Vec3(0.0, isFloor ? -1.0 : 1.0, 0.0);
            up = new Vec3(0.0, 0.0, 1.0);
            width = x1 - x0;
            height = z1 - z0;
        }
    }
}
