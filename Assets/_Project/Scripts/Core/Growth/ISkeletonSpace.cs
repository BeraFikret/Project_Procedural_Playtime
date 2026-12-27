using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Büyümenin çarpışma denetiminde iskeletin kapladığı yer (seed'den; üretilmemiş siteler dahil).</summary>
    public interface ISkeletonSpace
    {
        bool Overlaps(in Aabb box, double tolerance, out string reason);
    }
}
