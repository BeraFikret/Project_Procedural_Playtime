using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Odaların yüzlerini üretir ve verilen yarı açık [min, max) bölgeye kırpar. Her oda iki kabuktan
    /// oluşur: içten görünen iç kabuk ve dıştan görünen dış kabuk; açıklıklar ikisini birbirine bağlar.
    /// Tamponlarını yeniden kullanır; thread-safe değildir.
    /// </summary>
    public sealed class StructureGeometryBuilder
    {
        private static readonly Vec3 Up = new Vec3(0.0, 1.0, 0.0);
        private static readonly Vec3 Down = new Vec3(0.0, -1.0, 0.0);

        private readonly RoomFootprint footprint = new RoomFootprint();
        private readonly PolygonClipper clipper = new PolygonClipper();
        private readonly Vec3[] polygon = new Vec3[StructureUnits.MaxSides];
        private readonly List<ConvexSolid> interiorSolids = new List<ConvexSolid>();
        private readonly WallOpeningSpan[] spans = new WallOpeningSpan[CellPortal.MaxExtraOpenings + 1];
        private readonly List<double> cutsX = new List<double>();
        private readonly List<double> cutsZ = new List<double>();

        // Yalnızca Build süresince geçerlidir.
        private StructureGeometry output;
        private Aabb region;
        private bool isLod;
        private bool separateRails;

        /// <summary>
        /// Merdiven boşluğunun korkuluk katıları RailWalls'a ayrılsın mı (kit korkuluğu çizilirken gizlenebilsinler)?
        /// </summary>
        public bool SeparateRails { get; set; }

        /// <summary>geometry'yi temizleyip odaların bu bölgeye düşen yüzleriyle doldurur.</summary>
        public void Build(List<PrismRoom> rooms, Aabb region, StructureGeometry geometry)
        {
            if (rooms == null) throw new ArgumentNullException(nameof(rooms));

            output = geometry ?? throw new ArgumentNullException(nameof(geometry));
            this.region = region;
            output.Clear();

            // Plakalarda önce bütün yukarı bakan yüzler gelir; iki bölüm ayrı materyalle çizilir.
            for (int i = 0; i < rooms.Count; i++) AddWallsAndUpFaces(rooms[i]);
            output.PlateUpIndexCount = output.Plates.IndexCount;
            for (int i = 0; i < rooms.Count; i++) AddDownFaces(rooms[i]);
            output = null;
        }

        /// <summary>
        /// geometry'yi temizleyip yalnızca bu hücrenin bölgeye düşen yüzleriyle doldurur. lod: uzak görünüm;
        /// ayrıntılar (korkuluk, basamak) atlanır, merdivenin eğik yüzeyi basamakların yerine çizilir.
        /// </summary>
        public void Build(StructureCell cell, Aabb region, StructureGeometry geometry, bool lod = false)
        {
            if (cell == null) throw new ArgumentNullException(nameof(cell));

            output = geometry ?? throw new ArgumentNullException(nameof(geometry));
            this.region = region;
            isLod = lod;
            output.Clear();
            separateRails = SeparateRails && cell.Kind == CellKind.Stairwell;
            interiorSolids.Clear();
            cell.Interior?.AddSolids(region, interiorSolids);

            // Dikey arama: yalnızca bölgenin yüksekliğine değen odalar ve katılar gezilir; sıra aynı kalır.
            AddRooms(cell, true);
            AddSolids(cell, true);
            for (int i = 0; i < interiorSolids.Count; i++) AddSolid(interiorSolids[i], true);
            output.PlateUpIndexCount = output.Plates.IndexCount;
            AddRooms(cell, false);
            AddSolids(cell, false);
            for (int i = 0; i < interiorSolids.Count; i++) AddSolid(interiorSolids[i], false);
            interiorSolids.Clear();
            output.ComposeSplit();
            output = null;
        }

        private void AddRooms(StructureCell cell, bool wallsAndUpFaces)
        {
            IReadOnlyList<PrismRoom> rooms = cell.Rooms;
            VerticalRuns runs = cell.RoomRuns;
            for (int run = 0; run < runs.RunCount; run++)
            {
                runs.GetRange(run, region.Min.Y, region.Max.Y, out int start, out int end);
                for (int i = start; i < end; i++)
                {
                    if (wallsAndUpFaces) AddWallsAndUpFaces(rooms[i]);
                    else AddDownFaces(rooms[i]);
                }
            }
        }

        private void AddSolids(StructureCell cell, bool wallsAndUpFaces)
        {
            IReadOnlyList<ConvexSolid> solids = cell.Solids;
            VerticalRuns runs = cell.SolidRuns;
            for (int run = 0; run < runs.RunCount; run++)
            {
                runs.GetRange(run, region.Min.Y, region.Max.Y, out int start, out int end);
                for (int i = start; i < end; i++) AddSolid(solids[i], wallsAndUpFaces);
            }
        }

        // Yürünebilir katının üstü ve altı döşemedir ("Ground" layer); geri kalan her yüz duvardır. Yalnızca
        // çizilen ve yalnızca çarpışan katılar kendi tamponlarına, ilk geçişte gider.
        private void AddSolid(ConvexSolid solid, bool wallsAndUpFaces)
        {
            if (!solid.Bounds.TouchesRegion(region)) return;
            if (isLod && (solid.IsDetail || solid.Role == SolidRole.Visual || solid.Role == SolidRole.Guard)) return;

            IReadOnlyList<ConvexFace> faces = solid.Faces;
            if (solid.Role != SolidRole.Both && !isLod)
            {
                if (!wallsAndUpFaces) return;

                for (int i = 0; i < faces.Count; i++)
                {
                    ConvexFace face = faces[i];
                    MeshBuffer buffer = solid.Role == SolidRole.Collision ? output.CollisionOnly : solid.Role == SolidRole.Guard ? output.GuardWalls
                        : face.Normal.Y > 0.5 ? output.VisualPlates : output.VisualWalls;
                    for (int k = 0; k < face.Count; k++) polygon[k] = face.Corner(k);
                    if (solid.IsSmooth(i)) EmitSmooth(buffer, face, solid);
                    else Emit(buffer, face.Count, face.Normal);
                }

                return;
            }

            bool isSeparateRail = separateRails && solid.IsRail;
            for (int i = 0; i < faces.Count; i++)
            {
                ConvexFace face = faces[i];
                bool isDown = solid.IsWalkable && face.Normal.Y < -0.5;
                if (isDown == wallsAndUpFaces) continue;

                bool isPlate = isDown || (solid.IsWalkable && face.Normal.Y > 0.5);
                for (int k = 0; k < face.Count; k++) polygon[k] = face.Corner(k);
                if (solid.IsSmooth(i)) EmitSmooth(output.Walls, face, solid);
                else Emit(isPlate ? output.Plates : isSeparateRail ? output.RailWalls : output.Walls, face.Count, face.Normal);
            }
        }

        private void AddWallsAndUpFaces(in PrismRoom room)
        {
            if (!room.Bounds.TouchesRegion(region)) return;

            footprint.Compute(room);
            GetHeights(room, out double bottom, out double floor, out double ceiling, out double top);
            bool hasExtras = room.ExtraOpenings.Count > 0;
            if (room.HasFloor) AddCap(room, footprint.Inner, floor, Up, OpeningSurface.Floor);
            if (room.HasCeiling) AddCap(room, footprint.Outer, top, Up, OpeningSurface.Ceiling);
            if (hasExtras) AddHoleFrames(room, bottom, floor, ceiling, top);
            for (int edge = 0; edge < footprint.Count; edge++)
            {
                EdgeState state = room.GetEdge(edge);
                if (hasExtras && HasWallOpening(room, edge)) AddMultiOpeningEdge(room, edge, state, bottom, floor, ceiling, top);
                else if (state == EdgeState.Open) AddOpenEdge(room, edge, bottom, floor, ceiling, top);
                else if (state == EdgeState.Solid) AddSolidEdge(room, edge, bottom, floor, ceiling, top);
                else AddOpeningEdge(room, edge, state == EdgeState.Door, bottom, floor, ceiling, top);
            }
        }

        private void AddDownFaces(in PrismRoom room)
        {
            if (!room.Bounds.TouchesRegion(region)) return;

            footprint.Compute(room);
            GetHeights(room, out double bottom, out _, out double ceiling, out _);
            if (room.HasFloor) AddCap(room, footprint.Outer, bottom, Down, OpeningSurface.Floor);
            if (!room.HasCeiling) return;

            AddCap(room, footprint.Inner, ceiling, Down, OpeningSurface.Ceiling);
            for (int edge = 0; edge < footprint.Count; edge++)
            {
                // Açık kenarda tavan, duvar kalınlığı boyunca dışarıya kadar sürer.
                if (room.GetEdge(edge) == EdgeState.Open) AddWholeSection(output.Plates, edge, ceiling, Down);
            }
        }

        private static void GetHeights(
            in PrismRoom room, out double bottom, out double floor, out double ceiling, out double top)
        {
            floor = room.FloorYMeters;
            ceiling = floor + room.HeightMeters;
            bottom = floor - (room.HasFloor ? PrismRoom.FloorThicknessMeters : 0.0);
            top = ceiling + (room.HasCeiling ? PrismRoom.CeilingThicknessMeters : 0.0);
        }

        private void AddSolidEdge(
            in PrismRoom room, int edge, double bottom, double floor, double ceiling, double top)
        {
            int next = footprint.Next(edge);
            Vec3 outward = footprint.Normals[edge];
            AddVertical(footprint.Inner[edge], footprint.Inner[next], floor, ceiling, outward * -1.0);
            AddVertical(footprint.Outer[edge], footprint.Outer[next], bottom, top, outward);

            // Plaka yoksa duvarın altı / üstü açıkta kalır.
            if (!room.HasFloor) AddWholeSection(output.Walls, edge, floor, Down);
            if (!room.HasCeiling) AddWholeSection(output.Walls, edge, ceiling, Up);
        }

        // Duvar yok: dışarıdan yalnızca plakaların kenarı, yanlardan komşu duvarların kesiti görünür.
        private void AddOpenEdge(
            in PrismRoom room, int edge, double bottom, double floor, double ceiling, double top)
        {
            int next = footprint.Next(edge);
            Vec3 outward = footprint.Normals[edge];
            AddVertical(footprint.Outer[edge], footprint.Outer[next], bottom, floor, outward);
            AddVertical(footprint.Outer[edge], footprint.Outer[next], ceiling, top, outward);
            if (room.HasFloor) AddWholeSection(output.Plates, edge, floor, Up);

            Vec3 along = footprint.Along(edge);
            if (room.GetEdge(footprint.Previous(edge)) != EdgeState.Open) AddMiterFace(edge, floor, ceiling, along);
            if (room.GetEdge(next) != EdgeState.Open) AddMiterFace(next, floor, ceiling, along * -1.0);
        }

        private void AddOpeningEdge(
            in PrismRoom room, int edge, bool isDoor, double bottom, double floor, double ceiling, double top)
        {
            int next = footprint.Next(edge);
            Vec3 innerA = footprint.Inner[edge];
            Vec3 innerB = footprint.Inner[next];
            Vec3 outerA = footprint.Outer[edge];
            Vec3 outerB = footprint.Outer[next];
            Vec3 outward = footprint.Normals[edge];
            room.GetOpeningHeights(edge, out double sill, out double lintel);
            bool startsAtFloor = sill <= floor;
            footprint.GetOpening(
                edge, PrismRoom.OpeningWidth(isDoor ? EdgeState.Door : EdgeState.Window),
                out Vec3 innerLeft, out Vec3 innerRight, out Vec3 outerLeft, out Vec3 outerRight);

            AddFaceAround(innerA, innerLeft, innerRight, innerB, floor, sill, lintel, ceiling, outward * -1.0);
            AddFaceAround(outerA, outerLeft, outerRight, outerB, bottom, sill, lintel, top, outward);

            // Açıklığın yan yüzleri, üstü ve altı. Kapının altı yürünen döşemedir.
            Vec3 along = footprint.Along(edge);
            AddVertical(innerLeft, outerLeft, sill, lintel, along);
            AddVertical(innerRight, outerRight, sill, lintel, along * -1.0);
            AddSection(output.Walls, innerLeft, innerRight, outerRight, outerLeft, lintel, Down);
            if (!isDoor) AddSection(output.Walls, innerLeft, innerRight, outerRight, outerLeft, sill, Up);
            else if (room.HasFloor || !startsAtFloor)
            {
                AddSection(output.Plates, innerLeft, innerRight, outerRight, outerLeft, sill, Up);
            }

            if (!room.HasCeiling) AddWholeSection(output.Walls, edge, ceiling, Up);
            if (room.HasFloor) return;

            if (!startsAtFloor)
            {
                AddWholeSection(output.Walls, edge, floor, Down);
                return;
            }

            AddSection(output.Walls, innerA, innerLeft, outerLeft, outerA, floor, Down);
            AddSection(output.Walls, innerRight, innerB, outerB, outerRight, floor, Down);
        }

        // Dikdörtgen açıklığın çevresindeki duvar yüzü: sol, sağ, alt ve üst parçalar.
        private void AddFaceAround(
            Vec3 a, Vec3 left, Vec3 right, Vec3 b, double bottom, double sill, double lintel, double top, Vec3 normal)
        {
            AddVertical(a, left, bottom, top, normal);
            AddVertical(right, b, bottom, top, normal);
            AddVertical(left, right, bottom, sill, normal);
            AddVertical(left, right, lintel, top, normal);
        }

        // Köşenin gönye çizgisindeki duvar kesiti; normali bu çizgiye dik ve açık kenara doğrudur.
        private void AddMiterFace(int corner, double bottom, double top, Vec3 toward)
        {
            Vec3 inner = footprint.Inner[corner];
            Vec3 outer = footprint.Outer[corner];
            Vec3 side = outer - inner;
            double length = Math.Sqrt(Vec3.Dot(side, side));
            var normal = new Vec3(side.Z / length, 0.0, -side.X / length);
            AddVertical(inner, outer, bottom, top, Vec3.Dot(normal, toward) >= 0.0 ? normal : normal * -1.0);
        }

        private void AddCap(in PrismRoom room, Vec3[] corners, double y, Vec3 normal, OpeningSurface surface)
        {
            if (!HasHole(room, surface))
            {
                for (int i = 0; i < footprint.Count; i++) polygon[i] = At(corners[i], y);
                Emit(output.Plates, footprint.Count, normal);
                return;
            }

            // Delikli plaka (oda eksenlere hizalı dikdörtgendir): deliklerin kenarlarından geçen çizgilerle
            // ızgaraya bölünür, delikte kalmayan her satır parçası tek dörtgen olur.
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            for (int i = 0; i < footprint.Count; i++)
            {
                x0 = Math.Min(x0, corners[i].X);
                x1 = Math.Max(x1, corners[i].X);
                z0 = Math.Min(z0, corners[i].Z);
                z1 = Math.Max(z1, corners[i].Z);
            }

            cutsX.Clear();
            cutsZ.Clear();
            cutsX.Add(x0);
            cutsX.Add(x1);
            cutsZ.Add(z0);
            cutsZ.Add(z1);
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                if (extras[i].Surface != surface) continue;

                GetHole(room, extras[i], out double hx0, out double hx1, out double hz0, out double hz1);
                cutsX.Add(hx0);
                cutsX.Add(hx1);
                cutsZ.Add(hz0);
                cutsZ.Add(hz1);
            }

            cutsX.Sort();
            cutsZ.Sort();
            for (int j = 0; j + 1 < cutsZ.Count; j++)
            {
                double za = cutsZ[j], zb = cutsZ[j + 1];
                if (zb <= za) continue;

                // Satırdaki ardışık dolu hücreler tek dörtgen olur.
                double runFrom = 0.0, runTo = 0.0;
                bool inRun = false;
                for (int i = 0; i + 1 < cutsX.Count; i++)
                {
                    double xa = cutsX[i], xb = cutsX[i + 1];
                    if (xb <= xa) continue;

                    if (InsideHole(room, surface, (xa + xb) * 0.5, (za + zb) * 0.5))
                    {
                        if (inRun) EmitRect(runFrom, runTo, za, zb, y, normal);
                        inRun = false;
                        continue;
                    }

                    if (!inRun) runFrom = xa;
                    runTo = xb;
                    inRun = true;
                }

                if (inRun) EmitRect(runFrom, runTo, za, zb, y, normal);
            }
        }

        private void EmitRect(double x0, double x1, double z0, double z1, double y, Vec3 normal)
        {
            polygon[0] = new Vec3(x0, y, z0);
            polygon[1] = new Vec3(x1, y, z0);
            polygon[2] = new Vec3(x1, y, z1);
            polygon[3] = new Vec3(x0, y, z1);
            Emit(output.Plates, 4, normal);
        }

        private static bool HasHole(in PrismRoom room, OpeningSurface surface)
        {
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                if (extras[i].Surface == surface) return true;
            }

            return false;
        }

        private static bool HasWallOpening(in PrismRoom room, int edge)
        {
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                if (extras[i].Surface == OpeningSurface.Wall && extras[i].Edge == edge) return true;
            }

            return false;
        }

        private static bool InsideHole(in PrismRoom room, OpeningSurface surface, double x, double z)
        {
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                if (extras[i].Surface != surface) continue;

                GetHole(room, extras[i], out double x0, out double x1, out double z0, out double z1);
                if (x > x0 && x < x1 && z > z0 && z < z1) return true;
            }

            return false;
        }

        /// <summary>Deliğin dünya sınırları (metre).</summary>
        internal static void GetHole(in PrismRoom room, in RoomOpening opening, out double x0, out double x1, out double z0, out double z1)
        {
            // Tam merkez (ince konum dahil): delik plakayla, çerçeve ve kanat da delikle tam hizalı kalır.
            PortalSockets.HoleOffset(room, opening, out int u, out int v, out int sizeX, out int sizeZ);
            x0 = room.CenterXMeters + StructureUnits.ToMeters(u) - sizeX / 200.0;
            x1 = x0 + sizeX / 100.0;
            z0 = room.CenterZMeters + StructureUnits.ToMeters(v) - sizeZ / 200.0;
            z1 = z0 + sizeZ / 100.0;
        }

        // Deliğin plaka kalınlığı boyunca dört iç yüzü; normaller deliğin ortasına bakar.
        private void AddHoleFrames(in PrismRoom room, double bottom, double floor, double ceiling, double top)
        {
            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                RoomOpening opening = extras[i];
                if (!opening.IsHorizontal) continue;

                GetHole(room, opening, out double x0, out double x1, out double z0, out double z1);
                bool isFloor = opening.Surface == OpeningSurface.Floor;
                double low = isFloor ? bottom : ceiling, high = isFloor ? floor : top;
                AddVertical(new Vec3(x0, 0, z0), new Vec3(x1, 0, z0), low, high, new Vec3(0, 0, 1));
                AddVertical(new Vec3(x1, 0, z0), new Vec3(x1, 0, z1), low, high, new Vec3(-1, 0, 0));
                AddVertical(new Vec3(x1, 0, z1), new Vec3(x0, 0, z1), low, high, new Vec3(0, 0, -1));
                AddVertical(new Vec3(x0, 0, z1), new Vec3(x0, 0, z0), low, high, new Vec3(1, 0, 0));
            }
        }

        // Birden çok açıklıklı duvar (M7): asıl açıklık ve ek açıklıklar kenar boyunca sıralanır; aralarında tam
        // boy duvar, her açıklığın altında ve üstünde parça, yanlarda, üstte ve altta kalınlık yüzleri.
        // Zeminsiz ya da tavansız bölümde açıklık kesite değmez (PrismRoom.WithOpening denetler).
        private void AddMultiOpeningEdge(
            in PrismRoom room, int edge, EdgeState state, double bottom, double floor, double ceiling, double top)
        {
            int count = 0;
            if (state == EdgeState.Door || state == EdgeState.Window)
            {
                room.GetOpeningHeights(edge, out double sill, out double lintel);
                double half = PrismRoom.OpeningWidth(state) * 0.5;
                spans[count++] = new WallOpeningSpan(-half, half, sill, lintel, state == EdgeState.Door);
            }

            IReadOnlyList<RoomOpening> extras = room.ExtraOpenings;
            for (int i = 0; i < extras.Count; i++)
            {
                RoomOpening opening = extras[i];
                if (opening.Surface != OpeningSurface.Wall || opening.Edge != edge) continue;

                double center = StructureUnits.ToMeters(opening.Offset), half = opening.Width / 200.0;
                double sill = floor + StructureUnits.ToMeters(opening.Sill);
                spans[count++] = new WallOpeningSpan(center - half, center + half, sill, sill + opening.Height / 100.0,
                    opening.IsWalkable || CorridorTurn.IsFullHeight(room, opening));
            }

            Array.Sort(spans, 0, count, WallOpeningSpan.ByLow);
            int next = footprint.Next(edge);
            Vec3 outward = footprint.Normals[edge];
            Vec3 along = footprint.Along(edge);
            Vec3 innerMiddle = (footprint.Inner[edge] + footprint.Inner[next]) * 0.5;
            Vec3 outerMiddle = footprint.OuterMiddle(edge);
            Vec3 innerFrom = footprint.Inner[edge], outerFrom = footprint.Outer[edge];
            for (int i = 0; i < count; i++)
            {
                WallOpeningSpan span = spans[i];
                Vec3 innerLeft = innerMiddle + along * span.Low, innerRight = innerMiddle + along * span.High;
                Vec3 outerLeft = outerMiddle + along * span.Low, outerRight = outerMiddle + along * span.High;
                if (Apart(innerFrom, innerLeft)) AddVertical(innerFrom, innerLeft, floor, ceiling, outward * -1.0);
                AddVertical(outerFrom, outerLeft, bottom, top, outward);
                AddVertical(innerLeft, innerRight, floor, span.Sill, outward * -1.0);
                AddVertical(innerLeft, innerRight, span.Lintel, ceiling, outward * -1.0);
                AddVertical(outerLeft, outerRight, bottom, span.Sill, outward);
                AddVertical(outerLeft, outerRight, span.Lintel, top, outward);
                AddVertical(innerLeft, outerLeft, span.Sill, span.Lintel, along);
                AddVertical(innerRight, outerRight, span.Sill, span.Lintel, along * -1.0);
                AddSection(output.Walls, innerLeft, innerRight, outerRight, outerLeft, span.Lintel, Down);
                AddSection(span.IsWalkable ? output.Plates : output.Walls, innerLeft, innerRight, outerRight, outerLeft, span.Sill, Up);
                innerFrom = innerRight;
                outerFrom = outerRight;
            }

            if (Apart(innerFrom, footprint.Inner[next])) AddVertical(innerFrom, footprint.Inner[next], floor, ceiling, outward * -1.0);
            AddVertical(outerFrom, footprint.Outer[next], bottom, top, outward);

            // Üst üste konan şaft bölümünde plaka yoksa duvarın altı / üstü açıkta kalır (açıklıklar kesite değmez).
            if (!room.HasFloor) AddWholeSection(output.Walls, edge, floor, Down);
            if (!room.HasCeiling) AddWholeSection(output.Walls, edge, ceiling, Up);
        }

        // Tam kesit açıklık köşeye dayanır: sıfır enli duvar parçası çizilmez.
        private static bool Apart(Vec3 a, Vec3 b) => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z) > 1e-6;

        // Kenarın duvar kalınlığı kadarlık yatay kesiti (iç kenardan dış kenara).
        private void AddWholeSection(MeshBuffer buffer, int edge, double y, Vec3 normal)
        {
            int next = footprint.Next(edge);
            AddSection(
                buffer, footprint.Inner[edge], footprint.Inner[next], footprint.Outer[next], footprint.Outer[edge],
                y, normal);
        }

        private void AddSection(MeshBuffer buffer, Vec3 a, Vec3 b, Vec3 c, Vec3 d, double y, Vec3 normal)
        {
            polygon[0] = At(a, y);
            polygon[1] = At(b, y);
            polygon[2] = At(c, y);
            polygon[3] = At(d, y);
            Emit(buffer, 4, normal);
        }

        private void AddVertical(Vec3 a, Vec3 b, double bottom, double top, Vec3 normal)
        {
            if (top <= bottom) return;

            polygon[0] = At(a, bottom);
            polygon[1] = At(b, bottom);
            polygon[2] = At(b, top);
            polygon[3] = At(a, top);
            Emit(output.Walls, 4, normal);
        }

        private void Emit(MeshBuffer buffer, int count, Vec3 normal)
        {
            int clipped = clipper.Clip(polygon, count, region);
            if (clipped > 0) buffer.AddPolygon(clipper.Result, clipped, normal, region.Min);
        }

        private void EmitSmooth(MeshBuffer buffer, in ConvexFace face, ConvexSolid solid)
        {
            int clipped = clipper.Clip(polygon, face.Count, region);
            if (clipped > 0) buffer.AddSmoothPolygon(clipper.Result, clipped, face.Normal, region.Min, solid.SmoothCenter, solid.SmoothAxis);
        }

        private static Vec3 At(Vec3 corner, double y) => new Vec3(corner.X, y, corner.Z);
    }
}
