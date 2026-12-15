using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir chunk'ın sahnedeki karşılığı: kökü, zemini, tavanı ve duvarları. Küçük adımlarla kurulur ve
    /// sökülür; adımların ne zaman atılacağına ChunkStreamer karar verir.
    /// </summary>
    public sealed class ChunkView
    {
        // Bir sökme adımında havuza dönecek duvar sayısı.
        private const int WallsPerReleaseStep = 32;

        private readonly List<GameObject> walls = new List<GameObject>();
        private GameObject root;
        private GameObject floor;
        private GameObject ceiling;

        public ChunkCoord Coord { get; private set; }
        public ChunkData Data { get; private set; }
        public ChunkViewState State { get; private set; }

        /// <summary>Duvarları yerleştirilmiş hücre satırı sayısı (kurulum ilerlemesi).</summary>
        public int BuiltRowCount { get; private set; }

        /// <summary>Şu an sahnede olan duvarlar.</summary>
        public IReadOnlyList<GameObject> Walls => walls;

        /// <summary>İlk adım: zemin ve tavanı koyar. Duvarlar BuildNextRow ile gelir.</summary>
        internal void Begin(WorldSettings settings, ChunkData data, ChunkObjectPools pools)
        {
            Coord = data.Coord;
            Data = data;
            State = ChunkViewState.Building;
            BuiltRowCount = 0;

            SurfaceBox floorBox = ChunkSurfaces.Floor(settings, data.Coord);
            SurfaceBox ceilingBox = ChunkSurfaces.Ceiling(settings, data.Coord);

            root = pools.Roots.Get(pools.ChunkRoot, Vector3.zero, Vector3.one);
            floor = pools.Floors.Get(root.transform, CenterOf(floorBox), SizeOf(floorBox));
            ceiling = pools.Ceilings.Get(root.transform, CenterOf(ceilingBox), SizeOf(ceilingBox));
        }

        /// <summary>Bir hücre satırının duvarlarını koyar; son satırda chunk Ready olur.</summary>
        internal void BuildNextRow(WorldSettings settings, ChunkObjectPools pools)
        {
            CellCoord origin = WorldMath.ChunkOriginCell(Coord, Data.SizeInCells);
            int localY = BuiltRowCount;

            for (int localX = 0; localX < Data.SizeInCells; localX++)
            {
                var cell = new CellCoord(origin.X + localX, origin.Y + localY);
                if (Data.HasNorthWall(localX, localY)) AddWall(settings, pools, cell, WallAxis.North);
                if (Data.HasEastWall(localX, localY)) AddWall(settings, pools, cell, WallAxis.East);
            }

            BuiltRowCount++;
            if (BuiltRowCount == Data.SizeInCells) State = ChunkViewState.Ready;
        }

        /// <summary>Sökmeyi başlatır. Yarım kalmış kurulumda da çağrılabilir.</summary>
        internal void BeginRelease()
        {
            State = ChunkViewState.Releasing;
        }

        /// <summary>Bir grup objeyi havuza döndürür.</summary>
        /// <returns>Chunk tamamen söküldüyse true.</returns>
        internal bool ReleaseStep(ChunkObjectPools pools)
        {
            int keepCount = Mathf.Max(0, walls.Count - WallsPerReleaseStep);
            for (int i = walls.Count - 1; i >= keepCount; i--)
            {
                pools.Walls.Release(walls[i]);
                walls.RemoveAt(i);
            }

            if (walls.Count > 0) return false;

            pools.Floors.Release(floor);
            pools.Ceilings.Release(ceiling);
            pools.Roots.Release(root);
            floor = null;
            ceiling = null;
            root = null;
            Data = null;
            return true;
        }

        private void AddWall(WorldSettings settings, ChunkObjectPools pools, CellCoord cell, WallAxis axis)
        {
            WallPlacement wall = WallGeometry.ForEdge(settings, cell, axis);

            // Core double kullanır; yerleşimin float'a dönüşümü yalnızca bu dosyada yapılır.
            var center = new Vector3((float)wall.CenterX, (float)wall.CenterY, (float)wall.CenterZ);
            var size = new Vector3((float)wall.SizeX, (float)wall.SizeY, (float)wall.SizeZ);
            walls.Add(pools.Walls.Get(root.transform, center, size));
        }

        private static Vector3 CenterOf(SurfaceBox box) =>
            new Vector3((float)box.CenterX, (float)box.CenterY, (float)box.CenterZ);

        private static Vector3 SizeOf(SurfaceBox box) =>
            new Vector3((float)box.SizeX, (float)box.SizeY, (float)box.SizeZ);
    }
}
