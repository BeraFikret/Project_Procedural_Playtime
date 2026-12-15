using System.Diagnostics;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir chunk'ın çarpışma mesh'lerini arka plan iş parçacığında hazırlar (cooking). İş bitmeden
    /// mesh'ler değiştirilmemelidir. MeshCollider'a atama bundan sonra ana iş parçacığında neredeyse bedavadır.
    /// </summary>
    internal struct BakeMeshJob : IJob
    {
        public EntityId Walls;
        public EntityId Plates;
        public bool HasWalls;
        public bool HasPlates;

        /// <summary>Tek elemanlı: işin kendi süresi (Stopwatch tik'i), yalnızca ölçüm için.</summary>
        public NativeArray<long> ElapsedTicks;

        public void Execute()
        {
            long start = Stopwatch.GetTimestamp();
            if (HasWalls) Physics.BakeMesh(Walls, false);
            if (HasPlates) Physics.BakeMesh(Plates, false);
            ElapsedTicks[0] = Stopwatch.GetTimestamp() - start;
        }
    }
}
