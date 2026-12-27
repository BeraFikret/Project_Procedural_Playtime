using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Tesis yerleşiminin tek iskeleti: kök sitede başlangıç sektörünün giriş holü (12 × 12 × 4 m, orijinde, doğu
    /// duvarında bir kapı). Kapının arkası (ilk ana koridor) oyun başında büyür. Diğer sitelerde hiçbir şey yoktur.
    /// </summary>
    public sealed class FacilityEntranceLayer : SiteLayer
    {
        /// <summary>Giriş holünün hücre kimliği.</summary>
        public const ulong HallId = 0x4641434900000001UL;

        private const int EastEdge = 1;

        public static StructureCell Hall { get; } = new StructureCell(HallId, CellKind.Room,
            PrismRoom.CreateRectangle(HallId, 0, 0, 96, 96, 0, 0, 64).WithEdge(EastEdge, EdgeState.Door));

        public override string Id => "facility-entrance";

        public override int Order => 0;

        protected override void Plan(SiteContext context)
        {
        }

        protected override void Connect(SiteContext context)
        {
        }

        protected override void Build(SiteContext context)
        {
            if (context.Coord.IsRoot) context.Cells.Add(Hall);
        }
    }
}
