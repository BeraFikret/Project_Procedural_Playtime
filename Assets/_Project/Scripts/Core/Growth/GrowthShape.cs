using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Bir şablon sürümünün biçimi, yerel çerçevede (1/16 m, 0.25 m ızgarası): dış kutular (çarpışma), dışa açılan
    /// soketler (giriş adayları ve çıkışlar) ve hücreleri kuran yöntem. Soketin hücresi ve portal numarası
    /// yalnızca biçime bağlıdır: soket kimlikleri yoldan türer (giriş soketi + yerel soket).
    /// </summary>
    public abstract class GrowthShape
    {
        public abstract CellKind Kind { get; }

        public abstract IReadOnlyList<GridBox> Boxes { get; }

        /// <summary>Dış soketler; konum dış yüz ortası, Y eşik.</summary>
        public abstract IReadOnlyList<Socket> Sockets { get; }

        /// <summary>Kurulan hücre sayısı.</summary>
        public abstract int CellCount { get; }

        /// <summary>Soketin hücresi (hücre kimlikleri dizisinde sıra).</summary>
        public abstract int CellOf(int socket);

        /// <summary>Soketin hücredeki portal numarası (CellPortal.Slot).</summary>
        public abstract int SlotOf(int socket);

        /// <summary>
        /// Biçim kurulurken hücrelerinin de kurulabildiği denetlendi mi? Öyleyse parça hücrelerini ilk istendiğinde kurar
        /// (kapının karar karesinde değil).
        /// </summary>
        public virtual bool CellsProvenAtCreation => false;

        /// <summary>
        /// Hücreler ana iş parçacığında beklemeden kurulur mu? Ağır biçim (taşıyıcı ayak) önce arka planda hazırlanır;
        /// akış hazır olmayanı o kare atlar (kapı bekler). Varsayılan: her zaman hazır.
        /// </summary>
        public virtual bool IsBuildReady(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz) => true;

        /// <summary>Ağır kurulumu arka planda başlatır (sonuç senkron kurulumla aynı).</summary>
        public virtual void PrefetchBuild(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz)
        {
        }

        /// <summary>
        /// Hücreleri kurar: biçim quarterTurns çeyrek tur döner, (dx, dy, dz) ötelenir, sonra çerçeveye taşınır.
        /// links: dış bağlantılar (ebeveyn ve bağlanmış çıkışlar); biçimin iç bağlantılarını kendisi ekler.
        /// </summary>
        public abstract StructureCell[] Build(
            ulong[] cellIds, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz, IReadOnlyList<PortalLink> links);
    }
}
