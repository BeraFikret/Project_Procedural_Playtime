using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Birkaç kat-chunk'ın yüzlerini ve çarpışma kutularını dünya koordinatında toplar; ışın atarak
    /// geometriyi üretim kodundan bağımsız denetler. Rampalı chunk'larda kullanılmaz.
    /// </summary>
    internal sealed class GeometryProbe
    {
        private readonly WorldSettings settings;
        private readonly int seed;
        private readonly ChunkGeometryBuilder builder;

        public List<Quad> Quads { get; } = new List<Quad>();
        public List<SurfaceBox> Boxes { get; } = new List<SurfaceBox>();

        public GeometryProbe(WorldSettings settings, int seed)
        {
            this.settings = settings;
            this.seed = seed;
            builder = new ChunkGeometryBuilder(settings, seed);
        }

        public ChunkGeometry Build(LevelChunkCoord coord)
        {
            var geometry = new ChunkGeometry();
            builder.Build(
                LevelChunkGenerator.Generate(settings, seed, coord), coord.Level,
                ConnectorRules.GetConnectors(settings, seed, coord), geometry);
            return geometry;
        }

        /// <summary>Chunk çevresini (3x3) verilen katlarda ekler.</summary>
        public void AddAround(ChunkCoord center, int firstLevel, int lastLevel)
        {
            for (int level = Math.Max(0, firstLevel); level <= lastLevel; level++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++) Add(new LevelChunkCoord(level, center.X + x, center.Y + y));
                }
            }
        }

        public void Add(LevelChunkCoord coord)
        {
            ChunkGeometry geometry = Build(coord);
            double x = coord.Chunk.X * settings.ChunkWorldSizeMeters;
            double y = LevelMath.FloorYOfLevel(settings, coord.Level);
            double z = coord.Chunk.Y * settings.ChunkWorldSizeMeters;
            foreach (MeshBuffer buffer in new[] { geometry.Walls, geometry.Plates })
            {
                for (int i = 0; i < buffer.VertexCount; i += 4) Quads.Add(new Quad(buffer.Vertices, i, x, y, z));
            }

            var local = new List<SurfaceBox>(geometry.WallBoxes);
            local.AddRange(geometry.PlateBoxes);
            local.AddRange(geometry.VolumeCeilingBoxes);
            if (geometry.TopCeilingBox.HasValue) local.Add(geometry.TopCeilingBox.Value);
            foreach (SurfaceBox box in local)
            {
                Boxes.Add(new SurfaceBox(
                    box.CenterX + x, box.CenterY + y, box.CenterZ + z, box.SizeX, box.SizeY, box.SizeZ));
            }
        }

        /// <summary>Işının çarptığı ilk yüz; arkadan çarpma da sayılır.</summary>
        public Quad FirstQuad(double[] origin, double[] direction, out double distance)
        {
            Quad first = null;
            distance = double.MaxValue;
            foreach (Quad quad in Quads)
            {
                int axis = Math.Abs(quad.NormalX) > 0.5 ? 0 : Math.Abs(quad.NormalY) > 0.5 ? 1 : 2;
                double plane = axis == 0 ? quad.MinX : axis == 1 ? quad.MinY : quad.MinZ;
                double t = (plane - origin[axis]) / direction[axis];
                if (!(t > 0.0 && t < distance)) continue;

                double x = origin[0] + direction[0] * t;
                double y = origin[1] + direction[1] * t;
                double z = origin[2] + direction[2] * t;
                if ((axis == 0 || (x >= quad.MinX && x <= quad.MaxX)) &&
                    (axis == 1 || (y >= quad.MinY && y <= quad.MaxY)) &&
                    (axis == 2 || (z >= quad.MinZ && z <= quad.MaxZ)))
                {
                    first = quad;
                    distance = t;
                }
            }

            return first;
        }

        /// <summary>Işının bir çarpışma kutusuna girdiği ilk uzaklık.</summary>
        public double FirstBox(double[] origin, double[] direction)
        {
            double first = double.MaxValue;
            foreach (SurfaceBox box in Boxes)
            {
                double enter = 0.0;
                double exit = double.MaxValue;
                Clip(box.CenterX, box.SizeX, origin[0], direction[0], ref enter, ref exit);
                Clip(box.CenterY, box.SizeY, origin[1], direction[1], ref enter, ref exit);
                Clip(box.CenterZ, box.SizeZ, origin[2], direction[2], ref enter, ref exit);
                if (enter < exit) first = Math.Min(first, enter);
            }

            return first;
        }

        private static void Clip(
            double center, double size, double origin, double direction, ref double enter, ref double exit)
        {
            double a = (center - size * 0.5 - origin) / direction;
            double b = (center + size * 0.5 - origin) / direction;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
        }
    }
}
