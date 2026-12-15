using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// ChunkData'dan birleşik duvar/plaka mesh'i ve çarpışma kutuları üretir. Tamponlarını yeniden
    /// kullanır; thread-safe değildir.
    /// <para>
    /// Duvarlar kuşbakışı iki parçadan oluşur: kenar parçaları ve onları birleştiren köşe kareleri
    /// (kalınlık x kalınlık). Yalnızca bu birleşimin dış hattı çizilir; bu yüzden köşelerde ve
    /// T kavşaklarında üst üste binen yüz (z-fighting) olmaz.
    /// </para>
    /// </summary>
    public sealed class ChunkGeometryBuilder
    {
        // Rampa kutusunun kalınlığı. Plakadan incedir; üst ucu plakanın içinde kalır.
        private const double RampThicknessMeters = 0.3;

        private readonly WorldSettings settings;
        private readonly int worldSeed;
        private readonly int size;
        private readonly double cellSize;
        private readonly double halfThickness;

        // Chunk + çevresindeki 1 hücrelik şerit: sınırdaki köşeler komşu chunk'ın duvarlarını da görür.
        private readonly int stride;
        private readonly bool[] northWalls;
        private readonly bool[] eastWalls;
        private readonly bool[] coveredCells;

        // Yalnızca Build süresince geçerli olan değerler.
        private ChunkGeometry output;
        private CellCoord originCell;
        private double worldX;
        private double worldY;
        private double worldZ;

        public ChunkGeometryBuilder(WorldSettings settings, int worldSeed)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.worldSeed = worldSeed;
            size = settings.ChunkSizeInCells;
            cellSize = settings.CellSizeMeters;
            halfThickness = settings.WallThicknessMeters * 0.5;
            stride = size + 2;
            northWalls = new bool[stride * stride];
            eastWalls = new bool[stride * stride];
            coveredCells = new bool[size * size];
        }

        /// <summary>geometry'yi temizleyip bu kat-chunk'ın geometrisiyle doldurur.</summary>
        public void Build(ChunkData data, int level, ChunkConnectors connectors, ChunkGeometry geometry)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.SizeInCells != size) throw new ArgumentException("Chunk boyutu ayarlarla uyuşmuyor.", nameof(data));

            output = geometry ?? throw new ArgumentNullException(nameof(geometry));
            output.Clear();
            originCell = WorldMath.ChunkOriginCell(data.Coord, size);
            worldX = originCell.X * cellSize;
            worldY = LevelMath.FloorYOfLevel(settings, level);
            worldZ = originCell.Y * cellSize;

            FillWallGrid(data, level);
            for (int line = 0; line <= size; line++)
            {
                AddWallFaces(WallAxis.North, line, 1);
                AddWallFaces(WallAxis.North, line, -1);
                AddWallFaces(WallAxis.East, line, 1);
                AddWallFaces(WallAxis.East, line, -1);
            }

            for (int line = 1; line <= size; line++)
            {
                AddWallRunBoxes(WallAxis.North, line);
                AddWallRunBoxes(WallAxis.East, line);
            }

            AddCellQuads(connectors.Down, 0.0, 1.0);
            if (connectors.Down.HasValue) AddRamp(connectors.Down.Value);
            output.PlateFloorIndexCount = output.Plates.IndexCount;

            // Her kat kendi tavanının alt yüzünü çizer. Üst katın plakasına bırakılsaydı, üst katta daha
            // küçük yarıçap yüklendiği için uzaktaki tavan görünmezdi.
            AddCellQuads(connectors.FromAbove, settings.WallHeightMeters, -1.0);
            if (connectors.Down.HasValue) AddHoleLip(connectors.Down.Value);
            AddPlateBoxes(connectors.Down);

            if (level == 0)
            {
                double side = size * cellSize;
                double thickness = settings.FloorThicknessMeters;
                output.TopCeilingBox = new SurfaceBox(
                    side * 0.5, settings.WallHeightMeters + thickness * 0.5, side * 0.5, side, thickness, side);
            }

            output = null;
        }

        private void FillWallGrid(ChunkData data, int level)
        {
            for (int y = -1; y <= size; y++)
            {
                for (int x = -1; x <= size; x++)
                {
                    int index = GridIndex(x, y);
                    if (x >= 0 && x < size && y >= 0 && y < size)
                    {
                        northWalls[index] = data.HasNorthWall(x, y);
                        eastWalls[index] = data.HasEastWall(x, y);
                        continue;
                    }

                    // Komşunun duvarı saf fonksiyondan gelir; komşu chunk'ın yüklü olması gerekmez.
                    var cell = new CellCoord(originCell.X + x, originCell.Y + y);
                    northWalls[index] = WallRules.HasWall(settings, worldSeed, level, cell, WallAxis.North);
                    eastWalls[index] = WallRules.HasWall(settings, worldSeed, level, cell, WallAxis.East);
                }
            }
        }

        private int GridIndex(int x, int y) => (y + 1) * stride + x + 1;

        // Duvar çizgisi: North için y = line (X boyunca), East için x = line (Z boyunca) doğrusudur.
        // i, çizgi üzerindeki hücre sırasıdır.
        private bool HasEdge(WallAxis axis, int line, int i) =>
            axis == WallAxis.North ? northWalls[GridIndex(i, line - 1)] : eastWalls[GridIndex(line - 1, i)];

        private bool OwnsEdge(int line, int i) => line >= 1 && line <= size && i >= 0 && i < size;

        // Köşe karesi birden çok chunk'ın duvarına değebilir. Sabit sırayla bakılan ilk duvarın chunk'ı
        // sahibidir; böylece kare tam olarak bir kez çizilir.
        private bool OwnsCorner(int x, int y)
        {
            if (HasEdge(WallAxis.North, y, x - 1)) return OwnsEdge(y, x - 1);
            if (HasEdge(WallAxis.North, y, x)) return OwnsEdge(y, x);
            if (HasEdge(WallAxis.East, x, y - 1)) return OwnsEdge(x, y - 1);
            if (HasEdge(WallAxis.East, x, y)) return OwnsEdge(x, y);
            return false;
        }

        // Çizginin bir yanındaki yüzler: köşe ve kenar parçaları sırayla gezilir, bitişik görünenler birleşir.
        private void AddWallFaces(WallAxis axis, int line, int side)
        {
            WallAxis crossAxis = axis == WallAxis.North ? WallAxis.East : WallAxis.North;

            // Köşenin bu yanında dik bir duvar varsa köşe karesinin yüzü onun içinde kalır.
            int crossIndex = side > 0 ? line : line - 1;
            double start = 0.0;
            bool open = false;

            for (int i = 0; i <= size; i++)
            {
                double corner = i * cellSize;
                bool cornerVisible = !HasEdge(crossAxis, i, crossIndex) &&
                    (axis == WallAxis.North ? OwnsCorner(i, line) : OwnsCorner(line, i));
                Continue(cornerVisible, corner - halfThickness);

                bool edgeVisible = OwnsEdge(line, i) && HasEdge(axis, line, i);
                Continue(edgeVisible, corner + halfThickness);
            }

            // Son köşenin ötesi başka chunk'ındır.
            void Continue(bool visible, double position)
            {
                if (visible == open) return;
                if (visible) start = position;
                else AddWallQuad(axis, line, side, start, position);
                open = visible;
            }
        }

        private void AddWallQuad(WallAxis axis, int line, int side, double from, double to)
        {
            double height = settings.WallHeightMeters;
            double plane = line * cellSize + side * halfThickness;
            var up = new Vec3(0.0, height, 0.0);
            double v0 = worldY;
            double v1 = worldY + height;

            if (axis == WallAxis.North)
            {
                output.Walls.AddQuad(
                    new Vec3(from, 0.0, plane), new Vec3(to - from, 0.0, 0.0), up, new Vec3(0.0, 0.0, side),
                    worldX + from, v0, worldX + to, v1);
            }
            else
            {
                output.Walls.AddQuad(
                    new Vec3(plane, 0.0, from), new Vec3(0.0, 0.0, to - from), up, new Vec3(side, 0.0, 0.0),
                    worldZ + from, v0, worldZ + to, v1);
            }
        }

        private void AddWallRunBoxes(WallAxis axis, int line)
        {
            double height = settings.WallHeightMeters;
            double thickness = settings.WallThicknessMeters;
            int runStart = -1;

            for (int i = 0; i <= size; i++)
            {
                bool hasWall = i < size && HasEdge(axis, line, i);
                if (hasWall && runStart < 0) runStart = i;
                if (hasWall || runStart < 0) continue;

                // Köşelerde boşluk kalmasın diye iki uçtan yarım kalınlık taşar.
                double length = (i - runStart) * cellSize + thickness;
                double along = (i + runStart) * 0.5 * cellSize;
                double across = line * cellSize;
                output.AddWallBox(axis == WallAxis.North
                    ? new SurfaceBox(along, height * 0.5, across, length, height, thickness)
                    : new SurfaceBox(across, height * 0.5, along, thickness, height, length));
                runStart = -1;
            }
        }

        // Delik dışındaki her hücre için bir yatay yüz.
        private void AddCellQuads(Ramp? hole, double height, double normalY)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (IsHole(hole, x, y)) continue;

                    double localX = x * cellSize;
                    double localZ = y * cellSize;
                    output.Plates.AddQuad(
                        new Vec3(localX, height, localZ),
                        new Vec3(cellSize, 0.0, 0.0), new Vec3(0.0, 0.0, cellSize), new Vec3(0.0, normalY, 0.0),
                        worldX + localX, worldZ + localZ, worldX + localX + cellSize, worldZ + localZ + cellSize);
                }
            }
        }

        private bool IsHole(Ramp? ramp, int x, int y) =>
            ramp.HasValue && ramp.Value.ContainsCell(new CellCoord(originCell.X + x, originCell.Y + y));

        // Eğik yüzey, çarpışma kutusu ve deliğin yan yüzleri.
        private void AddRamp(Ramp ramp)
        {
            GetRampFrame(ramp, out Vec3 topCenter, out Vec3 along, out Vec3 across);
            double run = Ramp.LengthInCells * cellSize;
            double drop = settings.LevelHeightMeters;
            double slopeLength = Math.Sqrt(run * run + drop * drop);
            double halfWidth = cellSize * 0.5;

            Vec3 slope = along * run - new Vec3(0.0, drop, 0.0);
            Vec3 normal = along * (drop / slopeLength) + new Vec3(0.0, run / slopeLength, 0.0);
            Vec3 corner = topCenter - across * halfWidth;
            double u = WorldAlong(corner, across);
            double v = WorldAlong(corner, along);
            output.Plates.AddQuad(corner, across * cellSize, slope, normal, u, v, u + cellSize, v + slopeLength);

            output.Ramp = new RampBox(
                topCenter + slope * 0.5 - normal * (RampThicknessMeters * 0.5),
                new Vec3(cellSize, RampThicknessMeters, slopeLength),
                Math.Atan2(drop, run) * 180.0 / Math.PI,
                (int)ramp.Direction * 90.0);

            // Yan yüzler korkulukların iç yüzüyle aynı hizadadır; iki katın duvarı arasında oyuk kalmaz.
            double inner = halfWidth - halfThickness;
            double farEnd = run - halfThickness;
            AddHoleSide(topCenter + across * inner, along, farEnd, across * -1.0);
            AddHoleSide(topCenter - across * inner, along, farEnd, across);
            AddHoleSide(topCenter - across * inner, across, 2.0 * inner, along);
            AddHoleSide(topCenter + along * farEnd - across * inner, across, 2.0 * inner, along * -1.0);
        }

        private void AddHoleSide(Vec3 topStart, Vec3 direction, double length, Vec3 normal)
        {
            double thickness = settings.FloorThicknessMeters;
            double u = WorldAlong(topStart, direction);
            output.Plates.AddQuad(
                topStart - new Vec3(0.0, thickness, 0.0), direction * length, new Vec3(0.0, thickness, 0.0), normal,
                u, worldY - thickness, u + length, worldY);
        }

        // Deliğin uzak ucunda üst kat duvarının yarısı boşluğa taşar; bu dar şerit onun altını kapatır.
        private void AddHoleLip(Ramp ramp)
        {
            GetRampFrame(ramp, out Vec3 topCenter, out Vec3 along, out Vec3 across);
            double inner = cellSize * 0.5 - halfThickness;
            double start = Ramp.LengthInCells * cellSize - halfThickness;
            Vec3 corner = topCenter + along * start - across * inner
                - new Vec3(0.0, settings.FloorThicknessMeters, 0.0);
            double u = WorldAlong(corner, across);
            double v = WorldAlong(corner, along);
            output.Plates.AddQuad(
                corner, across * (2.0 * inner), along * halfThickness, new Vec3(0.0, -1.0, 0.0),
                u, v, u + 2.0 * inner, v + halfThickness);
        }

        // topCenter: rampanın üst kenarının ortası. along: yatay iniş yönü. across: ona dik yatay yön.
        private void GetRampFrame(Ramp ramp, out Vec3 topCenter, out Vec3 along, out Vec3 across)
        {
            along = new Vec3(ramp.StepX, 0.0, ramp.StepY);
            across = new Vec3(ramp.StepY, 0.0, -ramp.StepX);
            var cellCenter = new Vec3(
                (ramp.TopCell.X - originCell.X + 0.5) * cellSize, 0.0,
                (ramp.TopCell.Y - originCell.Y + 0.5) * cellSize);
            topCenter = cellCenter - along * (cellSize * 0.5);
        }

        // Yerel noktanın, verilen yatay birim yöndeki dünya koordinatı (UV için).
        private double WorldAlong(Vec3 local, Vec3 direction) =>
            (worldX + local.X) * direction.X + (worldZ + local.Z) * direction.Z;

        // Açgözlü birleştirme: her dikdörtgen önce X, sonra Z boyunca olabildiğince genişler.
        private void AddPlateBoxes(Ramp? hole)
        {
            double thickness = settings.FloorThicknessMeters;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++) coveredCells[y * size + x] = IsHole(hole, x, y);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (coveredCells[y * size + x]) continue;

                    int width = 1;
                    while (x + width < size && !coveredCells[y * size + x + width]) width++;

                    int depth = 1;
                    while (y + depth < size && IsRowFree(x, y + depth, width)) depth++;

                    for (int row = y; row < y + depth; row++)
                    {
                        for (int i = x; i < x + width; i++) coveredCells[row * size + i] = true;
                    }

                    output.AddPlateBox(new SurfaceBox(
                        (x + width * 0.5) * cellSize, -thickness * 0.5, (y + depth * 0.5) * cellSize,
                        width * cellSize, thickness, depth * cellSize));
                }
            }
        }

        private bool IsRowFree(int x, int y, int width)
        {
            for (int i = x; i < x + width; i++)
            {
                if (coveredCells[y * size + i]) return false;
            }

            return true;
        }
    }
}
