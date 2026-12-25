using System;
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

        /// <summary>Odaların dikey araması (Rooms sırasıyla; şaftın bölümleri tek parçadır).</summary>
        public VerticalRuns RoomRuns { get; }

        /// <summary>Ek katıların dikey araması (Solids sırasıyla; rampa dilimleri ve korkuluklar ikişer parça).</summary>
        public VerticalRuns SolidRuns { get; }

        /// <summary>İstendikçe üretilen iç dolgu (şaft içi); yoksa null. Bounds'u büyütmez: hep hücrenin içindedir.</summary>
        public ICellInterior Interior { get; }

        /// <param name="links">Bu hücreye dokunmayan bağlantılar yok sayılır.</param>
        public StructureCell(
            ulong id, CellKind kind, PrismRoom room, ConvexSolid[] solids = null, PortalLink[] links = null)
            : this(id, kind, new[] { room }, solids, links)
        {
        }

        /// <summary>
        /// Birden çok odalı hücre (ör. üst üste bölümlerden oluşan şaft: aynı duvar kenarında iki kapı
        /// ancak ayrı bölümlerde olabilir). Portal numarası odaIndeksi × 64 + kenardır.
        /// </summary>
        public StructureCell(
            ulong id, CellKind kind, PrismRoom[] rooms, ConvexSolid[] solids = null, PortalLink[] links = null,
            ICellInterior interior = null)
        {
            if (rooms == null || rooms.Length == 0) throw new ArgumentException("En az bir oda gerekir.", nameof(rooms));

            Id = id;
            Kind = kind;
            Interior = interior;
            this.rooms = (PrismRoom[])rooms.Clone();
            this.solids = solids ?? NoSolids;
            footprints = new RoomFootprint[rooms.Length];
            var portalList = new List<CellPortal>();
            for (int i = 0; i < rooms.Length; i++)
            {
                footprints[i] = new RoomFootprint();
                footprints[i].Compute(rooms[i]);
                CollectPortals(id, i, rooms[i], footprints[i], links ?? NoLinks, portalList);
                Aabb roomBounds = BoundsOf(rooms[i], footprints[i]);
                Bounds = i == 0 ? roomBounds : Aabb.Union(Bounds, roomBounds);
            }

            portals = portalList.ToArray();
            foreach (ConvexSolid solid in this.solids) Bounds = Aabb.Union(Bounds, solid.Bounds);

            var bottoms = new double[rooms.Length];
            var tops = new double[rooms.Length];
            for (int i = 0; i < rooms.Length; i++) GetVerticalRange(rooms[i], out bottoms[i], out tops[i]);
            RoomRuns = new VerticalRuns(bottoms, tops);

            bottoms = new double[this.solids.Length];
            tops = new double[this.solids.Length];
            for (int i = 0; i < this.solids.Length; i++)
            {
                bottoms[i] = this.solids[i].Bounds.Min.Y;
                tops[i] = this.solids[i].Bounds.Max.Y;
            }

            SolidRuns = new VerticalRuns(bottoms, tops);
        }

        /// <summary>Portalı numarasıyla bulur; yoksa -1.</summary>
        public int IndexOfSlot(int slot)
        {
            for (int i = 0; i < portals.Length; i++)
            {
                if (portals[i].Slot == slot) return i;
            }

            return -1;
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
            // Yalnızca bu yüksekliğe değen odalar (şaftta bir ya da iki bölüm).
            for (int run = 0; run < RoomRuns.RunCount; run++)
            {
                RoomRuns.GetRange(run, point.Y, point.Y, out int start, out int end);
                for (int i = start; i < end; i++)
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

        private static void CollectPortals(
            ulong cellId, int roomIndex, PrismRoom room, RoomFootprint footprint, PortalLink[] links, List<CellPortal> result)
        {
            for (int edge = 0; edge < room.SideCount; edge++)
            {
                EdgeState kind = room.GetEdge(edge);
                if (kind == EdgeState.Solid) continue;

                int slot = CellPortal.SlotOf(roomIndex, edge);
                Resolve(cellId, slot, links, out ulong doorId, out DoorState defaultState, out bool ownsDoor, out ulong? linked);
                Socket socket = PortalSockets.ForEdge(room, footprint, edge, doorId);
                result.Add(new CellPortal(roomIndex, edge, kind, doorId, defaultState, ownsDoor, linked, slot,
                    LockIfDangling(socket, kind, linked)));
            }

            // Ek açıklıklar (M7): duvarda birden çok, zeminde/tavanda delik. Türün kesimi portalın türüdür.
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                RoomOpening opening = extras[i];
                EdgeState kind = opening.Cut;
                int slot = CellPortal.ExtraSlotOf(roomIndex, i);
                Resolve(cellId, slot, links, out ulong doorId, out DoorState defaultState, out bool ownsDoor, out ulong? linked);

                // Kilit iki tarafı birden bağlamalı; bağlı açıklık kilitlenemez (öbür taraf görünürlüğü geçirirdi).
                if (opening.Lock == SocketLock.Locked && linked.HasValue)
                {
                    throw new ArgumentException($"{cellId:X}: kilitli açıklık ({opening}) bir hücreye bağlanamaz.", nameof(links));
                }
                Socket socket = PortalSockets.ForOpening(room, footprint, opening, i, doorId);
                if (opening.Lock == SocketLock.Locked) socket = socket.WithLock(SocketLock.Locked, opening.LockReason);
                result.Add(new CellPortal(roomIndex, opening.IsHorizontal ? 0 : opening.Edge, kind, doorId, defaultState,
                    ownsDoor, linked, slot, LockIfDangling(socket, kind, linked)));
            }
        }

        private static void Resolve(
            ulong cellId, int slot, PortalLink[] links, out ulong doorId, out DoorState defaultState, out bool ownsDoor,
            out ulong? linked)
        {
            doorId = DoorId.Create(cellId, slot);
            defaultState = DoorId.DefaultState(doorId);
            ownsDoor = true;
            linked = null;
            foreach (PortalLink link in links)
            {
                if (!link.Touches(cellId, slot)) continue;

                ownsDoor = link.CellA == cellId;
                linked = ownsDoor ? link.CellB : link.CellA;
                doorId = DoorId.Create(link.CellA, link.EdgeA);
                defaultState = link.DefaultDoorState;
            }
        }

        // Arkasında hücre olmayan kapı açılmaz: arkası boşluk göstermesin (üretimin saf sonucu).
        private static Socket LockIfDangling(in Socket socket, EdgeState kind, ulong? linked)
        {
            if (kind != EdgeState.Door || linked.HasValue || socket.Lock != SocketLock.None) return socket;
            return socket.WithLock(SocketLock.Locked, "arkasında bağlı hücre yok");
        }

        public override string ToString() => $"{Kind} {Id:X} {Bounds}";
    }
}
