using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Structures;
using static ProjectProceduralPlaytime.Core.Sites.SiteRules;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Lab blokları (M6b): oda kollarından sonra, kollar ve merdiven boşlukları değişmez. Blok kabuğu ve L girişi
    /// burada; katlar tembeldir (LabBlock).
    /// </summary>
    public sealed class LabLayer : SiteLayer
    {
        private readonly LabCatalog catalog;

        /// <param name="catalog">Bölüm, oda tipi ve mobilya tablosu; null ise varsayılan.</param>
        public LabLayer(LabCatalog catalog = null)
        {
            this.catalog = catalog ?? LabCatalog.Default;
        }

        public override string Id => "labs";

        public override int Order => 40;

        public override int Channel => (int)HashChannel.LabBlocks;

        protected override void Plan(SiteContext context)
        {
            ShaftShape shape = context.Shape;
            GetStepRange(context.Coord, shape, out int minSteps, out int maxSteps);
            LabBlockPlanner.Plan(context.LayerHash(this), context.Coord, shape, context.CenterX, context.CenterZ, context.Half,
                -context.Settings.MaxWorldDepthMeters * StructureUnits.PerMeter, minSteps, maxSteps, context.Portals,
                context.Reserved, context.RampPlan, list => SpecFor(shape, list), context.LabEntrances, context.LabStats, catalog);
        }

        protected override void Connect(SiteContext context)
        {
            foreach (LabEntrance entrance in context.LabEntrances) context.ShaftLinks.Add(ToShaft(context, entrance));
        }

        protected override void Build(SiteContext context)
        {
            foreach (LabEntrance entrance in context.LabEntrances) AddLabEntranceCells(entrance, ToShaft(context, entrance), context.Cells);
        }

        private static PortalLink ToShaft(SiteContext context, LabEntrance entrance)
        {
            ulong first = entrance.First.Id;
            return new PortalLink(first, West, context.Shape.Id, context.Shaft.PortalSlots[entrance.PortalIndex], DefaultState(first, West));
        }

        // L girişinin üç hücresi: şafttan ilk kol, dönüş, bloğa giden ikinci kol.
        private static void AddLabEntranceCells(LabEntrance entrance, PortalLink toShaft, List<StructureCell> cells)
        {
            ulong first = entrance.First.Id;
            ulong corner = entrance.Corner.Id;
            ulong second = entrance.Second.Id;
            var toCorner = new PortalLink(first, East, corner, entrance.CornerBackEdge, DefaultState(first, East));
            var fromCorner = new PortalLink(second, West, corner, entrance.CornerTurnEdge, DefaultState(second, West));
            cells.Add(new StructureCell(first, CellKind.Corridor, entrance.First, null, new[] { toShaft, toCorner }));
            cells.Add(new StructureCell(corner, CellKind.Corridor, entrance.Corner, null, new[] { toCorner, fromCorner }));
            cells.Add(new StructureCell(second, CellKind.Corridor, entrance.Second, null,
                new[] { fromCorner, entrance.Block.EntryLink }));
        }
    }
}
