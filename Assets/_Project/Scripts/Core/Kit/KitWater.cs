using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Zemindeki su: düzensiz kenarlı bir birikinti (merkez ve kenar noktaları) ya da koridorun bütün zeminini kaplayan
    /// ince su (film). Film, kuru kenarlara (kapı eşikleri, koridorun iki ucu) doğru yumuşakça biter. Değişmez.
    /// </summary>
    public sealed class KitWater
    {
        private readonly Vec3[] rim;
        private readonly Aabb[] sills;

        private KitWater(bool isFilm, Vec3 center, Vec3[] rim, Aabb area, Aabb[] sills)
        {
            IsFilm = isFilm;
            Center = center;
            this.rim = rim;
            Area = area;
            this.sills = sills;
        }

        public static KitWater Puddle(Vec3 center, Vec3[] rim)
        {
            var area = new Aabb(center, center);
            foreach (Vec3 p in rim) area = Aabb.Union(area, new Aabb(p, p));
            return new KitWater(false, center, rim, area, Array.Empty<Aabb>());
        }

        public static KitWater Film(Aabb area, Aabb[] sills) => new KitWater(true, (area.Min + area.Max) * 0.5, Array.Empty<Vec3>(), area, sills);

        public bool IsFilm { get; }
        public Vec3 Center { get; }

        /// <summary>Birikintinin kenarı; su bu çokgenin dışına hiç taşmaz.</summary>
        public IReadOnlyList<Vec3> Rim => rim;

        /// <summary>Suyun sınır kutusu (düz).</summary>
        public Aabb Area { get; }

        /// <summary>Filmin bittiği eşikler (düz dikdörtgenler).</summary>
        public IReadOnlyList<Aabb> Sills => sills;

        public override string ToString() => IsFilm ? $"film {Area}" : $"su {Center.X:F3},{Center.Z:F3} {Area}";
    }
}
