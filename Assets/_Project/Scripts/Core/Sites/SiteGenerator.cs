using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir siteyi üretir: saf fonksiyon (seed, site hücresi). Sıra: şaft ölçüleri → trunk kapıları
    /// (komşularla ortak karar) → oda kolları (sabit sırayla; çarpışan ya da rampaya sığmayan atlanır) →
    /// RampPlanner ile şaft → hücreler ve portal bağlantıları.
    /// <para>
    /// Oda kolları şaftın boyuna göre ölçeklenir: kapı aralığı ChamberDoorSpacingMeters'lık dilimlere
    /// bölünür, her dilime bir kol denenir (birkaç denemeyle). Şaft borusu sabit 84 m'lik bölümlerdir;
    /// bir bölümde bir kenarda tek kapı olabilir.
    /// </para>
    /// <para>
    /// Çarpışma kararları tamsayı şekillerle (ReservedShape, site merkezine göre 1/16 m) verilir; gerçek
    /// konumlar double'dır ve yalnızca kapıları hizalar.
    /// </para>
    /// </summary>
    public static class SiteGenerator
    {
        /// <summary>Bir şaftın iki kapısı arasındaki en az yükseklik farkı (7 m): rampa hepsine uğrayabilsin.</summary>
        public const int MinPortalSpacing = 112;

        /// <summary>Koridorlar: iç genişlik 4 m, yükseklik 3 m.</summary>
        public const int CorridorHalfWidth = 32;
        public const int CorridorHeight = 48;

        /// <summary>Oda kolunda koridor uzunluğu (metre).</summary>
        public const int MinChamberCorridorMeters = 8;
        public const int MaxChamberCorridorMeters = 40;

        /// <summary>Yapılar arasında bırakılan en az boşluk (1/16 m): 1 m.</summary>
        public const long Gap = 16;

        /// <summary>Oda kolları site hücresinin kenarından en az bu kadar içeride kalır (1/16 m): 2 m.</summary>
        public const long RegionMargin = 32;

        /// <summary>Yeni bir oda en yüksek hâliyle bile y = +3.5 m'yi geçmez (tavan plakası dahil).</summary>
        public const int SurfaceY = 56;

        // Kök sitede spawn kompleksinin kutusu (site merkezine göre, 1/16 m): x -215..-125 m, z ±22 m, y -1..6 m.
        public const int SpawnBoxCenterX = -2720;
        public const int SpawnBoxHalfAlong = 720;
        public const int SpawnBoxHalfAcross = 352;
        public const int SpawnBoxBottom = -16;
        public const int SpawnBoxTop = 96;

        private const int SecondLevelPercent = 50;

        // Bir dilimde oda kolu için en çok deneme sayısı.
        private const int TriesPerStratum = 3;

        // Dikdörtgen koridorun uçları: batı (geldiği yer) ve doğu (gittiği yer).
        private const int West = 3;
        private const int East = 1;

        private const int FloorSlab = 8;   // 0.5 m
        private const int CeilingSlab = 4; // 0.2 m, yukarı yuvarlanmış
        private const int CorridorReserveAcross = CorridorHalfWidth + ChamberShapes.WallUnits;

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

        public static Site Generate(int worldSeed, WorldSettings settings, SiteCoord coord)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            ShaftShape shape = SiteShafts.ShapeOf(worldSeed, settings, coord);
            double centerX = SiteMath.CenterX(settings, coord);
            double centerZ = SiteMath.CenterZ(settings, coord);
            long half = SiteMath.HalfSizeUnits(settings);

            var links = new List<SiteLink>(4);
            var portals = new List<RampPortal>();
            var reserved = new List<ReservedShape>
            {
                ReservedShape.Circle(0, 0, shape.OuterRadius, shape.FloorY - FloorSlab, shape.TopY + CeilingSlab),
            };

            // Trunk'lar: kapı yüksekliği kenarın kendi kararıdır; kol koridorları onların şeridine giremez.
            for (int d = 0; d < 4; d++)
            {
                var direction = (SiteDirection)d;
                if (!SiteTree.HasLink(worldSeed, settings, coord, direction)) continue;

                SiteTree.Canonical(coord, direction, out SiteCoord owner, out bool eastWest);
                int y = SiteTrunks.TrunkY(worldSeed, settings, owner, eastWest);
                links.Add(new SiteLink(direction, SiteTree.IsTreeEdge(worldSeed, coord, direction), y,
                    SiteTrunks.TrunkId(worldSeed, owner, eastWest), owner == coord));
                portals.Add(new RampPortal(shape.DoorEdge(2 * d), y));

                int angle = SiteMath.AngleOf(direction);
                long middle = half / 2;
                reserved.Add(ReservedShape.Box(
                    IntTrig.Scale(middle, IntTrig.Cos(angle)), IntTrig.Scale(middle, IntTrig.Sin(angle)), middle,
                    CorridorReserveAcross, angle, y - FloorSlab, y + CorridorHeight + CeilingSlab));
            }

            int spawnPortal = -1;
            if (coord.IsRoot)
            {
                spawnPortal = portals.Count;
                portals.Add(new RampPortal(TestComplex.RootShaftDoorEdge, 0));
                reserved.Add(ReservedShape.Box(
                    SpawnBoxCenterX, 0, SpawnBoxHalfAlong, SpawnBoxHalfAcross, 0, SpawnBoxBottom, SpawnBoxTop));
            }

            var plan = new List<RampSegment>();
            if (!RampPlanner.TryPlan(SpecFor(shape, portals), portals, plan, out string error))
            {
                throw new InvalidOperationException($"{coord}: trunk kapıları rampaya sığmıyor. {error}");
            }

            List<ChamberChain> chambers = PlanChambers(
                worldSeed, settings, coord, shape, centerX, centerZ, half, portals, reserved, plan);

            var shaft = new Shaft(SpecFor(shape, portals), centerX, centerZ, portals);
            for (int i = 0; i < links.Count; i++)
            {
                int expected = SlotOnShaft(worldSeed, settings, coord, portals[i].Edge, portals[i].Y);
                if (shaft.PortalSlots[i] != expected)
                {
                    throw new InvalidOperationException($"{coord}: trunk kapısının numarası beklenenden farklı.");
                }
            }

            if (spawnPortal >= 0 && shaft.PortalSlots[spawnPortal] != TestComplex.RootShaftDoorEdge)
            {
                throw new InvalidOperationException("Spawn koridorunun kapısı kök şaftın üst bölümünde olmalı.");
            }

            var cells = new List<StructureCell>();
            if (coord.IsRoot) cells.AddRange(TestComplex.FixedCells);

            var shaftLinks = new List<PortalLink>();
            for (int i = 0; i < links.Count; i++)
            {
                SiteLink link = links[i];
                int end = link.IsOwned ? West : East;
                shaftLinks.Add(new PortalLink(link.TrunkId, end, shape.Id, shaft.PortalSlots[i], DefaultState(link.TrunkId, end)));
            }

            if (coord.IsRoot) shaftLinks.Add(TestComplex.RootShaftLink);
            var chamberLinks = new PortalLink[chambers.Count];
            for (int i = 0; i < chambers.Count; i++)
            {
                ChamberChain chain = chambers[i];
                chamberLinks[i] = new PortalLink(chain.Corridor.Id, West, shape.Id, shaft.PortalSlots[chain.PortalIndex],
                    DefaultState(chain.Corridor.Id, West));
                shaftLinks.Add(chamberLinks[i]);
            }

            StructureCell shaftCell = shaft.ToCell(shaftLinks.ToArray());
            cells.Add(shaftCell);

            var trunks = new List<StructureCell>();
            for (int i = 0; i < links.Count; i++)
            {
                if (!links[i].IsOwned) continue;

                StructureCell trunk = CreateTrunk(worldSeed, settings, coord, shape, centerX, centerZ, links[i], shaft.PortalSlots[i]);
                trunks.Add(trunk);
                cells.Add(trunk);
            }

            for (int i = 0; i < chambers.Count; i++) AddChamberCells(chambers[i], chamberLinks[i], cells);

            bool hasParent = SiteTree.TryGetParent(worldSeed, coord, out SiteDirection parent);
            return new Site(coord, shape, shaft, shaftCell, hasParent, parent, links.ToArray(), chambers.ToArray(),
                trunks.ToArray(), cells.ToArray());
        }

        /// <summary>
        /// Şaftın verilen kapısının hücredeki numarası (CellPortal.Slot): bölüm × 64 + kenar. Bölümler sabittir
        /// (ShaftShape.SectionOf), bu yüzden komşu site bunu yalnızca şaftın ölçülerinden hesaplar.
        /// </summary>
        public static int SlotOnShaft(int worldSeed, WorldSettings settings, SiteCoord coord, int edge, int y) =>
            CellPortal.SlotOf(SiteShafts.ShapeOf(worldSeed, settings, coord).SectionOf(y), edge);

        // En yüksek kapı en üst platformdur; eşitlikte küçük kenar (RampPlanner ile aynı sıra).
        private static ShaftSpec SpecFor(in ShaftShape shape, List<RampPortal> portals)
        {
            RampPortal top = portals[0];
            for (int i = 1; i < portals.Count; i++)
            {
                RampPortal p = portals[i];
                if (p.Y > top.Y || (p.Y == top.Y && p.Edge < top.Edge)) top = p;
            }

            return shape.ToSpec(top.Y, top.Edge);
        }

        private static List<ChamberChain> PlanChambers(
            int worldSeed, WorldSettings settings, SiteCoord coord, in ShaftShape shape, double centerX, double centerZ,
            long half, List<RampPortal> portals, List<ReservedShape> reserved, List<RampSegment> plan)
        {
            var chambers = new List<ChamberChain>();
            ZoneParams zone = ZoneParams.For(coord.Tier);
            ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SiteChambers);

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
                    if (TryAddChamber(h, low, high, shape, bare, half, portals, reserved, plan, usedSlots, exits, chambers)) break;
                }
            }

            return chambers;
        }

        // Bir dilimde tek kol denemesi; yerleşirse portals, reserved ve chambers güncellenir.
        private static bool TryAddChamber(
            ulong h, int lowSteps, int highSteps, in ShaftShape shape, in PrismRoom bare, long half, List<RampPortal> portals,
            List<ReservedShape> reserved, List<RampSegment> plan, HashSet<int> usedSlots, List<ChamberExit> exits,
            List<ChamberChain> chambers)
        {
            int direction8 = SiteRandom.Pick(h, DrawDirection, 8);
            int y = -SiteTrunks.Step * (lowSteps + SiteRandom.Pick(h, DrawSteps, highSteps - lowSteps + 1));
            int slot = CellPortal.SlotOf(shape.SectionOf(y), shape.DoorEdge(direction8));
            if (IsTooClose(portals, y) || usedSlots.Contains(slot)) return false;

            int angle = 45 * direction8;
            long startX = IntTrig.Scale(shape.OuterApothem, IntTrig.Cos(angle));
            long startZ = IntTrig.Scale(shape.OuterApothem, IntTrig.Sin(angle));
            int length = CorridorLength(h, DrawLength);
            ulong roomId = Id(h, DrawRoomId);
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
                bare, shape.DoorEdge(direction8), West, CorridorTemplate(Id(h, DrawCorridorId), angle, y, length));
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
            if (!TryReserve(Id(h, DrawSecondRoomId), angle2, start2X, start2Z, y, length2, reserved, roomIndex, half,
                    out ReservedShape corridor2Shape, out ReservedShape room2Shape, out ChamberRoom room2))
            {
                return true;
            }

            reserved.Add(corridor2Shape);
            reserved.Add(room2Shape);
            PrismRoom withExit = placed.WithEdge(exit.Edge, EdgeState.Door);
            PrismRoom corridor2 = RoomAttach.Attach(
                withExit, exit.Edge, West, CorridorTemplate(Id(h, DrawSecondCorridorId), angle2, y, length2));
            PrismRoom placed2 = RoomAttach.Attach(corridor2, East, room2.EntryEdge, room2.Template);
            chain.AddSecond(exit.Edge, corridor2, placed2, room2.EntryEdge);
            return true;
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

        private static ulong Id(ulong hash, int draw) => SiteRandom.Draw(hash, draw) | (1UL << 63);

        private static DoorState DefaultState(ulong cellId, int slot) => DoorId.DefaultState(DoorId.Create(cellId, slot));
    }
}
