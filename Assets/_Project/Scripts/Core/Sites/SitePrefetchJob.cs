using System.Threading;
using System.Threading.Tasks;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Arka planda üretilen bir site. İşin başlayıp başlamadığı bilinir: başlamış iş beklenir (kalan süresi
    /// baştan üretmekten kısadır), kuyrukta bekleyen iş beklenmez.
    /// </summary>
    internal sealed class SitePrefetchJob
    {
        private int started;

        public Task<Site> Task { get; }

        public bool HasStarted => Volatile.Read(ref started) != 0;

        public SitePrefetchJob(int worldSeed, WorldSettings settings, SiteCoord coord, WorldDefinition definition)
        {
            Task = System.Threading.Tasks.Task.Run(() =>
            {
                Volatile.Write(ref started, 1);
                return SiteGenerator.Generate(worldSeed, settings, coord, definition);
            });
        }
    }
}
