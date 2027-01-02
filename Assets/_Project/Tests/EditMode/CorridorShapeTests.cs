using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Koridor biçimleri (DESIGN.md bölüm 25), 10 seed × 500 açılış: düz kapılı çıkmaz yok, kapısız uçlar, kavisli dönüşler,
    /// S bağlantılar, sığınak kesitleri; katıların kiti, yolu ve kapıları kesmediği; içeriden dışarıya delik olmadığı.
    /// </summary>
    public sealed class CorridorShapeTests
    {
        private const int Openings = 500;
        private const double MaxEmpty = 15.0;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        private GrowthCatalog catalog;
        private KitSet kit;

        [OneTimeSetUp]
        public void Load()
        {
            catalog = SceneModules.LoadFacilityCatalog(out _);
            kit = AssetDatabase.LoadAssetAtPath<KitSet>("Assets/_Project/Models/Kit/Koridor_Kiti.asset");
        }

        [Test]
        public void TenSeeds_500Openings_ShapesAreSeen_AndNoStraightDeadEndBehindEndDoor()
        {
            var problems = new List<string>();
            int curvedTotal = 0, otherTotal = 0, shifts = 0, octagons = 0, vaults = 0, locks = 0, decisions = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed);
                locks += engine.Ledger.Entries.Count(e => e.Outcome == GrowthOutcome.Locked);
                decisions += engine.Ledger.Entries.Count;
                FacilityState state = engine.Ledger.Facility;
                int blind = 0, blindLong = 0, curved = 0, chamfer = 0, sharp = 0, shift = 0, octagon = 0, vault = 0, shortTurns = 0, links = 0;
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (piece.ModulePlacement != null || !(piece.Shape is ModuleGrowthShape shape) || !state.TryGetPiece(piece.Index, out FacilityPieceInfo info)) continue;

                    if (shape.Profile == CorridorProfile.Octagon) octagon++;
                    if (shape.Profile == CorridorProfile.Vault) vault++;
                    bool isOld = state.TryGetSector(info.Sector, out FacilitySector sector) && sector.IsOld;
                    if (shape.Profile > CorridorProfile.Plain && !isOld) problems.Add($"seed {seed} {piece}: eski olmayan sektörde sığınak kesiti");
                    if (isOld && info.Kind is FacilityPieceKind.MainCorridor or FacilityPieceKind.SideCorridor && isOld && shape.Profile != sector.Profile) problems.Add($"seed {seed} {piece}: eski sektörde düz kesit");

                    int turns = 0;
                    foreach (StructureCell cell in piece.Cells)
                    {
                        if (!CorridorTurn.TryGet(cell.Rooms[0], out CorridorTurn turn)) continue;
                        if (turn.IsCurved) { curved++; turns++; }
                        else if (turn.RadiusUnits == CorridorTurn.Chamfer) chamfer++;
                    }

                    // Kapılı keskin köşe: birbirine dik değen iki kutu (ikisi de dönüş kutusu değil).
                    for (int i = 0; i + 1 < shape.Boxes.Count; i++)
                    {
                        GridBox a = shape.Boxes[i], b = shape.Boxes[i + 1];
                        bool aLong = a.MaxX - a.MinX >= a.MaxZ - a.MinZ, bLong = b.MaxX - b.MinX >= b.MaxZ - b.MinZ;
                        if (FacilityBuildingMetrics.IsCorridor(info.Kind) && aLong != bLong && !FacilityPaths.IsTurn(shape.Boxes, i) && !FacilityPaths.IsTurn(shape.Boxes, i + 1) &&
                            info.Kind != FacilityPieceKind.Gallery) sharp++;
                    }

                    if (info.Kind == FacilityPieceKind.Link && info.Link == FacilityLinkKind.Horizontal)
                    {
                        links++;
                        if (turns == 2) shift++;
                    }

                    if (info.Kind is FacilityPieceKind.DeadEnd or FacilityPieceKind.Stub && shape.Boxes.Count == 3) shortTurns++;
                    if (IsStraightBehindEndDoor(engine.Ledger, piece, shape)) problems.Add($"seed {seed} {piece}: uç kapısının arkasında düz çıkmaz");
                    if (info.Kind is FacilityPieceKind.MainCorridor or FacilityPieceKind.SideCorridor && shape.Boxes.Count == 1)
                    {
                        int end = shape.Boxes[0].MaxX, last = shape.Sockets.Max(s => s.X);
                        if (last < end)
                        {
                            blind += last > 0 ? 1 : 0;
                            blindLong += end - last > 128 ? 1 : 0;
                            if ((end - last) / 16.0 > MaxEmpty) problems.Add($"seed {seed} {piece}: {(end - last) / 16.0:F1} m boş uç");
                        }
                    }
                }

                TestContext.WriteLine($"seed {seed}: kapısız uç {blind} (8 m'den uzun {blindLong}), kavis {curved}, pah {chamfer}, keskin {sharp}, S bağlantı {shift}/{links}, kısa L {shortTurns}, sekizgen {octagon}, tonoz {vault}; " +
                    $"Lojistik sektörü {state.Sectors.Count(s => s.Area.Id == FacilityCatalog.Lojistik)}, eski {state.Sectors.Count(s => s.IsOld)}");
                if (blind < 1) problems.Add($"seed {seed}: kapısız çıkmaz yok");
                curvedTotal += curved;
                otherTotal += chamfer + sharp;
                shifts += shift;
                octagons += octagon;
                vaults += vault;
            }

            TestContext.WriteLine($"TOPLAM kavis {curvedTotal} (dönüşlerin %{100.0 * curvedTotal / (curvedTotal + otherTotal):F0}'i), S {shifts}, sekizgen {octagons}, tonoz {vaults}; kilit {locks}/{decisions}");
            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(20)));
            Assert.That(locks, Is.LessThanOrEqualTo(decisions * 0.005), "kilit");
            Assert.That(Math.Min(Math.Min(curvedTotal, shifts), Math.Min(octagons, vaults)), Is.GreaterThanOrEqualTo(10), "her çeşit en az 10 kez");
        }

        // Koridorun ucundaki kapının arkasında aynı eksende, başka kapısı olmayan düz koridor mu?
        private static bool IsStraightBehindEndDoor(WorldLedger ledger, GrowthPiece piece, ModuleGrowthShape shape)
        {
            if (piece.Parent == null || shape.Kind != CellKind.Corridor || shape.Sockets.Count != 1 || shape.Boxes.Count != 1) return false;
            if (!ledger.Facility.TryGetPiece(piece.Parent.Index, out FacilityPieceInfo parent) || !FacilityBuildingMetrics.IsCorridor(parent.Kind)) return false;

            Aabb box = piece.Parent.Boxes[Array.IndexOf(piece.Parent.CellIds, piece.Entry.SocketCell)];
            bool alongX = box.Max.X - box.Min.X >= box.Max.Z - box.Min.Z;
            return alongX == ((int)piece.Sockets[piece.Entry.EntrySocket].Facing % 2 == 0);
        }

        [Test]
        public void WriteRead_KeepsProfiles()
        {
            foreach (int seed in new[] { 12345, 2, 99 })
            {
                GrowthEngine engine = Grow(seed);
                var text = new StringWriter();
                engine.Ledger.Write(text);
                WorldLedger read = WorldLedger.Read(new StringReader(text.ToString()), engine.Catalog, engine.Ledger.Facility.Catalog);
                Assert.That(read.Facility.Sectors.Select(s => s.Profile), Is.EqualTo(engine.Ledger.Facility.Sectors.Select(s => s.Profile)));
                Assert.That(read.Pieces.Select(p => p.Template.Id), Is.EqualTo(engine.Ledger.Pieces.Select(p => p.Template.Id)));
            }
        }

        // Kit, kapılar, takipçinin yolu ve baş yüksekliği: hiçbiri yeni katılara girmez.
        [Test]
        public void TenSeeds_SolidsKeepKitDoorsAndPathsClear()
        {
            var problems = new List<string>();
            int solids = 0, parts = 0, edges = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed);
                var planner = new KitPlanner(new KitHistory(seed, engine.Ledger, kit.BuildTable()));
                var nav = new NavGraphBuilder(engine.Ledger);
                nav.Sync(int.MaxValue, true);
                foreach (StructureCell cell in ShapedCells(engine.Ledger))
                {
                    solids += cell.Solids.Count;
                    PrismRoom room = cell.Rooms[0];
                    foreach (KitPlacement p in planner.Plan(cell).Placements)
                    {
                        parts++;
                        Bounds b = kit.BoundsOf(p.Part);
                        Aabb box = p.BoundsOf(new Aabb(new Vec3(b.min.x, b.min.y, b.min.z), new Vec3(b.max.x, b.max.y, b.max.z))).Expanded(-0.01);
                        foreach (ConvexSolid solid in cell.Solids) if (Intersects(solid, box)) { problems.Add($"seed {seed} {cell}: {p} katının içinde"); break; }
                    }

                    foreach (CellPortal portal in cell.Portals)
                    {
                        // Kapının önünde kanat genişliğinde, 0.4 m derinlikte boş hacim.
                        DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out double width, out double height);
                        if (CorridorTurn.IsFullHeight(room, room.ExtraOpenings[portal.Socket.OpeningIndex])) continue;
                        var side = new Vec3(forward.Z, 0, -forward.X) * (width * 0.5 - 0.01);
                        Vec3 near = origin - forward * 0.25, far = near - forward * 0.4 + new Vec3(0, height, 0);
                        Aabb front = Aabb.Union(new Aabb(near - side, near - side), new Aabb(near + side, near + side));
                        front = Aabb.Union(front, Aabb.Union(new Aabb(far - side, far - side), new Aabb(far + side, far + side)));
                        foreach (ConvexSolid solid in cell.Solids) if (Intersects(solid, front.Expanded(-0.01))) { problems.Add($"seed {seed} {cell}: katı kapının önünde {origin}"); break; }
                    }

                    if (!CorridorTurn.TryGet(room, out CorridorTurn _)) CheckHeadroom(seed, cell, problems);
                    edges += CheckPaths(seed, cell, nav.Graph, problems);
                }
            }

            TestContext.WriteLine($"{solids} katı, {parts} kit parçası, {edges} yol kenarı");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
        }

        // Ortadaki 1.8 m'de 2.4 m baş yüksekliği.
        private static void CheckHeadroom(int seed, StructureCell cell, List<string> problems)
        {
            PrismRoom room = cell.Rooms[0];
            bool alongX = CorridorSolids.IsAlongX(room);
            double hx = alongX ? room.HalfWidth / 16.0 - 0.01 : 0.9, hz = alongX ? 0.9 : room.HalfDepth / 16.0 - 0.01;
            var free = new Aabb(new Vec3(room.CenterXMeters - hx, room.FloorYMeters + 0.01, room.CenterZMeters - hz), new Vec3(room.CenterXMeters + hx, room.FloorYMeters + 2.4, room.CenterZMeters + hz));
            foreach (ConvexSolid solid in cell.Solids) if (Intersects(solid, free)) { problems.Add($"seed {seed} {cell}: baş yüksekliği"); return; }
        }

        // Yolun çevresinde takipçinin yarıçapı (0.35 m) kadar boşluk.
        private static int CheckPaths(int seed, StructureCell cell, NavGraph graph, List<string> problems)
        {
            int count = 0;
            for (int a = 0; a < graph.NodeCount; a++)
            {
                if (graph.CellOf(a) != cell.Id) continue;
                for (int e = graph.FirstEdge(a); e >= 0; e = graph.NextEdge(e))
                {
                    int b = graph.EdgeTarget(e);
                    if (graph.CellOf(b) != cell.Id) continue;
                    count++;
                    Vec3 p = graph.PositionOf(a), d = graph.PositionOf(b) - p;
                    int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Vec3.Dot(d, d)) / 0.1));
                    for (int i = 0; i <= steps; i++)
                    {
                        Vec3 at = p + d * (i / (double)steps);
                        var body = new Aabb(at + new Vec3(-0.15, 0.1, -0.15), at + new Vec3(0.15, 1.8, 0.15));
                        foreach (ConvexSolid solid in cell.Solids)
                        {
                            if (!Intersects(solid, body)) continue;
                            problems.Add($"seed {seed} {cell}: yol katıdan geçiyor {at.X:F2},{at.Z:F2}");
                            return count;
                        }
                    }
                }
            }

            return count;
        }

        // İçeriden ışınlar: dönüşte ve sığınak koridorunda dışarıya delik yok; yüzlerin yönü içeri bakar.
        [Test]
        public void RaysFromInside_AlwaysHitAFrontFace()
        {
            var problems = new List<string>();
            var seen = new Dictionary<string, int>();
            int rays = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed);
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (piece.ModulePlacement != null || !(piece.Shape is ModuleGrowthShape shape) || !piece.Cells.Any(c => c.Solids.Count > 0)) continue;

                    string key = $"{shape.Profile} {piece.Cells.Count(c => CorridorTurn.TryGet(c.Rooms[0], out _))} {piece.Cells[0].Rooms[0].Height}";
                    seen.TryGetValue(key, out int n);
                    if (n >= 3) continue;
                    seen[key] = n + 1;

                    // Parçanın bütün hücreleri tek çorba; kapı açıklıkları delik sayılmaz.
                    var soup = new TriangleSoup();
                    var builder = new StructureGeometryBuilder();
                    var doors = new List<Aabb>();
                    foreach (StructureCell cell in piece.Cells)
                    {
                        var geometry = new StructureGeometry();
                        Aabb region = cell.Bounds.Expanded(1.0);
                        builder.Build(cell, region, geometry);
                        soup.Add(geometry.Walls, region.Min);
                        soup.Add(geometry.Plates, region.Min);
                        soup.Add(geometry.VisualWalls, region.Min);
                        soup.Add(geometry.VisualPlates, region.Min);
                        foreach (CellPortal portal in cell.Portals)
                        {
                            DoorPlacement.Get(cell, portal, out Vec3 o, out Vec3 f, out _, out double w, out double h);
                            if (CorridorTurn.IsFullHeight(cell.Rooms[0], cell.Rooms[0].ExtraOpenings[portal.Socket.OpeningIndex])) continue;
                            var s = new Vec3(f.Z, 0, -f.X) * (w * 0.5);
                            doors.Add(Aabb.Union(new Aabb(o - s, o - s), new Aabb(o + s + new Vec3(0, h, 0), o + s + new Vec3(0, h, 0))).Expanded(0.02));
                        }
                    }

                    foreach (StructureCell cell in piece.Cells)
                    {
                        PrismRoom room = cell.Rooms[0];
                        bool isTurn = CorridorTurn.TryGet(room, out CorridorTurn turn), alongX = CorridorSolids.IsAlongX(room);
                        double reach = (alongX ? room.HalfWidth : room.HalfDepth) / 16.0;
                        for (int i = 0; i < 3; i++)
                        {
                            double t = (i - 1) * (reach - 0.15);
                            Vec3 eye = (isTurn ? turn.Middle(0.2 + 0.3 * i) : new Vec3(room.CenterXMeters + (alongX ? t : 0), room.FloorYMeters, room.CenterZMeters + (alongX ? 0 : t))) + new Vec3(0.013, 1.61, 0.017);
                            for (int r = 0; r < 240; r++)
                            {
                                double y = 1.0 - 2.0 * (r + 0.5) / 240, c = Math.Sqrt(1.0 - y * y), a = r * 2.399963;
                                var direction = new Vec3(c * Math.Cos(a), y, c * Math.Sin(a));
                                rays++;
                                if (!Hit(soup, eye, direction, out double distance, out bool front))
                                {
                                    if (!Through(doors, eye, direction, 200.0)) problems.Add($"seed {seed} {cell}: ışın dışarı çıktı {eye.X:F2},{eye.Y:F2},{eye.Z:F2} → {direction.X:F2},{direction.Y:F2},{direction.Z:F2}");
                                }
                                else if (!front && !Through(doors, eye, direction, distance + 0.01)) problems.Add($"seed {seed} {cell}: ışın arka yüze çarptı {distance:F2} m");
                            }
                        }
                    }
                }
            }

            TestContext.WriteLine($"{rays} ışın; {string.Join(", ", seen.Select(s => $"[{s.Key}]×{s.Value}"))}");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
        }

        private static bool Hit(TriangleSoup soup, Vec3 o, Vec3 d, out double distance, out bool front)
        {
            distance = double.MaxValue;
            front = false;
            foreach (TriangleSoup.Triangle t in soup.Triangles)
            {
                Vec3 e1 = t.B - t.A, e2 = t.C - t.A, p = Vec3.Cross(d, e2);
                double det = Vec3.Dot(e1, p);
                if (Math.Abs(det) < 1e-12) continue;
                Vec3 s = o - t.A;
                double u = Vec3.Dot(s, p) / det;
                if (u < -1e-6 || u > 1.000001) continue;
                Vec3 q = Vec3.Cross(s, e1);
                double v = Vec3.Dot(d, q) / det, at = Vec3.Dot(e2, q) / det;
                if (v < -1e-6 || u + v > 1.000001 || at <= 1e-6 || at > distance + 1e-4) continue;

                // Aynı düzlemde ters yöne bakan iki yüz varsa (kaburganın arkası, duvar) bize bakan görünür.
                bool faces = Vec3.Dot(t.Normal, d) < 0.0;
                if (at > distance - 1e-4 && !faces) continue;
                distance = Math.Min(distance, at);
                front = faces;
            }

            return distance < double.MaxValue;
        }

        private static bool Through(List<Aabb> doors, Vec3 o, Vec3 d, double limit)
        {
            foreach (Aabb b in doors)
            {
                double enter = 0.0, exit = limit;
                Clip(o.X, d.X, b.Min.X, b.Max.X, ref enter, ref exit);
                Clip(o.Y, d.Y, b.Min.Y, b.Max.Y, ref enter, ref exit);
                Clip(o.Z, d.Z, b.Min.Z, b.Max.Z, ref enter, ref exit);
                if (enter < exit) return true;
            }

            return false;
        }

        private static void Clip(double o, double d, double low, double high, ref double enter, ref double exit)
        {
            if (Math.Abs(d) < 1e-9) d = 1e-9;
            double a = (low - o) / d, b = (high - o) / d;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
        }

        // Dışbükey katı ile kutu kesişiyor mu (kutunun eksenleri ve katının yüz normalleri ayırıcı eksendir)?
        private static bool Intersects(ConvexSolid solid, in Aabb box)
        {
            if (!WorldLedger.Intersect(solid.Bounds, box, 1e-6)) return false;
            foreach (ConvexFace face in solid.Faces)
            {
                Vec3 n = face.Normal, a = face.Corner(0);
                var nearest = new Vec3(n.X > 0 ? box.Min.X : box.Max.X, n.Y > 0 ? box.Min.Y : box.Max.Y, n.Z > 0 ? box.Min.Z : box.Max.Z);
                if (Vec3.Dot(nearest - a, n) > -1e-6) return false;
            }

            return true;
        }

        private static IEnumerable<StructureCell> ShapedCells(WorldLedger ledger)
        {
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (piece.ModulePlacement != null || !(piece.Shape is ModuleGrowthShape)) continue;
                foreach (StructureCell cell in piece.Cells) if (cell.Solids.Count > 0) yield return cell;
            }
        }

        private readonly Dictionary<int, GrowthEngine> grown = new Dictionary<int, GrowthEngine>();

        private GrowthEngine Grow(int seed)
        {
            if (grown.TryGetValue(seed, out GrowthEngine engine)) return engine;

            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            source.UseGrowth(catalog);
            engine = source.Growth(seed);
            new FacilityExplorer(engine).Open(Openings, false);
            return grown[seed] = engine;
        }
    }
}
