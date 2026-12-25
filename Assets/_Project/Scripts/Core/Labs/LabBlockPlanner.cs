using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Lab bloklarının kabuğunu yerleştirir (site üretiminde, oda kollarından sonra; kollar değişmez).
    /// Şaftın her 84 m'lik bölümü için yoğunluk zarı atılır; geçerse en çok 3 deneme: eksen yönünde L girişi
    /// ve ucunda blok. Giriş ya da blok bir şeye değerse veya rampa kapıya uğrayamazsa deneme düşer.
    /// Kararlar tamsayıdır; gerçek konumlar yalnızca kapıları hizalar.
    /// </summary>
    public static class LabBlockPlanner
    {
        private const int TriesPerSection = 3;
        private const int MaxDraws = 12;
        private const int MinLegMeters = 8;
        private const int LegRangeMeters = 33;
        private const int HallExtra = 16;         // dönüş holü kollardan her yanda 1 m geniş
        private const int Wall30 = 5;             // 0.3 m, yukarı yuvarlanmış
        private const int Wall50 = 8;             // 0.5 m
        private const int ShapeMargin = 3;        // gerçek konumların yuvarlama payı (1/16 m)
        private const int FloorSlab = 8;
        private const int CeilingSlab = 4;
        private const int MinFloors = 3;
        private const int FloorRange = 10;

        public static void Plan(
            int worldSeed, SiteCoord coord, in ShaftShape shape, double centerX, double centerZ, long half, int worldBottom,
            int minSteps, int maxSteps, List<RampPortal> portals, List<ReservedShape> reserved, List<RampSegment> plan,
            Func<List<RampPortal>, ShaftSpec> specFor, List<LabEntrance> entrances, LabPlanStats stats)
        {
            ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.LabBlocks);
            var usedSlots = new HashSet<int>();
            foreach (RampPortal portal in portals) usedSlots.Add(CellPortal.SlotOf(shape.SectionOf(portal.Y), portal.Edge));

            PrismRoom bare = shape.BareRoom(centerX, centerZ);
            // Şaftın gerçek sabit bölümleri (kapı yuvaları da bunlara göre): bölüm başına bir yoğunluk zarı.
            int sections = shape.SectionCount;
            for (int s = 0; s < sections; s++)
            {
                int yHigh = shape.SectionTop(s);
                int yLow = shape.SectionBottom(s) + 1;
                int kLow = Math.Max(minSteps, -WorldMath.FloorDiv(yHigh, SiteTrunks.Step));
                int kHigh = Math.Min(maxSteps, WorldMath.FloorDiv(-yLow, SiteTrunks.Step));
                if (kLow > kHigh) continue;

                ulong hs = SiteRandom.Draw(hash, s);
                int middleMeters = -(kLow + kHigh) / 2 * SiteTrunks.Step / StructureUnits.PerMeter;
                int density = LabDepthScore.DensityPercent(LabDepthScore.Score(middleMeters, coord.Tier));
                if (SiteRandom.Pick(hs, 0, 100) >= density) continue;

                stats.Wanted++;
                bool placedSpace = false;
                // Kapı yuvası çakışması ucuzdur (TryPlan yok): asıl denemeleri tüketmez, en çok MaxDraws çekiliş.
                int tries = 0;
                for (int attempt = 0; attempt < MaxDraws && tries < TriesPerSection; attempt++)
                {
                    ulong h = SiteRandom.Draw(hs, 1 + attempt);
                    int slotFailures = stats.SlotFailures;
                    int result = TryPlace(h, entrances.Count, coord, shape, bare, centerX, centerZ, half, worldBottom,
                        kLow, kHigh, portals, reserved, plan, usedSlots, specFor, entrances, stats);
                    if (result == 0)
                    {
                        stats.Placed++;
                        placedSpace = false;
                        break;
                    }

                    placedSpace |= result == 2;
                    if (stats.SlotFailures == slotFailures) tries++;
                }

                if (placedSpace) stats.SkippedForEntrance++;
            }
        }

        // 0 yerleşti, 1 yer yok, 2 yer var ama rampa kapıya uğrayamıyor.
        private static int TryPlace(
            ulong h, int index, SiteCoord coord, in ShaftShape shape, in PrismRoom bare, double centerX, double centerZ,
            long half, int worldBottom, int kLow, int kHigh, List<RampPortal> portals, List<ReservedShape> reserved,
            List<RampSegment> plan, HashSet<int> usedSlots, Func<List<RampPortal>, ShaftSpec> specFor,
            List<LabEntrance> entrances, LabPlanStats stats)
        {
            int d = SiteRandom.Pick(h, 1, 4);
            int p = (d + (SiteRandom.Pick(h, 2, 2) == 0 ? 1 : 3)) % 4;
            int edge = shape.DoorEdge(2 * d);
            int y = -SiteTrunks.Step * (kLow + SiteRandom.Pick(h, 3, kHigh - kLow + 1));
            int slot = CellPortal.SlotOf(shape.SectionOf(y), edge);
            if (IsTooClose(portals, y) || usedSlots.Contains(slot))
            {
                stats.SlotFailures++;
                return 1;
            }

            int floors = MinFloors + SiteRandom.Pick(h, 4, FloorRange);
            int entryFloor = SiteRandom.Pick(h, 5, floors);
            int topFloorY = y + entryFloor * LabBlock.FloorPitch;
            int bottomFloorY = topFloorY - (floors - 1) * LabBlock.FloorPitch;
            int top = topFloorY + Interiors.Stairwell.TopClearance + CeilingSlab;
            if (top > SiteGenerator.SurfaceY - CeilingSlab || bottomFloorY - FloorSlab < worldBottom)
            {
                stats.HeightFailures++;
                return 1;
            }

            int score = LabDepthScore.Score(y / StructureUnits.PerMeter, coord.Tier);
            int tier = LabDepthScore.PickTier(score, SiteRandom.Pick(h, 6, 100));
            int width = LabDepartmentCatalog.CorridorWidthMeters(tier);
            var skeleton = (LabSkeletonKind)SiteRandom.Pick(h, 7, 3);
            CreateLayout(SiteRandom.Draw(h, 30), skeleton, width, out int[] xs, out int[] zs);
            int nx = (zs.Length - 1) / 2;
            int nz = (xs.Length + 1) / 2;

            // Giriş kavşağı: blok ikinci kolun ucundan p yönünde ve şafttan uzağa (d) uzanır.
            int line, column, entryEdge;
            if (p % 2 == 0)
            {
                entryEdge = p == 0 ? 3 : 1;
                column = p == 0 ? 0 : nz - 1;
                line = d == 1 ? 0 : nx - 1;
            }
            else
            {
                entryEdge = p == 1 ? 0 : 2;
                line = p == 1 ? 0 : nx - 1;
                column = d == 0 ? 0 : nz - 1;
            }

            int leg1 = StructureUnits.FromMeters(MinLegMeters + SiteRandom.Pick(h, 8, LegRangeMeters));
            int leg2 = StructureUnits.FromMeters(MinLegMeters + SiteRandom.Pick(h, 9, LegRangeMeters));
            ulong firstId = Id(h, 10);
            ulong cornerId = Id(h, 11);
            ulong secondId = Id(h, 12);
            ulong key = (SiteRandom.Draw(h, 13) & ~0xFFFFUL) | (3UL << 62);
            int backEdge = (d + 3) % 4;
            int turnEdge = (p + 1) % 4;

            // Giriş koridoru bloğun koridoru kadar geniş: kenar Z-hattına dar blokta da sığar.
            int legHalf = width * StructureUnits.PerMeter / 2;
            // Dönüş, kollardan her yanda 1 m geniş küçük bir hol: iki kol birbirine değmez (1 m arayla), kapıyla bağlanır.
            PrismRoom first = RoomAttach.Attach(bare, edge, 3, Corridor(firstId, 90 * d, y, leg1, legHalf, EdgeState.Door, EdgeState.Door));
            PrismRoom cornerTemplate = PrismRoom.CreateRectangle(cornerId, 0, 0, legHalf + HallExtra, legHalf + HallExtra, 0, y,
                    SiteGenerator.CorridorHeight)
                .WithEdge(backEdge, EdgeState.Door).WithEdge(turnEdge, EdgeState.Door);
            PrismRoom corner = RoomAttach.Attach(first, 1, backEdge, cornerTemplate);
            PrismRoom second = RoomAttach.Attach(corner, turnEdge, 3, Corridor(secondId, 90 * p, y, leg2, legHalf, EdgeState.Door, EdgeState.Door));

            // Giriş kavşağının yerinden bloğun yerel orijini.
            int jx0 = Starts(xs)[2 * column];
            int jz0 = Starts(zs)[1 + 2 * line];
            // Giriş holü (2 m) kavşağın dışında: ikinci kol bloğun yüzüne 3 m'den yaklaşmaz.
            int porchLength = LabBlock.PorchLength(entryEdge, zs);
            int porchAlong = porchLength * StructureUnits.PerMeter / 2;
            bool alongX = p % 2 == 0;
            PrismRoom porchTemplate = PrismRoom.CreateRectangle(0, 0, 0, alongX ? porchAlong : legHalf, alongX ? legHalf : porchAlong,
                0, y, LabBlock.RoomHeight, wallCentimeters: LabBlock.WallCentimeters);
            PrismRoom porch = RoomAttach.Attach(second, 1, entryEdge, porchTemplate);
            double porchX = entryEdge == 3 ? jx0 - 2.0 : entryEdge == 1 ? jx0 + width + 2.0 : jx0 + width * 0.5;
            double porchZ = entryEdge == 0 ? jz0 - 1 - porchLength * 0.5 : entryEdge == 2 ? jz0 + width + 1 + porchLength * 0.5 : jz0 + width * 0.5;
            double originX = porch.CenterXMeters - porchX;
            double originZ = porch.CenterZMeters - porchZ;

            int blockId = index;
            var departments = new LabDepartment[floors];
            ulong departmentHash = SiteRandom.Draw(h, 40);
            for (int f = 0; f < floors; f++)
            {
                int group = f / 3;
                ulong g = SiteRandom.Draw(departmentHash, group);
                if (group > 0 && f % 3 == 0 && SiteRandom.Pick(g, 1, 100) < 50)
                {
                    departments[f] = departments[f - 1];
                    continue;
                }

                if (f % 3 != 0)
                {
                    departments[f] = departments[f - 1];
                    continue;
                }

                int floorMeters = (topFloorY - f * LabBlock.FloorPitch) / StructureUnits.PerMeter;
                int floorTier = LabDepthScore.PickTier(LabDepthScore.Score(floorMeters, coord.Tier), SiteRandom.Pick(g, 2, 100));
                departments[f] = LabDepartmentCatalog.InTier(floorTier, SiteRandom.Pick(g, 3, 3));
            }

            int stairCount = 1 + SiteRandom.Pick(h, 20, 2);
            var stairColumns = new int[stairCount];
            var stairNorth = new bool[stairCount];
            for (int k = 0; k < stairCount; k++)
            {
                stairColumns[k] = SiteRandom.Pick(h, 21 + k, nz - 1);
                stairNorth[k] = k == 0;
            }

            ulong porchId = key | (ulong)(entryFloor * LabBlock.PerFloor + LabBlock.PorchLocal);
            var entryLink = new PortalLink(secondId, 1, porchId, entryEdge, DoorId.DefaultState(DoorId.Create(secondId, 1)));
            var block = new LabBlock(key, SiteRandom.Draw(h, 50), blockId, coord.Tier, skeleton, width, xs, zs, floors,
                topFloorY, entryFloor, line, column, entryEdge, entryLink, originX, originZ, stairColumns, stairNorth,
                departments);

            // Çarpışma: yalnızca tamsayılarla (site merkezine göre, 1/16 m), şaft duvarından dışarı zincir.
            // Gerçek konumlar bundan yuvarlama kadar (< ShapeMargin) sapar; kararlar float'a bağlı değildir.
            int bottom = y - FloorSlab, ceiling = y + SiteGenerator.CorridorHeight + CeilingSlab;
            long legOuterHalf = legHalf + Wall30;
            long a0 = shape.OuterApothemToward(2 * d);
            long firstLength = leg1 + 2 * Wall30;
            long cornerOuterHalf = legOuterHalf + HallExtra;
            long cornerAlong = a0 + firstLength + cornerOuterHalf;
            long secondStart = cornerOuterHalf;
            long secondLength = leg2 + 2 * Wall30;
            long porchOuter = porchLength * StructureUnits.PerMeter + 2 * Wall50;
            long junctionCenter = secondStart + secondLength + porchOuter + Wall50 + legHalf;
            ReservedShape firstShape = AxisBox(d, p, a0 + firstLength / 2, 0, firstLength / 2, legOuterHalf, bottom, ceiling);
            ReservedShape cornerShape = AxisBox(d, p, cornerAlong, 0, cornerOuterHalf, cornerOuterHalf, bottom, ceiling);
            ReservedShape secondShape = AxisBox(p, d, secondStart + secondLength / 2, cornerAlong, secondLength / 2, legOuterHalf,
                bottom, ceiling);

            // Blok: giriş kavşağının merkezinden yerel orijin, oradan iç alan + 0.5 m duvar.
            long jx = Dx(d) * cornerAlong + Dx(p) * junctionCenter;
            long jz = Dz(d) * cornerAlong + Dz(p) * junctionCenter;
            long ox = jx - (jx0 * StructureUnits.PerMeter + legHalf);
            long oz = jz - (jz0 * StructureUnits.PerMeter + legHalf);
            long sizeX = (long)block.WidthMeters * StructureUnits.PerMeter + 2 * Wall50;
            long sizeZ = (long)block.DepthMeters * StructureUnits.PerMeter + 2 * Wall50;
            int blockTop = topFloorY + Interiors.Stairwell.TopClearance + CeilingSlab;
            // Holün yanı da kutuya girer.
            block.GetPorchRect(out int px0, out int px1, out int pz0, out int pz1);
            long minX = Math.Min(ox - Wall50, ox + px0 * StructureUnits.PerMeter - Wall50);
            long maxX = Math.Max(ox - Wall50 + sizeX, ox + px1 * StructureUnits.PerMeter + Wall50);
            long minZ = Math.Min(oz - Wall50, oz + pz0 * StructureUnits.PerMeter - Wall50);
            long maxZ = Math.Max(oz - Wall50 + sizeZ, oz + pz1 * StructureUnits.PerMeter + Wall50);
            ReservedShape blockShape = ReservedShape.Box(Floor2(minX + maxX), Floor2(minZ + maxZ),
                (maxX - minX + 1) / 2 + ShapeMargin, (maxZ - minZ + 1) / 2 + ShapeMargin, 0, bottomFloorY - FloorSlab, blockTop);
            long inside = half - SiteGenerator.RegionMargin;
            if (!firstShape.IsInsideSquare(inside) || !cornerShape.IsInsideSquare(inside)
                || !secondShape.IsInsideSquare(inside) || !blockShape.IsInsideSquare(inside))
            {
                stats.CollisionFailures++;
                return 1;
            }

            for (int i = 0; i < reserved.Count; i++)
            {
                ReservedShape other = reserved[i];
                if ((i != 0 && firstShape.Overlaps(other, SiteGenerator.Gap)) || cornerShape.Overlaps(other, SiteGenerator.Gap)
                    || secondShape.Overlaps(other, SiteGenerator.Gap) || blockShape.Overlaps(other, SiteGenerator.Gap))
                {
                    stats.CollisionFailures++;
                    return 1;
                }
            }

            if (blockShape.Overlaps(firstShape, SiteGenerator.Gap) || blockShape.Overlaps(cornerShape, SiteGenerator.Gap))
            {
                stats.CollisionFailures++;
                return 1;
            }

            portals.Add(new RampPortal(edge, y));
            stats.RampPlanCalls++;
            if (!RampPlanner.TryPlan(specFor(portals), portals, plan, out _))
            {
                portals.RemoveAt(portals.Count - 1);
                stats.RampFailures++;
                return 2;
            }

            usedSlots.Add(slot);
            reserved.Add(firstShape);
            reserved.Add(cornerShape);
            reserved.Add(secondShape);
            reserved.Add(blockShape);
            entrances.Add(new LabEntrance(portals.Count - 1, first, corner, second, backEdge, turnEdge, block));
            return 0;
        }

        // İskelete göre ölçüler (metre): xs = [Z-hattı, sütun, ..., Z-hattı], zs = [şerit, X-hattı, ada, ..., şerit].
        private static void CreateLayout(ulong h, LabSkeletonKind skeleton, int width, out int[] xs, out int[] zs)
        {
            int nx, nz, columnMin, columnRange, islandMin, islandRange;
            switch (skeleton)
            {
                case LabSkeletonKind.Ring:
                    nx = 2;
                    nz = 2;
                    columnMin = 24;
                    columnRange = 17;
                    islandMin = 16;
                    islandRange = 9;
                    break;
                case LabSkeletonKind.SpineRibs:
                    nx = 2;
                    nz = 3 + SiteRandom.Pick(h, 1, 2);
                    columnMin = 12;
                    columnRange = 13;
                    islandMin = 10;
                    islandRange = 11;
                    break;
                default:
                    nx = 3 + SiteRandom.Pick(h, 1, 2);
                    nz = 3 + SiteRandom.Pick(h, 2, 2);
                    columnMin = 12;
                    columnRange = 13;
                    islandMin = 8;
                    islandRange = 9;
                    break;
            }

            xs = new int[2 * nz - 1];
            for (int i = 0; i < xs.Length; i++)
            {
                xs[i] = i % 2 == 0 ? width : columnMin + SiteRandom.Pick(h, 10 + i, columnRange);
            }

            zs = new int[2 * nx + 1];
            for (int i = 0; i < zs.Length; i++)
            {
                if (i == 0 || i == zs.Length - 1) zs[i] = 8 + SiteRandom.Pick(h, 40 + i, 5);
                else zs[i] = i % 2 == 1 ? width : islandMin + SiteRandom.Pick(h, 40 + i, islandRange);
            }
        }

        private static int[] Starts(int[] sizes)
        {
            var starts = new int[sizes.Length];
            int position = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                starts[i] = position;
                position += sizes[i] + 1;
            }

            return starts;
        }

        private static PrismRoom Corridor(
            ulong id, int angle, int y, int length, int halfWidth, EdgeState west, EdgeState east) =>
            PrismRoom.CreateRectangle(id, 0, 0, length / 2, halfWidth, IntTrig.Normalize(angle), y, SiteGenerator.CorridorHeight)
                .WithEdge(3, west)
                .WithEdge(1, east);

        private static long Floor2(long value) => value >= 0 ? value / 2 : -((-value + 1) / 2);

        // Eksen yönleri: 0 +X, 1 +Z, 2 -X, 3 -Z.
        private static long Dx(int axis) => axis == 0 ? 1 : axis == 2 ? -1 : 0;
        private static long Dz(int axis) => axis == 1 ? 1 : axis == 3 ? -1 : 0;

        // "along" yönünde (along, across) merkezli, yarı boyları payla büyütülmüş kutu.
        private static ReservedShape AxisBox(
            int alongAxis, int acrossAxis, long along, long across, long halfAlong, long halfAcross, int bottom, int top)
        {
            long x = Dx(alongAxis) * along + Dx(acrossAxis) * across;
            long z = Dz(alongAxis) * along + Dz(acrossAxis) * across;
            bool alongX = alongAxis % 2 == 0;
            long hx = (alongX ? halfAlong : halfAcross) + ShapeMargin;
            long hz = (alongX ? halfAcross : halfAlong) + ShapeMargin;
            return ReservedShape.Box(x, z, hx, hz, 0, bottom, top);
        }

        private static bool IsTooClose(List<RampPortal> portals, int y)
        {
            foreach (RampPortal portal in portals)
            {
                if (Math.Abs(portal.Y - y) < SiteGenerator.MinPortalSpacing) return true;
            }

            return false;
        }

        private static ulong Id(ulong hash, int draw) => SiteRandom.Draw(hash, draw) | (1UL << 63);
    }
}
