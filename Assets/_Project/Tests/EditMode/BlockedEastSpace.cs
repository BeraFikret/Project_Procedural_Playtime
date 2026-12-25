using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Soket çözümü testi için dış dünya: x = 4 m'nin doğusu dolu.</summary>
    internal sealed class BlockedEastSpace : ISocketSpace
    {
        public bool IsFree(in GridBox box) => box.MinX < 64;
    }
}
