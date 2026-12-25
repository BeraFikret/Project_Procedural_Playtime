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
    /// Oda kolları ve merdiven boşlukları: şaftın kapı aralığı ChamberDoorSpacingMeters'lık dilimlere bölünür,
    /// her dilime bir kol denenir (birkaç denemeyle); kolun %30'u oda yerine merdiven boşluğudur. Çarpışan ya da
    /// rampaya sığmayan deneme atlanır.
    /// </summary>
    public sealed class ChamberLayer : SiteLayer
    {
        private const int SecondLevelPercent = 50;

        // Bir dilimde oda kolu için en çok deneme sayısı.
        private const int TriesPerStratum = 3;

        // Her karar kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private const int DrawSlot = 100;
        private const int DrawDirection = 1;
        private const int DrawSteps = 2;
        private const int DrawLength = 3;
        private const int DrawSecond = 4;
        private const int DrawExit = 5;
        private const int DrawSecondLength = 6;
        private const int DrawCorridorId = 7;
        private const int DrawRoomId = 8;
        private const int DrawSecondCorridorId = 9;
        private const int DrawSecondRoomId = 10;
        private const int DrawHuman = 11;
        private const int DrawStairwell = 12;

        /// <summary>Oda yerine merdiven boşluğu denenme olasılığı (yüzde).</summary>
        private const int HumanPercent = 30;

        // Merdiven boşluğu: genişlik 8-16 m, uzunluk genişlik..24 m, derinlik 20-120 m (1 m adımlı).
        private const int StairwellWidthMin = 128;
        private const int StairwellWidthMax = 256;
        private const int StairwellLengthMax = 384;
        private const int StairwellDepthMin = 320;
        private const int StairwellDepthMax = 1920;
        private const int MaxBranches = 3;

        public override string Id => "chambers";

        public override int Order => 30;

        public override int Channel => (int)HashChannel.SiteChambers;

        protected override void Plan(SiteContext context)
        {
            List<ChamberChain> chambers = PlanChambers(
                context.WorldSeed, context.Settings, context.Coord, context.Shape, context.CenterX, context.CenterZ,
                context.Half, context.Portals, context.Reserved, context.RampPlan, context.Stairwells, context.LayerHash(this));
            context.Chambers.AddRange(chambers);
        }

        protected override void Connect(SiteContext context)
        {
            foreach (ChamberChain chain in context.Chambers) context.ShaftLinks.Add(ToShaft(context, chain.Corridor.Id, chain.PortalIndex));
            foreach (StairwellChain chain in context.Stairwells) context.ShaftLinks.Add(ToShaft(context, chain.Corridor.Id, chain.PortalIndex));
        }

        protected override void Build(SiteContext context)
        {
            foreach (ChamberChain chain in context.Chambers)
            {
                AddChamberCells(chain, ToShaft(context, chain.Corridor.Id, chain.PortalIndex), context.Cells);
            }

            foreach (StairwellChain chain in context.Stairwells)
            {
                AddStairwellCells(chain, ToShaft(context, chain.Corridor.Id, chain.PortalIndex), context.Cells);
            }
        }

        private static PortalLink ToShaft(SiteContext context, ulong corridorId, int portalIndex) =>
            new PortalLink(corridorId, West, context.Shape.Id, context.Shaft.PortalSlots[portalIndex], DefaultState(corridorId, West));

        private static List<ChamberChain> PlanChambers(
            int worldSeed, WorldSettings settings, SiteCoord coord, in ShaftShape shape, double centerX, double centerZ,
            long half, List<RampPortal> portals, List<ReservedShape> reserved, List<RampSegment> plan,
            List<StairwellChain> stairwells, ulong hash)
        {
            int worldBottom = -settings.MaxWorldDepthMeters * StructureUnits.PerMeter;
            var chambers = new List<ChamberChain>();
            ZoneParams zone = ZoneParams.For(coord.Tier);

            int minSteps = Math.Max(0, -WorldMath.FloorDiv(shape.MaxPortalY, SiteTrunks.Step));
            if (coord.IsRoot) minSteps = Math.Max(minSteps, SiteTrunks.RootMinSteps);
            int maxSteps = WorldMath.FloorDiv(-shape.MinPortalY, SiteTrunks.Step);
            int range = maxSteps - minSteps + 1;

            // Kapı aralığı eşit dilimlere bölünür; her dilimde bir kol (ortalama her ~80 m'de bir kapı).
            int spacingSteps = Math.Max(1, settings.ChamberDoorSpacingMeters * StructureUnits.PerMeter / SiteTrunks.Step);
            int strata = Math.Min(range, Math.Max(zone.MinChambers, range / spacingSteps));

            // Aynı bölümde aynı kenara ikinci kapı konamaz (trunk'lar ve spawn kapısı dahil).
            var usedSlots = new HashSet<int>();
            foreach (RampPortal portal in portals) usedSlots.Add(CellPortal.SlotOf(shape.SectionOf(portal.Y), portal.Edge));

            PrismRoom bare = shape.BareRoom(centerX, centerZ);
            var exits = new List<ChamberExit>();

            for (int stratum = 0; stratum < strata; stratum++)
            {
                int low = minSteps + (int)((long)range * stratum / strata);
                int high = minSteps + (int)((long)range * (stratum + 1) / strata) - 1;
                for (int attempt = 0; attempt < TriesPerStratum; attempt++)
                {
                    ulong h = SiteRandom.Draw(hash, DrawSlot + stratum * TriesPerStratum + attempt);
                    if (TryAddChamber(h, low, high, shape, bare, half, worldBottom, portals, reserved, plan, usedSlots, exits,
                            chambers, stairwells))
                    {
                        break;
                    }
                }
            }

            return chambers;
        }

        // Bir dilimde tek kol denemesi; yerleşirse portals, reserved ve chambers güncellenir.
        private static bool TryAddChamber(
            ulong h, int lowSteps, int highSteps, in ShaftShape shape, in PrismRoom bare, long half, int worldBottom,
            List<RampPortal> portals, List<ReservedShape> reserved, List<RampSegment> plan, HashSet<int> usedSlots,
            List<ChamberExit> exits, List<ChamberChain> chambers, List<StairwellChain> stairwells)
        {
            // Dikdörtgen şaftın kapıları yalnızca dört yana açılır.
            int direction8 = shape.Form == ShaftForm.Polygon ? SiteRandom.Pick(h, DrawDirection, 8) : 2 * SiteRandom.Pick(h, DrawDirection, 4);
            int y = -SiteTrunks.Step * (lowSteps + SiteRandom.Pick(h, DrawSteps, highSteps - lowSteps + 1));
            int slot = CellPortal.SlotOf(shape.SectionOf(y), shape.DoorEdge(direction8));
            if (IsTooClose(portals, y) || usedSlots.Contains(slot)) return false;

            int angle = 45 * direction8;
            long startX = IntTrig.Scale(shape.OuterApothemToward(direction8), IntTrig.Cos(angle));
            long startZ = IntTrig.Scale(shape.OuterApothemToward(direction8), IntTrig.Sin(angle));
            int length = CorridorLength(h, DrawLength);
            if (SiteRandom.Pick(h, DrawHuman, 100) < HumanPercent && TryAddStairwell(
                    h, direction8, angle, startX, startZ, y, length, shape, bare, half, worldBottom, slot, portals, reserved,
                    plan, usedSlots, stairwells))
            {
                return true;
            }

            ulong roomId = CellIdOf(h, DrawRoomId);
            if (!TryReserve(roomId, angle, startX, startZ, y, length, reserved, 0, half,
                    out ReservedShape corridorShape, out ReservedShape roomShape, out ChamberRoom room))
            {
                return false;
            }

            portals.Add(new RampPortal(shape.DoorEdge(direction8), y));
            if (!RampPlanner.TryPlan(SpecFor(shape, portals), portals, plan, out _))
            {
                portals.RemoveAt(portals.Count - 1);
                return false;
            }

            usedSlots.Add(slot);
            reserved.Add(corridorShape);
            int roomIndex = reserved.Count;
            reserved.Add(roomShape);

            PrismRoom corridor = RoomAttach.Attach(
                bare, shape.DoorEdge(direction8), West, CorridorTemplate(CellIdOf(h, DrawCorridorId), angle, y, length));
            PrismRoom placed = RoomAttach.Attach(corridor, East, room.EntryEdge, room.Template);
            var chain = new ChamberChain(portals.Count - 1, direction8, y, corridor, placed, room.EntryEdge);
            chambers.Add(chain);

            // İkinci seviye: odanın başka bir kenarından aynı yükseklikte bir koridor ve oda daha.
            if (SiteRandom.Pick(h, DrawSecond, 100) >= SecondLevelPercent) return true;

            ChamberShapes.GetExits(room, exits);
            if (exits.Count == 0) return true;

            ChamberExit exit = exits[SiteRandom.Pick(h, DrawExit, exits.Count)];
            int angle2 = IntTrig.Normalize(angle + exit.LocalAngle);
            long reach = length + room.EntryApothem;
            long roomX = startX + IntTrig.Scale(reach, IntTrig.Cos(angle));
            long roomZ = startZ + IntTrig.Scale(reach, IntTrig.Sin(angle));
            // Kenarın ortası: normal doğrultusunda apothem, yana Tangent (uzun sekizgenin pahı).
            long start2X = roomX + IntTrig.Scale(exit.Apothem, IntTrig.Cos(angle2)) - IntTrig.Scale(exit.Tangent, IntTrig.Sin(angle2));
            long start2Z = roomZ + IntTrig.Scale(exit.Apothem, IntTrig.Sin(angle2)) + IntTrig.Scale(exit.Tangent, IntTrig.Cos(angle2));
            int length2 = CorridorLength(h, DrawSecondLength);
            if (!TryReserve(CellIdOf(h, DrawSecondRoomId), angle2, start2X, start2Z, y, length2, reserved, roomIndex, half,
                    out ReservedShape corridor2Shape, out ReservedShape room2Shape, out ChamberRoom room2))
            {
                return true;
            }

            reserved.Add(corridor2Shape);
            reserved.Add(room2Shape);
            PrismRoom withExit = placed.WithEdge(exit.Edge, EdgeState.Door);
            PrismRoom corridor2 = RoomAttach.Attach(
                withExit, exit.Edge, West, CorridorTemplate(CellIdOf(h, DrawSecondCorridorId), angle2, y, length2));
            PrismRoom placed2 = RoomAttach.Attach(corridor2, East, room2.EntryEdge, room2.Template);
            chain.AddSecond(exit.Edge, corridor2, placed2, room2.EntryEdge);
            return true;
        }

        // Koridor ve ucunda merdiven boşluğu; alt sahanlıklardan 1-3 kol (koridor + oda). Yerleşirse true.
        private static bool TryAddStairwell(
            ulong h, int direction8, int angle, long startX, long startZ, int y, int length, in ShaftShape shape,
            in PrismRoom bare, long half, int worldBottom, int slot, List<RampPortal> portals, List<ReservedShape> reserved,
            List<RampSegment> plan, HashSet<int> usedSlots, List<StairwellChain> stairwells)
        {
            ulong s = SiteRandom.Draw(h, DrawStairwell);
            int width = StairwellWidthMin + 16 * SiteRandom.Pick(s, 1, (StairwellWidthMax - StairwellWidthMin) / 16 + 1);
            int wellLength = width + 16 * SiteRandom.Pick(s, 2, (StairwellLengthMax - width) / 16 + 1);
            if (!Stairwell.AreValid(wellLength, width)) return false;

            int rise = Stairwell.RiseFor(wellLength);
            int depth = StairwellDepthMin + 16 * SiteRandom.Pick(s, 3, (StairwellDepthMax - StairwellDepthMin) / 16 + 1);
            int flights = Math.Max(2, (depth + rise - 1) / rise);
            int floorY = y - flights * rise;
            int topY = y + Stairwell.TopClearance;
            if (floorY - FloorSlab < worldBottom || topY + CeilingSlab > SurfaceY - CeilingSlab) return false;

            int cos = IntTrig.Cos(angle);
            int sin = IntTrig.Sin(angle);
            long middle = length / 2;
            var corridorShape = ReservedShape.Box(
                startX + IntTrig.Scale(middle, cos), startZ + IntTrig.Scale(middle, sin), middle, CorridorReserveAcross,
                angle, y - FloorSlab, y + CorridorHeight + CeilingSlab);
            long halfLength = wellLength / 2 + ChamberShapes.WallUnits;
            long reach = length + halfLength;
            long wellX = startX + IntTrig.Scale(reach, cos);
            long wellZ = startZ + IntTrig.Scale(reach, sin);
            var wellShape = ReservedShape.Box(wellX, wellZ, halfLength, width / 2 + ChamberShapes.WallUnits, angle,
                floorY - FloorSlab, topY + CeilingSlab);

            long inside = half - RegionMargin;
            if (!corridorShape.IsInsideSquare(inside) || !wellShape.IsInsideSquare(inside)) return false;

            for (int i = 0; i < reserved.Count; i++)
            {
                if (i != 0 && corridorShape.Overlaps(reserved[i], Gap)) return false;
                if (wellShape.Overlaps(reserved[i], Gap)) return false;
            }

            portals.Add(new RampPortal(shape.DoorEdge(direction8), y));
            if (!RampPlanner.TryPlan(SpecFor(shape, portals), portals, plan, out _))
            {
                portals.RemoveAt(portals.Count - 1);
                return false;
            }

            usedSlots.Add(slot);
            reserved.Add(corridorShape);
            int wellIndex = reserved.Count;
            reserved.Add(wellShape);

            // Kollar: uç duvarların ortasından, sahanlık hizasında dışarı. Kapılar arası en az MinPortalSpacing.
            var landings = new List<int> { 0 };
            var branchAngles = new List<int>();
            var branchLengths = new List<int>();
            var branchRooms = new List<ChamberRoom>();
            var branchIds = new List<ulong>();
            int wanted = 1 + SiteRandom.Pick(s, 4, MaxBranches);
            for (int attempt = 0; attempt < MaxBranches * 2 && branchRooms.Count < wanted; attempt++)
            {
                ulong b = SiteRandom.Draw(s, 100 + attempt);
                int landing = 2 + SiteRandom.Pick(b, 1, flights - 1);
                int landingY = y - landing * rise;
                bool tooClose = false;
                foreach (int other in landings) tooClose |= Math.Abs(y - other * rise - landingY) < MinPortalSpacing;
                if (tooClose) continue;

                bool east = Stairwell.LandingEdge(landing) == East;
                int branchAngle = east ? angle : IntTrig.Normalize(angle + 180);
                long sign = east ? 1 : -1;
                long endX = wellX + sign * IntTrig.Scale(halfLength, cos);
                long endZ = wellZ + sign * IntTrig.Scale(halfLength, sin);
                int branchLength = CorridorLength(b, 2);
                if (!TryReserve(CellIdOf(b, 3), branchAngle, endX, endZ, landingY, branchLength, reserved, wellIndex, half,
                        out ReservedShape branchCorridor, out ReservedShape branchRoom, out ChamberRoom room))
                {
                    continue;
                }

                reserved.Add(branchCorridor);
                reserved.Add(branchRoom);
                landings.Add(landing);
                branchAngles.Add(branchAngle);
                branchLengths.Add(branchLength);
                branchRooms.Add(room);
                branchIds.Add(CellIdOf(b, 4));
            }

            // Kapılar sahanlık sırasıyla (yukarıdan aşağı) bölümlere dağılır.
            var order = new int[branchRooms.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (p, q) => landings[p + 1].CompareTo(landings[q + 1]));
            var doors = new int[order.Length + 1];
            for (int i = 0; i < order.Length; i++) doors[i + 1] = landings[order[i] + 1];

            PrismRoom corridor = RoomAttach.Attach(
                bare, shape.DoorEdge(direction8), West, CorridorTemplate(CellIdOf(h, DrawCorridorId), angle, y, length));
            PrismRoom template = PrismRoom.CreateRectangle(CellIdOf(h, DrawRoomId), 0, 0, wellLength / 2, width / 2,
                IntTrig.Normalize(angle), y, CorridorHeight);
            PrismRoom placed = RoomAttach.Attach(corridor, East, West, template);
            var well = new Stairwell(CellIdOf(h, DrawRoomId), placed.CenterXMeters, placed.CenterZMeters, IntTrig.Normalize(angle),
                wellLength, width, y, flights, SiteRandom.Pick(s, 5, 2) == 1, doors);

            var corridors = new PrismRoom[order.Length];
            var rooms = new PrismRoom[order.Length];
            var entries = new int[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                int k = order[i];
                int landing = doors[i + 1];
                corridors[i] = RoomAttach.Attach(well.DoorRoom(i + 1), Stairwell.LandingEdge(landing), West,
                    CorridorTemplate(branchIds[k], branchAngles[k], well.LandingY(landing), branchLengths[k]));
                rooms[i] = RoomAttach.Attach(corridors[i], East, branchRooms[k].EntryEdge, branchRooms[k].Template);
                entries[i] = branchRooms[k].EntryEdge;
            }

            stairwells.Add(new StairwellChain(portals.Count - 1, direction8, y, corridor, well, corridors, rooms, entries));
            return true;
        }

        private static void AddStairwellCells(StairwellChain chain, PortalLink toShaft, List<StructureCell> cells)
        {
            Stairwell well = chain.Stairwell;
            ulong corridorId = chain.Corridor.Id;
            var toWell = new PortalLink(corridorId, East, well.Id, well.PortalSlots[0], DefaultState(corridorId, East));
            cells.Add(new StructureCell(corridorId, CellKind.Corridor, chain.Corridor, null, new[] { toShaft, toWell }));

            var wellLinks = new PortalLink[chain.BranchCorridors.Count + 1];
            wellLinks[0] = toWell;
            for (int i = 0; i < chain.BranchCorridors.Count; i++)
            {
                ulong branchId = chain.BranchCorridors[i].Id;
                ulong roomId = chain.BranchRooms[i].Id;
                var fromWell = new PortalLink(branchId, West, well.Id, well.PortalSlots[i + 1], DefaultState(branchId, West));
                var toRoom = new PortalLink(branchId, East, roomId, chain.BranchRoomEntries[i], DefaultState(branchId, East));
                wellLinks[i + 1] = fromWell;
                cells.Add(new StructureCell(branchId, CellKind.Corridor, chain.BranchCorridors[i], null, new[] { fromWell, toRoom }));
                cells.Add(new StructureCell(roomId, CellKind.Room, chain.BranchRooms[i], null, new[] { toRoom }));
            }

            cells.Add(well.ToCell(wellLinks));
        }

        // Koridor ve ucundaki oda için tamsayı şekiller; site içinde ve hiçbir şeye değmiyorsa true.
        private static bool TryReserve(
            ulong roomId, int angle, long startX, long startZ, int y, int length, List<ReservedShape> reserved,
            int parent, long half, out ReservedShape corridorShape, out ReservedShape roomShape, out ChamberRoom room)
        {
            corridorShape = default;
            roomShape = default;
            if (!ChamberShapes.TryCreate(roomId, angle, y, SurfaceY - CeilingSlab - y, out room)) return false;

            int cos = IntTrig.Cos(angle);
            int sin = IntTrig.Sin(angle);
            long middle = length / 2;
            corridorShape = ReservedShape.Box(
                startX + IntTrig.Scale(middle, cos), startZ + IntTrig.Scale(middle, sin), middle, CorridorReserveAcross,
                angle, y - FloorSlab, y + CorridorHeight + CeilingSlab);

            long reach = length + room.EntryApothem;
            long roomX = startX + IntTrig.Scale(reach, cos);
            long roomZ = startZ + IntTrig.Scale(reach, sin);
            int top = y + room.Template.Height + CeilingSlab;
            roomShape = room.IsRound
                ? ReservedShape.Circle(roomX, roomZ, room.Radius, y - FloorSlab, top)
                : ReservedShape.Box(roomX, roomZ, room.HalfAlong, room.HalfAcross, angle, y - FloorSlab, top);

            long inside = half - RegionMargin;
            if (!corridorShape.IsInsideSquare(inside) || !roomShape.IsInsideSquare(inside)) return false;

            for (int i = 0; i < reserved.Count; i++)
            {
                // Koridor yalnızca yapıştığı yapıya değebilir.
                if (i != parent && corridorShape.Overlaps(reserved[i], Gap)) return false;
                if (roomShape.Overlaps(reserved[i], Gap)) return false;
            }

            return true;
        }


        private static void AddChamberCells(ChamberChain chain, PortalLink toShaft, List<StructureCell> cells)
        {
            ulong corridorId = chain.Corridor.Id;
            ulong roomId = chain.Room.Id;
            var toRoom = new PortalLink(corridorId, East, roomId, chain.RoomEntry, DefaultState(corridorId, East));
            cells.Add(new StructureCell(corridorId, CellKind.Corridor, chain.Corridor, null, new[] { toShaft, toRoom }));

            if (!chain.HasSecond)
            {
                cells.Add(new StructureCell(roomId, CellKind.Room, chain.Room, null, new[] { toRoom }));
                return;
            }

            ulong corridor2Id = chain.SecondCorridor.Id;
            var fromRoom = new PortalLink(corridor2Id, West, roomId, chain.RoomExit, DefaultState(corridor2Id, West));
            var toRoom2 = new PortalLink(corridor2Id, East, chain.SecondRoom.Id, chain.SecondRoomEntry,
                DefaultState(corridor2Id, East));
            cells.Add(new StructureCell(roomId, CellKind.Room, chain.Room, null, new[] { toRoom, fromRoom }));
            cells.Add(new StructureCell(corridor2Id, CellKind.Corridor, chain.SecondCorridor, null, new[] { fromRoom, toRoom2 }));
            cells.Add(new StructureCell(chain.SecondRoom.Id, CellKind.Room, chain.SecondRoom, null, new[] { toRoom2 }));
        }

        private static PrismRoom CorridorTemplate(ulong id, int angle, int y, int length) =>
            PrismRoom.CreateRectangle(id, 0, 0, length / 2, CorridorHalfWidth, IntTrig.Normalize(angle), y, CorridorHeight)
                .WithEdge(West, EdgeState.Door)
                .WithEdge(East, EdgeState.Door);

        private static int CorridorLength(ulong hash, int draw) => StructureUnits.FromMeters(
            MinChamberCorridorMeters + SiteRandom.Pick(hash, draw, MaxChamberCorridorMeters - MinChamberCorridorMeters + 1));

        private static bool IsTooClose(List<RampPortal> portals, int y)
        {
            foreach (RampPortal portal in portals)
            {
                if (Math.Abs(portal.Y - y) < MinPortalSpacing) return true;
            }

            return false;
        }

    }
}
