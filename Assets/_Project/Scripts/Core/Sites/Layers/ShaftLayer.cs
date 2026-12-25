using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;
using static ProjectProceduralPlaytime.Core.Sites.SiteRules;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Sitenin ortasındaki şaft. Plan: şaftın yeri (ilk ayrılmış şekil). Connect (ilk): bütün kapılarla rampa,
    /// iç dolgu ve şaft. Build (ilk): şaftın hücresi, diğer katmanların bağlantılarıyla.
    /// </summary>
    public sealed class ShaftLayer : SiteLayer
    {
        public override string Id => "shaft";

        public override int Order => 0;

        public override int Channel => (int)Hashing.HashChannel.ShaftInterior;

        protected override void Plan(SiteContext context)
        {
            ShaftShape shape = context.Shape;
            context.Reserved.Add(shape.Reservation(shape.FloorY - FloorSlab, shape.TopY + CeilingSlab));
        }

        protected override void Connect(SiteContext context)
        {
            // Rampa planı son kapı listesiyle bir kez daha; iç dolgu bağlantı sahanlıklarını bundan seçer.
            ShaftShape shape = context.Shape;
            ShaftSpec shaftSpec = SpecFor(shape, context.Portals);
            RampSegment[] rampPlan = RampPlanner.Plan(shaftSpec, context.Portals);
            var interior = new ShaftInterior(context.WorldSeed, shaftSpec, rampPlan, context.CenterX, context.CenterZ,
                SiteShafts.LayoutOf(context.WorldSeed, context.Coord, shape), context.Settings.InteriorBandMeters);
            context.Interior = interior;
            context.Shaft = new Shaft(shaftSpec, context.CenterX, context.CenterZ, context.Portals, rampPlan, interior.OpenRails);
        }

        protected override void Build(SiteContext context)
        {
            context.ShaftCell = context.Shaft.ToCell(context.ShaftLinks.ToArray(), context.Interior);
            context.Cells.Add(context.ShaftCell);
        }
    }
}
