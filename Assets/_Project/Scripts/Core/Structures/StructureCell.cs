using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Görünürlük birimi: ya bütünüyle çizilir ya da hiç. Bugün bir oda ve ona ait ek katılardır
    /// (rampa, korkuluk). Değişmez.
    /// </summary>
    public sealed class StructureCell
    {
        private static readonly ConvexSolid[] NoSolids = new ConvexSolid[0];
        private static readonly PortalLink[] NoLinks = new PortalLink[0];

        private readonly PrismRoom[] rooms;
        private readonly RoomFootprint[] footprints;
        private readonly ConvexSolid[] solids;
        private readonly CellPortal[] portals;

        public ulong Id { get; }
        public CellKind Kind { get; }

        /// <summary>Hücrenin duvar, plaka ve katılarıyla tam kutusu.</summary>
        public Aabb Bounds { get; }

        public IReadOnlyList<PrismRoom> Rooms => rooms;
        public IReadOnlyList<ConvexSolid> Solids => solids;
        public IReadOnlyList<CellPortal> Portals => portals;

        /// <param name="links">Bu hücreye dokunmayan bağlantılar yok sayılır.</param>
        public StructureCell(
            ulong id, CellKind kind, PrismRoom room, ConvexSolid[] solids = null, PortalLink[] links = null)
        {
            Id = id;
            Kind = kind;
            rooms = new[] { room };
            this.solids = solids ?? NoSolids;
            portals = CollectPortals(id, room, links ?? NoLinks);

            var footprint = new RoomFootprint();
            footprint.Compute(room);
            footprints = new[] { footprint };

            Bounds = BoundsOf(room, footprint);
            foreach (ConvexSolid solid in this.solids) Bounds = Aabb.Union(Bounds, solid.Bounds);
        }

        /// <summary>Tek başına duran, bağlantısız oda.</summary>
        public static StructureCell FromRoom(PrismRoom room) => new StructureCell(room.Id, CellKind.Room, room);

        /// <summary>Odanın hesaplanmış köşeleri. Paylaşılır, değiştirilmemelidir.</summary>
        public RoomFootprint GetFootprint(int roomIndex) => footprints[roomIndex];

        /// <summary>Nokta odanın içinde mi (duvarlar hariç)?</summary>
        public bool ContainsInner(Vec3 point) => Contains(point, false);

        /// <summary>Nokta hücrede mi (duvar, döşeme ve tavan kalınlığı dahil)?</summary>
        public bool ContainsOuter(Vec3 point) => Contains(point, true);

        private bool Contains(Vec3 point, bool withWalls)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                GetVerticalRange(rooms[i], out double bottom, out double top);
                if (point.Y < bottom || point.Y > top) continue;
                if (withWalls
                    ? footprints[i].ContainsOuter(point.X, point.Z)
                    : footprints[i].ContainsInner(point.X, point.Z))
                {
                    return true;
                }
            }

            return false;
        }

        private static void GetVerticalRange(in PrismRoom room, out double bottom, out double top)
        {
            bottom = room.FloorYMeters - (room.HasFloor ? PrismRoom.FloorThicknessMeters : 0.0);
            top = room.FloorYMeters + room.HeightMeters + (room.HasCeiling ? PrismRoom.CeilingThicknessMeters : 0.0);
        }

        private static Aabb BoundsOf(in PrismRoom room, RoomFootprint footprint)
        {
            GetVerticalRange(room, out double bottom, out double top);
            Vec3 first = footprint.Outer[0];
            var bounds = new Aabb(new Vec3(first.X, bottom, first.Z), new Vec3(first.X, top, first.Z));
            for (int i = 1; i < footprint.Count; i++)
            {
                var corner = new Vec3(footprint.Outer[i].X, bottom, footprint.Outer[i].Z);
                bounds = Aabb.Union(bounds, new Aabb(corner, corner));
            }

            return bounds;
        }

        private static CellPortal[] CollectPortals(ulong cellId, PrismRoom room, PortalLink[] links)
        {
            var result = new List<CellPortal>();
            for (int edge = 0; edge < room.SideCount; edge++)
            {
                EdgeState kind = room.GetEdge(edge);
                if (kind == EdgeState.Solid) continue;

                ulong doorId = DoorId.Create(cellId, edge);
                DoorState defaultState = DoorId.DefaultState(doorId);
                bool ownsDoor = true;
                ulong? linked = null;
                foreach (PortalLink link in links)
                {
                    if (!link.Touches(cellId, edge)) continue;

                    ownsDoor = link.CellA == cellId;
                    linked = ownsDoor ? link.CellB : link.CellA;
                    doorId = DoorId.Create(link.CellA, link.EdgeA);
                    defaultState = link.DefaultDoorState;
                }

                result.Add(new CellPortal(0, edge, kind, doorId, defaultState, ownsDoor, linked));
            }

            return result.ToArray();
        }

        public override string ToString() => $"{Kind} {Id:X} {Bounds}";
    }
}
