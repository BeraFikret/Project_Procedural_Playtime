using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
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
        private const int South = 0;
        private const int North = 2;

        // Kavşak holü merkezinin trunk ekseninden uzaklığı (ayırma için, büyük yuvarlanmış): koridor + iki duvar + hol.
        private const int HallAcrossOffset = CorridorHalfWidth + 2 * ChamberShapes.WallUnits + SiteTrunks.HallHalfAcross;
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
                shape.Reservation(shape.FloorY - FloorSlab, shape.TopY + CeilingSlab),
            };

            // Trunk'lar: kapı yüksekliği kenarın kendi kararıdır; kol koridorları onların şeridine giremez.
            for (int d = 0; d < 4; d++)
            {
                var direction = (SiteDirection)d;
                if (!SiteTree.HasLink(worldSeed, settings, coord, direction)) continue;

                SiteTree.Canonical(coord, direction, out SiteCoord owner, out bool eastWest);
                int y = SiteTrunks.TrunkY(worldSeed, settings, owner, eastWest);
                SiteTrunks.GetJoints(worldSeed, settings, owner, eastWest, out int firstJoint, out int lastJoint);
                int segments = SiteTrunks.SegmentCount(firstJoint, lastJoint);
                bool owned = owner == coord;
                links.Add(new SiteLink(direction, SiteTree.IsTreeEdge(worldSeed, coord, direction), y,
                    SiteTrunks.TrunkId(worldSeed, owner, eastWest), owned,
                    SiteTrunks.SegmentId(worldSeed, owner, eastWest, owned ? 0 : segments - 1)));
                portals.Add(new RampPortal(shape.DoorEdge(2 * d), y));

                int angle = SiteMath.AngleOf(direction);
                long middle = half / 2;
                reserved.Add(ReservedShape.Box(
                    IntTrig.Scale(middle, IntTrig.Cos(angle)), IntTrig.Scale(middle, IntTrig.Sin(angle)), middle,
                    CorridorReserveAcross, angle, y - FloorSlab, y + CorridorHeight + CeilingSlab));

                // Kavşak holleri (seed, kenar)'dan: iki uçtaki site de aynılarını ayırır, kollar ve bloklar giremez.
                for (int k = firstJoint; k < lastJoint; k++)
                {
                    if (!SiteTrunks.HasHall(worldSeed, owner, eastWest, k, out int side)) continue;

                    long along = (long)k * SiteTrunks.JointSpacing + SiteTrunks.JointSpacing / 2;
                    if (!owned) along = 2 * half - along;
                    long across = (owned ? side : -side) * (long)HallAcrossOffset;
                    int cos = IntTrig.Cos(angle), sin = IntTrig.Sin(angle);
                    reserved.Add(ReservedShape.Box(
                        IntTrig.Scale(along, cos) - IntTrig.Scale(across, sin), IntTrig.Scale(along, sin) + IntTrig.Scale(across, cos),
                        SiteTrunks.HallHalfAlong + ChamberShapes.WallUnits, SiteTrunks.HallHalfAcross + ChamberShapes.WallUnits,
                        angle, y - FloorSlab, y + CorridorHeight + CeilingSlab));
                }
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

            var stairwells = new List<StairwellChain>();
            List<ChamberChain> chambers = PlanChambers(
                worldSeed, settings, coord, shape, centerX, centerZ, half, portals, reserved, plan, stairwells);

            // Lab blokları kollardan sonra: kollar ve merdiven boşlukları değişmez.
            var labEntrances = new List<LabEntrance>();
            var labStats = new LabPlanStats();
            GetStepRange(coord, shape, out int minSteps, out int maxSteps);
            LabBlockPlanner.Plan(worldSeed, coord, shape, centerX, centerZ, half,
                -settings.MaxWorldDepthMeters * StructureUnits.PerMeter, minSteps, maxSteps, portals, reserved, plan,
                list => SpecFor(shape, list), labEntrances, labStats);

            // Rampa planı son kapı listesiyle bir kez daha; iç dolgu bağlantı sahanlıklarını bundan seçer.
            ShaftSpec shaftSpec = SpecFor(shape, portals);
            RampSegment[] rampPlan = RampPlanner.Plan(shaftSpec, portals);
            var interior = new ShaftInterior(worldSeed, shaftSpec, rampPlan, centerX, centerZ,
                SiteShafts.LayoutOf(worldSeed, coord, shape), settings.InteriorBandMeters);
            var shaft = new Shaft(shaftSpec, centerX, centerZ, portals, rampPlan, interior.OpenRails);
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
                shaftLinks.Add(new PortalLink(link.EndCellId, end, shape.Id, shaft.PortalSlots[i], DefaultState(link.EndCellId, end)));
            }

            if (coord.IsRoot) shaftLinks.Add(TestComplex.RootShaftLink);
            var chamberLinks = new PortalLink[chambers.Count];
            var labLinks = new PortalLink[labEntrances.Count];
            for (int i = 0; i < labEntrances.Count; i++)
            {
                ulong first = labEntrances[i].First.Id;
                labLinks[i] = new PortalLink(first, West, shape.Id, shaft.PortalSlots[labEntrances[i].PortalIndex],
                    DefaultState(first, West));
                shaftLinks.Add(labLinks[i]);
            }

            for (int i = 0; i < chambers.Count; i++)
            {
                ChamberChain chain = chambers[i];
                chamberLinks[i] = new PortalLink(chain.Corridor.Id, West, shape.Id, shaft.PortalSlots[chain.PortalIndex],
                    DefaultState(chain.Corridor.Id, West));
                shaftLinks.Add(chamberLinks[i]);
            }

            var stairwellLinks = new PortalLink[stairwells.Count];
            for (int i = 0; i < stairwells.Count; i++)
            {
                StairwellChain chain = stairwells[i];
                stairwellLinks[i] = new PortalLink(chain.Corridor.Id, West, shape.Id, shaft.PortalSlots[chain.PortalIndex],
                    DefaultState(chain.Corridor.Id, West));
                shaftLinks.Add(stairwellLinks[i]);
            }

            StructureCell shaftCell = shaft.ToCell(shaftLinks.ToArray(), interior);
            cells.Add(shaftCell);

            var trunks = new List<StructureCell>();
            for (int i = 0; i < links.Count; i++)
            {
                if (!links[i].IsOwned) continue;

                AddTrunkCells(worldSeed, settings, coord, shape, centerX, centerZ, links[i], shaft.PortalSlots[i], trunks, cells);
            }

            for (int i = 0; i < chambers.Count; i++) AddChamberCells(chambers[i], chamberLinks[i], cells);
            for (int i = 0; i < stairwells.Count; i++) AddStairwellCells(stairwells[i], stairwellLinks[i], cells);
            for (int i = 0; i < labEntrances.Count; i++) AddLabEntranceCells(labEntrances[i], labLinks[i], cells);

            bool hasParent = SiteTree.TryGetParent(worldSeed, coord, out SiteDirection parent);
            return new Site(coord, shape, shaft, shaftCell, hasParent, parent, links.ToArray(), chambers.ToArray(),
                stairwells.ToArray(), trunks.ToArray(), cells.ToArray(), labEntrances.ToArray(), labStats);
        }

        // L girişinin üç hücresi: şafttan ilk kol, dönüş, bloğa giden ikinci kol.
        private static void AddLabEntranceCells(LabEntrance entrance, PortalLink toShaft, List<StructureCell> cells)
        {
            ulong first = entrance.First.Id;
            ulong corner = entrance.Corner.Id;
            ulong second = entrance.Second.Id;
            var toCorner = new PortalLink(first, East, corner, entrance.CornerBackEdge, DefaultState(first, East));
            var fromCorner = new PortalLink(second, West, corner, entrance.CornerTurnEdge, DefaultState(second, West));
            cells.Add(new StructureCell(first, CellKind.Corridor, entrance.First, null, new[] { toShaft, toCorner }));
            cells.Add(new StructureCell(corner, CellKind.Corridor, entrance.Corner, null, new[] { toCorner, fromCorner }));
            cells.Add(new StructureCell(second, CellKind.Corridor, entrance.Second, null,
                new[] { fromCorner, entrance.Block.EntryLink }));
        }

        // Kapıların konabileceği basamak aralığı (y = -Step × k): oda kollarıyla aynı kural.
        private static void GetStepRange(SiteCoord coord, in ShaftShape shape, out int minSteps, out int maxSteps)
        {
            minSteps = Math.Max(0, -WorldMath.FloorDiv(shape.MaxPortalY, SiteTrunks.Step));
            if (coord.IsRoot) minSteps = Math.Max(minSteps, SiteTrunks.RootMinSteps);
            maxSteps = WorldMath.FloorDiv(-shape.MinPortalY, SiteTrunks.Step);
        }

        /// <summary>
        /// Şaftın verilen kapısının hücredeki numarası (CellPortal.Slot): bölüm × 64 + kenar. Bölümler sabittir
        /// (ShaftShape.SectionOf), bu yüzden komşu site bunu yalnızca şaftın ölçülerinden hesaplar.
        /// </summary>
        public static int SlotOnShaft(int worldSeed, WorldSettings settings, SiteCoord coord, int edge, int y) =>
            CellPortal.SlotOf(SiteShafts.ShapeOf(worldSeed, settings, coord).SectionOf(y), edge);

        // En yüksek kapı en üst platformdur; eşitlikte küçük kenar (RampPlanner ile aynı sıra).
        internal static ShaftSpec SpecFor(in ShaftShape shape, List<RampPortal> portals)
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
            long half, List<RampPortal> portals, List<ReservedShape> reserved, List<RampSegment> plan,
            List<StairwellChain> stairwells)
        {
            int worldBottom = -settings.MaxWorldDepthMeters * StructureUnits.PerMeter;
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
                if (!TryReserve(Id(b, 3), branchAngle, endX, endZ, landingY, branchLength, reserved, wellIndex, half,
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
                branchIds.Add(Id(b, 4));
            }

            // Kapılar sahanlık sırasıyla (yukarıdan aşağı) bölümlere dağılır.
            var order = new int[branchRooms.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (p, q) => landings[p + 1].CompareTo(landings[q + 1]));
            var doors = new int[order.Length + 1];
            for (int i = 0; i < order.Length; i++) doors[i + 1] = landings[order[i] + 1];

            PrismRoom corridor = RoomAttach.Attach(
                bare, shape.DoorEdge(direction8), West, CorridorTemplate(Id(h, DrawCorridorId), angle, y, length));
            PrismRoom template = PrismRoom.CreateRectangle(Id(h, DrawRoomId), 0, 0, wellLength / 2, width / 2,
                IntTrig.Normalize(angle), y, CorridorHeight);
            PrismRoom placed = RoomAttach.Attach(corridor, East, West, template);
            var well = new Stairwell(Id(h, DrawRoomId), placed.CenterXMeters, placed.CenterZMeters, IntTrig.Normalize(angle),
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

        // Trunk parçaları (Open birleşimli ayrı hücreler; görünürlük parça parça) ve kavşak holleri.
        private static void AddTrunkCells(
            int worldSeed, WorldSettings settings, SiteCoord coord, in ShaftShape shape, double centerX, double centerZ,
            in SiteLink link, int slot, List<StructureCell> trunks, List<StructureCell> cells)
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

            // Parça sınırları eksen boyunca: a (şaft yüzü), sahibin merkezinden k × 64 m'deki birleşimler, b.
            bool east = direction == SiteDirection.East;
            SiteTrunks.GetJoints(worldSeed, settings, coord, east, out int firstJoint, out int lastJoint);
            int count = SiteTrunks.SegmentCount(firstJoint, lastJoint);
            double axisCenter = east ? centerX : centerZ;
            var bounds = new double[count + 1];
            bounds[0] = east ? a.X : a.Z;
            bounds[count] = east ? b.X : b.Z;
            for (int j = 1; j < count; j++)
            {
                bounds[j] = axisCenter + StructureUnits.ToMeters((firstJoint + j - 1) * SiteTrunks.JointSpacing);
            }

            var ids = new ulong[count];
            for (int j = 0; j < count; j++) ids[j] = SiteTrunks.SegmentId(worldSeed, coord, east, j);

            int otherSlot = SlotOnShaft(worldSeed, settings, other, otherEdge, link.Y);
            var trunkLinks = new List<PortalLink>
            {
                new PortalLink(ids[0], West, shape.Id, slot, DefaultState(ids[0], West)),
                new PortalLink(ids[count - 1], East, otherShape.Id, otherSlot, DefaultState(ids[count - 1], East)),
            };
            for (int j = 0; j + 1 < count; j++) trunkLinks.Add(new PortalLink(ids[j], East, ids[j + 1], West, DefaultState(ids[j], East)));

            // a ve b dış yüzlerdir; her parçanın iç yarı uzunluğu kendi duvarı kadar kısadır.
            double line = east ? (a.Z + b.Z) * 0.5 : (a.X + b.X) * 0.5;
            int angle = SiteMath.AngleOf(direction);
            var segments = new PrismRoom[count];
            var hallRooms = new List<PrismRoom>();
            var hallJoints = new List<int>();
            for (int j = 0; j < count; j++)
            {
                double middle = (bounds[j] + bounds[j + 1]) * 0.5;
                PrismRoom segment = PrismRoom.CreateRectangle(ids[j], 0, 0, CorridorHalfWidth, CorridorHalfWidth, angle, link.Y,
                        CorridorHeight)
                    .WithExactHalfWidth((bounds[j + 1] - bounds[j]) * 0.5 - PrismRoom.WallThicknessMeters)
                    .WithEdge(West, j == 0 ? EdgeState.Door : EdgeState.Open)
                    .WithEdge(East, j == count - 1 ? EdgeState.Door : EdgeState.Open)
                    .MovedToExact(east ? middle : line, east ? line : middle);

                // Ara parça (iki ucu da birleşim): kavşak holü yan kapıyla.
                int joint = firstJoint + j - 1;
                if (j > 0 && j < count - 1 && SiteTrunks.HasHall(worldSeed, coord, east, joint, out int side))
                {
                    int sideEdge = side > 0 ? North : South;
                    segment = segment.WithEdge(sideEdge, EdgeState.Door);
                    footprint.Compute(segment);
                    Vec3 door = footprint.OuterMiddle(sideEdge);
                    Vec3 normal = footprint.Normals[sideEdge];
                    double offset = PrismRoom.WallThicknessMeters + StructureUnits.ToMeters(SiteTrunks.HallHalfAcross);
                    ulong hallId = SiteTrunks.HallId(worldSeed, coord, east, joint);
                    hallRooms.Add(PrismRoom.CreateRectangle(hallId, 0, 0, SiteTrunks.HallHalfAlong, SiteTrunks.HallHalfAcross,
                            angle, link.Y, CorridorHeight)
                        .WithEdge(side > 0 ? South : North, EdgeState.Door)
                        .MovedToExact(door.X + normal.X * offset, door.Z + normal.Z * offset));
                    hallJoints.Add(j);
                    trunkLinks.Add(new PortalLink(ids[j], sideEdge, hallId, side > 0 ? South : North, DefaultState(ids[j], sideEdge)));
                }

                segments[j] = segment;
            }

            PortalLink[] linkArray = trunkLinks.ToArray();
            for (int j = 0; j < count; j++)
            {
                var cell = new StructureCell(ids[j], CellKind.Trunk, segments[j], null, linkArray);
                trunks.Add(cell);
                cells.Add(cell);
            }

            for (int i = 0; i < hallRooms.Count; i++)
            {
                cells.Add(new StructureCell(hallRooms[i].Id, CellKind.TrunkHall, hallRooms[i], null, linkArray));
            }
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
