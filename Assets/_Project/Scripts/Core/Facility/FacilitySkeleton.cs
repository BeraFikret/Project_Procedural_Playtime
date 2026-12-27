using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites.Layers;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Tesis yerleşiminde iskeletin kapladığı yer: giriş holü ve dünyanın tabanı.</summary>
    public sealed class FacilitySkeleton : ISkeletonSpace
    {
        private readonly double floorMeters;
        private readonly Aabb hall;

        public FacilitySkeleton(WorldSettings settings)
        {
            floorMeters = -(settings ?? WorldSettings.Default).MaxWorldDepthMeters - 1.0;
            hall = FacilityEntranceLayer.Hall.Bounds;
        }

        public bool Overlaps(in Aabb box, double tolerance, out string reason)
        {
            if (box.Min.Y < floorMeters - tolerance)
            {
                reason = "dünyanın tabanı";
                return true;
            }

            if (WorldLedger.Intersect(box, hall, tolerance))
            {
                reason = "giriş holü";
                return true;
            }

            reason = null;
            return false;
        }
    }
}
