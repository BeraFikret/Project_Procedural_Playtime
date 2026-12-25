using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Bloğun şaft girişi: L koridoru. Şaft kapısından eksen boyunca ilk kol, dönüş holü (kollardan her yanda
    /// 1 m geniş), ikinci kol, sonra bloğun köşe kavşağına kapı. Her parça ayrı hücre, hepsi kapıyla bağlı.
    /// </summary>
    public sealed class LabEntrance
    {
        /// <summary>Şaftın kapı listesindeki sırası (RampPortal).</summary>
        public int PortalIndex { get; }
        public PrismRoom First { get; }
        public PrismRoom Corner { get; }
        public PrismRoom Second { get; }
        public int CornerBackEdge { get; }
        public int CornerTurnEdge { get; }
        public LabBlock Block { get; }

        public LabEntrance(
            int portalIndex, PrismRoom first, PrismRoom corner, PrismRoom second, int cornerBackEdge, int cornerTurnEdge,
            LabBlock block)
        {
            PortalIndex = portalIndex;
            First = first;
            Corner = corner;
            Second = second;
            CornerBackEdge = cornerBackEdge;
            CornerTurnEdge = cornerTurnEdge;
            Block = block;
        }
    }
}
