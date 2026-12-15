using System;
using System.Collections.Generic;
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

        // Zemin ve tavan yüzü çizilmeyecek hücreler (rampa delikleri ve hacimler).
        private readonly bool[] floorHoles;
        private readonly bool[] ceilingHoles;
        private readonly List<VolumeSpec> volumes = new List<VolumeSpec>(8);

        // Plaka kutuları için: deliklerin dikdörtgenleri, kenar çizgileri ve dolan gözler.
        private readonly List<(double MinX, double MinZ, double MaxX, double MaxZ)> holes =
            new List<(double MinX, double MinZ, double MaxX, double MaxZ)>(8);
        private readonly List<double> linesX = new List<double>(16);
        private readonly List<double> linesZ = new List<double>(16);
        private readonly List<bool> covered = new List<bool>(256);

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
            floorHoles = new bool[size * size];
            ceilingHoles = new bool[size * size];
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

            VolumeRules.CollectVolumes(settings, worldSeed, new LevelChunkCoord(level, data.Coord), volumes);
            FillHoleGrids(level, connectors);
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

            AddCellQuads(floorHoles, 0.0, 1.0);
            if (connectors.Down.HasValue) AddRamp(connectors.Down.Value);
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].FloorLevel == level) AddVolumeFascia(volumes[i]);
                else AddVolumeHoleRim(volumes[i], level);
            }

            output.PlateFloorIndexCount = output.Plates.IndexCount;

            // Her kat kendi tavanının alt yüzünü çizer. Üst katın plakasına bırakılsaydı, üst katta daha
            // küçük yarıçap yüklendiği için uzaktaki tavan görünmezdi.
            if (level > 0) AddCellQuads(ceilingHoles, settings.WallHeightMeters, -1.0);
            if (connectors.Down.HasValue) AddHoleLip(connectors.Down.Value);
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].FloorLevel != level) AddRimStrips(volumes[i], -settings.FloorThicknessMeters, -1.0);
                else if (volumes[i].TopLevel > 0) AddVolumeCeiling(volumes[i]);
            }

            // En üst katın tavanı (kat 0'a uzanan hacimlerinki dahil) ayrı materyalle çizilir.
            output.PlateTopCeilingIndexStart = output.Plates.IndexCount;
            if (level == 0) AddCellQuads(ceilingHoles, settings.WallHeightMeters, -1.0);
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].FloorLevel == level && volumes[i].TopLevel == 0) AddVolumeCeiling(volumes[i]);
            }

            AddPlateBoxes(level, connectors);

            if (level == 0)
            {
                double side = size * cellSize;
                double thickness = settings.FloorThicknessMeters;
                output.TopCeilingBox = new SurfaceBox(
                    side * 0.5, settings.WallHeightMeters + thickness * 0.5, side * 0.5, side, thickness, side);
            }

            output = null;
        }

        private void FillHoleGrids(int level, ChunkConnectors connectors)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var cell = new CellCoord(originCell.X + x, originCell.Y + y);
                    bool floorHole = connectors.Down.HasValue && connectors.Down.Value.ContainsCell(cell);
                    bool ceilingHole = connectors.FromAbove.HasValue && connectors.FromAbove.Value.ContainsCell(cell);
                    for (int i = 0; i < volumes.Count; i++)
                    {
                        if (!volumes[i].ContainsCell(cell)) continue;

                        // Hacmin zemini normaldir; üstte kapladığı katlarda plaka yoktur. Tavanı hep kendisi çizer.
                        ceilingHole = true;
                        if (volumes[i].FloorLevel != level) floorHole = true;
                    }

                    floorHoles[y * size + x] = floorHole;
                    ceilingHoles[y * size + x] = ceilingHole;
                }
            }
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
        private void AddCellQuads(bool[] holeCells, double height, double normalY)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (holeCells[y * size + x]) continue;
                    AddHorizontalQuad(x * cellSize, y * cellSize, cellSize, cellSize, height, normalY);
                }
            }
        }

        private void AddHorizontalQuad(double x, double z, double sizeX, double sizeZ, double height, double normalY)
        {
            output.Plates.AddQuad(
                new Vec3(x, height, z),
                new Vec3(sizeX, 0.0, 0.0), new Vec3(0.0, 0.0, sizeZ), new Vec3(0.0, normalY, 0.0),
                worldX + x, worldZ + z, worldX + x + sizeX, worldZ + z + sizeZ);
        }

        private void GetVolumeRect(VolumeSpec volume, out double x, out double z, out double width, out double depth)
        {
            x = (volume.MinCell.X - originCell.X) * cellSize;
            z = (volume.MinCell.Y - originCell.Y) * cellSize;
            width = volume.SizeX * cellSize;
            depth = volume.SizeY * cellSize;
        }

        // Hacmin kendi tavanı: hücre başına yüzey ve tek çarpışma kutusu.
        private void AddVolumeCeiling(VolumeSpec volume)
        {
            GetVolumeRect(volume, out double x, out double z, out double width, out double depth);
            double height = volume.ClearHeightMeters;
            double thickness = settings.FloorThicknessMeters;
            for (int cellY = 0; cellY < volume.SizeY; cellY++)
            {
                for (int cellX = 0; cellX < volume.SizeX; cellX++)
                {
                    AddHorizontalQuad(x + cellX * cellSize, z + cellY * cellSize, cellSize, cellSize, height, -1.0);
                }
            }

            output.AddVolumeCeilingBox(new SurfaceBox(
                x + width * 0.5, height + thickness * 0.5, z + depth * 0.5, width, thickness, depth));
        }

        // Hacmin tavanı en üst katın tavanından alçaksa, açık sınır kenarlarında plakanın dışa bakan kenarı.
        private void AddVolumeFascia(VolumeSpec volume)
        {
            double opening = volume.TopOpeningMeters(settings);
            double height = settings.WallHeightMeters - opening;
            if (height <= 1e-6 || VolumeRules.HasClosedTop(settings, volume)) return; // Hizalı ya da duvarla kapalı.

            int minX = volume.MinCell.X;
            int minY = volume.MinCell.Y;
            for (int i = 0; i < volume.SizeX; i++)
            {
                AddFasciaIfOpen(volume, new CellCoord(minX + i, minY - 1), WallAxis.North, -1);
                AddFasciaIfOpen(volume, new CellCoord(minX + i, minY + volume.SizeY - 1), WallAxis.North, 1);
            }

            for (int i = 0; i < volume.SizeY; i++)
            {
                AddFasciaIfOpen(volume, new CellCoord(minX - 1, minY + i), WallAxis.East, -1);
                AddFasciaIfOpen(volume, new CellCoord(minX + volume.SizeX - 1, minY + i), WallAxis.East, 1);
            }
        }

        private void AddFasciaIfOpen(VolumeSpec volume, CellCoord owner, WallAxis axis, int outward)
        {
            if (WallRules.HasWall(settings, worldSeed, volume.TopLevel, owner, axis)) return;

            double x = (owner.X - originCell.X) * cellSize;
            double z = (owner.Y - originCell.Y) * cellSize;
            double bottom = volume.ClearHeightMeters;
            double height = settings.WallHeightMeters - volume.TopOpeningMeters(settings);
            bool alongX = axis == WallAxis.North;
            double u = alongX ? worldX + x : worldZ + z;
            output.Plates.AddQuad(
                alongX ? new Vec3(x, bottom, z + cellSize) : new Vec3(x + cellSize, bottom, z),
                alongX ? new Vec3(cellSize, 0.0, 0.0) : new Vec3(0.0, 0.0, cellSize),
                new Vec3(0.0, height, 0.0),
                alongX ? new Vec3(0.0, 0.0, outward) : new Vec3(outward, 0.0, 0.0),
                u, worldY + bottom, u + cellSize, worldY + bottom + height);
        }

        // Kaplanan üst katta zemin deliğinin çevresi. Plaka, sınır çizgisinden yarım duvar kalınlığı içeri
        // taşar; böylece kenarı, altındaki ve üstündeki duvarların iç yüzüyle aynı hizada kalır.
        private void AddVolumeHoleRim(VolumeSpec volume, int level)
        {
            GetVolumeRect(volume, out double x, out double z, out double width, out double depth);
            double t = halfThickness;
            var alongX = new Vec3(1.0, 0.0, 0.0);
            var alongZ = new Vec3(0.0, 0.0, 1.0);

            // Kapalı sınırda şerit bütünüyle duvarın altındadır; hacmin tavanıyla aynı düzleme de düşebilirdi.
            if (level != volume.TopLevel || !VolumeRules.HasClosedTop(settings, volume)) AddRimStrips(volume, 0.0, 1.0);
            AddHoleSide(new Vec3(x + t, 0.0, z + t), alongX, width - 2.0 * t, alongZ);
            AddHoleSide(new Vec3(x + t, 0.0, z + depth - t), alongX, width - 2.0 * t, alongZ * -1.0);
            AddHoleSide(new Vec3(x + t, 0.0, z + t), alongZ, depth - 2.0 * t, alongX);
            AddHoleSide(new Vec3(x + width - t, 0.0, z + t), alongZ, depth - 2.0 * t, alongX * -1.0);
        }

        private void AddRimStrips(VolumeSpec volume, double height, double normalY)
        {
            GetVolumeRect(volume, out double x, out double z, out double width, out double depth);
            double t = halfThickness;
            AddHorizontalQuad(x, z, width, t, height, normalY);
            AddHorizontalQuad(x, z + depth - t, width, t, height, normalY);
            AddHorizontalQuad(x, z + t, t, depth - 2.0 * t, height, normalY);
            AddHorizontalQuad(x + width - t, z + t, t, depth - 2.0 * t, height, normalY);
        }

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

        // Plakayı, deliklerin kenarlarından geçen çizgilerle kaba bir ızgaraya böler ve dolu gözleri açgözlü
        // birleştirir: her dikdörtgen önce X, sonra Z boyunca olabildiğince genişler.
        private void AddPlateBoxes(int level, ChunkConnectors connectors)
        {
            holes.Clear();
            double side = size * cellSize;
            if (connectors.Down.HasValue)
            {
                GetRampFrame(connectors.Down.Value, out Vec3 topCenter, out Vec3 along, out Vec3 across);
                Vec3 a = topCenter - across * (cellSize * 0.5);
                Vec3 b = topCenter + across * (cellSize * 0.5) + along * (Ramp.LengthInCells * cellSize);
                holes.Add((Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.X, b.X), Math.Max(a.Z, b.Z)));
            }

            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].FloorLevel == level) continue;

                GetVolumeRect(volumes[i], out double x, out double z, out double width, out double depth);
                double t = halfThickness;
                holes.Add((x + t, z + t, x + width - t, z + depth - t));
            }

            linesX.Clear();
            linesZ.Clear();
            AddLines(0.0, 0.0, side, side);
            for (int i = 0; i < holes.Count; i++) AddLines(holes[i].MinX, holes[i].MinZ, holes[i].MaxX, holes[i].MaxZ);

            int columns = linesX.Count - 1;
            int rows = linesZ.Count - 1;
            covered.Clear();
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    covered.Add(IsInHole((linesX[x] + linesX[x + 1]) * 0.5, (linesZ[y] + linesZ[y + 1]) * 0.5));
                }
            }

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    if (covered[y * columns + x]) continue;

                    int endX = x + 1;
                    while (endX < columns && !covered[y * columns + endX]) endX++;

                    int endY = y + 1;
                    while (endY < rows && IsRowFree(endY * columns + x, endX - x)) endY++;

                    for (int row = y; row < endY; row++)
                    {
                        for (int i = x; i < endX; i++) covered[row * columns + i] = true;
                    }

                    AddPlateBox(linesX[x], linesZ[y], linesX[endX], linesZ[endY]);
                }
            }
        }

        private void AddPlateBox(double minX, double minZ, double maxX, double maxZ)
        {
            double thickness = settings.FloorThicknessMeters;
            output.AddPlateBox(new SurfaceBox(
                (minX + maxX) * 0.5, -thickness * 0.5, (minZ + maxZ) * 0.5, maxX - minX, thickness, maxZ - minZ));
        }

        private void AddLines(double minX, double minZ, double maxX, double maxZ)
        {
            AddLine(linesX, minX);
            AddLine(linesX, maxX);
            AddLine(linesZ, minZ);
            AddLine(linesZ, maxZ);
        }

        // Sıralı ekler (List.Sort bellek ayırıyor). Aynı hizadaki iki delik tek çizgi sayılır; yoksa sıfır
        // genişlikte kutu çıkardı.
        private static void AddLine(List<double> lines, double value)
        {
            int index = 0;
            while (index < lines.Count && lines[index] < value - 1e-6) index++;
            if (index == lines.Count || lines[index] > value + 1e-6) lines.Insert(index, value);
        }

        private bool IsInHole(double x, double z)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                if (x > holes[i].MinX && x < holes[i].MaxX && z > holes[i].MinZ && z < holes[i].MaxZ) return true;
            }

            return false;
        }

        private bool IsRowFree(int first, int count)
        {
            for (int i = first; i < first + count; i++)
            {
                if (covered[i]) return false;
            }

            return true;
        }
    }
}
