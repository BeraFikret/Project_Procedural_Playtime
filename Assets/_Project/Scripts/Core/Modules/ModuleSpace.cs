using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>
    /// Modül kutusu sitede boş mu: sitenin karesinde, ayrılmış şekillere (biri hariç) ve mevcut hücrelerin
    /// kutularına değmeden (yüzle değmek serbest). Kutular dünya 1/16 m'sinde, ayrılmış şekiller site merkezine göre.
    /// </summary>
    internal sealed class ModuleSpace : ISocketSpace
    {
        // Yüzle değen kutular çakışma sayılmaz.
        private const double Shrink = 1e-3;

        private readonly SiteContext context;
        private readonly Predicate<ReservedShape> ignore;
        private readonly List<Aabb> extra;
        private readonly long centerX;
        private readonly long centerZ;

        public ModuleSpace(SiteContext context, Predicate<ReservedShape> ignore, List<Aabb> extra)
        {
            this.context = context;
            this.ignore = ignore;
            this.extra = extra;
            centerX = (long)Math.Round(context.CenterX * StructureUnits.PerMeter);
            centerZ = (long)Math.Round(context.CenterZ * StructureUnits.PerMeter);
        }

        public ReservedShape ToReserved(in GridBox box) => ReservedShape.Box(
            (box.MinX + (long)box.MaxX) / 2 - centerX, (box.MinZ + (long)box.MaxZ) / 2 - centerZ,
            (box.MaxX - (long)box.MinX) / 2, (box.MaxZ - (long)box.MinZ) / 2, 0, box.MinY, box.MaxY);

        public bool IsFree(in GridBox box)
        {
            ReservedShape shape = ToReserved(box);
            if (!shape.IsInsideSquare(context.Half)) return false;

            foreach (ReservedShape reserved in context.Reserved)
            {
                if (ignore != null && ignore(reserved)) continue;
                if (reserved.Overlaps(shape, 0)) return false;
            }

            var region = new Aabb(
                new Vec3(box.MinX / 16.0 + Shrink, box.MinY / 16.0 + Shrink, box.MinZ / 16.0 + Shrink),
                new Vec3(box.MaxX / 16.0 - Shrink, box.MaxY / 16.0 - Shrink, box.MaxZ / 16.0 - Shrink));
            foreach (StructureCell cell in context.Cells)
            {
                if (Intersects(cell.Bounds, region)) return false;
            }

            foreach (Aabb other in extra)
            {
                if (Intersects(other, region)) return false;
            }

            return true;
        }

        private static bool Intersects(in Aabb a, in Aabb b) =>
            a.Min.X < b.Max.X && b.Min.X < a.Max.X && a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y && a.Min.Z < b.Max.Z && b.Min.Z < a.Max.Z;
    }
}
