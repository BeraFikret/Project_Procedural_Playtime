using System;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Bölge etiketi: (seed, konum) → katman, grup, departman. Saf fonksiyondur ve yalnızca bir etikettir (Minecraft
    /// biyomu gibi); oda kararı vermez, kapının arkasında hiçbir şey üretmez.
    /// <list type="bullet">
    /// <item>Katman derinlikten gelir; iki katman arasındaki sınır 480 m'lik yatay hücre başına en çok ±16 m oynar.</item>
    /// <item>İki ölçekli Voronoi: grup hücresi ~480 m yatay × 192 m dikey, departman hücresi ~160 m × 64 m. Grup,
    /// noktanın katmanında bulunabilen gruplar arasından grup hücresinin hash'iyle; departman, o grubun departmanları
    /// arasından departman hücresinin hash'iyle seçilir. Aynı grup hücresine düşen departman hücreleri aynı grupta
    /// kalır; ilgili departmanlar böylece kümelenir.</item>
    /// <item>Spawn çevresi (ilk katmanda, yatayda SpawnRadiusMeters içinde) her zaman spawn grubudur.</item>
    /// </list>
    /// Bütün kararlar tamsayıdır (1/16 m); kendi hash'imiz. Bellek ayırmaz; thread-safe'tir.
    /// </summary>
    public sealed class DepartmentMap
    {
        private const long Unit = 16;
        public const int GroupCellMeters = 480;
        public const int GroupCellHeightMeters = 192;
        public const int DepartmentCellMeters = 160;
        public const int DepartmentCellHeightMeters = 64;
        public const int EdgeCellMeters = 480;
        public const int EdgeJitterMeters = 16;

        private readonly int seed;

        public LoreCatalog Catalog { get; }

        public DepartmentMap(int worldSeed, LoreCatalog catalog)
        {
            seed = worldSeed;
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        /// <summary>Noktanın etiketi (metre; y yukarı, spawn y = 0).</summary>
        public RegionLabel Label(double x, double y, double z)
        {
            long ux = (long)Math.Floor(x * Unit), uy = (long)Math.Floor(y * Unit), uz = (long)Math.Floor(z * Unit);
            int depth = (int)Math.Max(0L, FloorDiv(-uy, Unit));
            int layer = LayerAt(ux, uz, -uy);

            int group;
            if (layer == 0 && IsNearSpawn(ux, uz))
            {
                group = Catalog.SpawnGroupIndex;
            }
            else
            {
                Nearest(ux, uy, uz, GroupCellMeters, GroupCellHeightMeters, HashChannel.LoreGroupSite, out long gx, out long gy, out long gz);
                group = PickGroup(layer, depth, Hash(HashChannel.LoreGroupSite, gx, gy, gz));
            }

            Nearest(ux, uy, uz, DepartmentCellMeters, DepartmentCellHeightMeters, HashChannel.LoreDepartmentSite, out long dx, out long dy, out long dz);
            int department = PickDepartment(group, Hash(HashChannel.LoreDepartmentSite, dx, dy, dz));
            return new RegionLabel(Catalog, layer, group, department, Catalog.Layers[layer].AccessAt(depth));
        }

        /// <summary>Departman hücresinin (i, j, k) Voronoi noktası (metre; tanı ve testler için).</summary>
        public void DepartmentSite(long i, long j, long k, out double x, out double y, out double z)
        {
            Point(i, j, k, DepartmentCellMeters * Unit, DepartmentCellHeightMeters * Unit, HashChannel.LoreDepartmentSite,
                out long px, out long py, out long pz);
            x = px / (double)Unit;
            y = py / (double)Unit;
            z = pz / (double)Unit;
        }

        /// <summary>Katman sınırının bu yataydaki derinliği (metre): katmanın altı + hücrenin oynaması.</summary>
        public int BoundaryDepthMeters(int boundary, double x, double z)
        {
            long ux = (long)Math.Floor(x * Unit), uz = (long)Math.Floor(z * Unit);
            return Catalog.Layers[boundary].BottomMeters + Jitter(boundary, ux, uz);
        }

        // Derinlik (1/16 m, aşağı pozitif) → katman; sınır hücre başına ±EdgeJitterMeters.
        private int LayerAt(long ux, long uz, long depthUnits)
        {
            int last = Catalog.Layers.Count - 1;
            for (int i = 0; i < last; i++)
            {
                long bottom = (Catalog.Layers[i].BottomMeters + Jitter(i, ux, uz)) * Unit;
                if (depthUnits < bottom) return i;
            }

            return last;
        }

        private int Jitter(int boundary, long ux, long uz)
        {
            long cx = FloorDiv(ux, EdgeCellMeters * Unit), cz = FloorDiv(uz, EdgeCellMeters * Unit);
            ulong h = Hash(HashChannel.LoreLayerEdge, cx, boundary, cz);
            return (int)(h % (ulong)(2 * EdgeJitterMeters + 1)) - EdgeJitterMeters;
        }

        private bool IsNearSpawn(long ux, long uz)
        {
            long r = Catalog.SpawnRadiusMeters * Unit;
            return ux * ux + uz * uz <= r * r;
        }

        private int PickGroup(int layer, int depth, ulong hash)
        {
            string layerId = Catalog.Layers[layer].Id;
            var candidates = Catalog.GroupsOfLayer(layer);
            long total = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                LoreGroup g = Catalog.Groups[candidates[i]];
                if (g.Allows(layerId, depth)) total += g.Weight;
            }

            long roll = (long)(hash % (ulong)total);
            for (int i = 0; i < candidates.Count; i++)
            {
                LoreGroup g = Catalog.Groups[candidates[i]];
                if (!g.Allows(layerId, depth)) continue;
                if (roll < g.Weight) return candidates[i];
                roll -= g.Weight;
            }

            return candidates[candidates.Count - 1];
        }

        private int PickDepartment(int group, ulong hash)
        {
            var candidates = Catalog.DepartmentsOfGroup(group);
            long total = 0;
            for (int i = 0; i < candidates.Count; i++) total += Catalog.Departments[candidates[i]].Weight;

            long roll = (long)(hash % (ulong)total);
            for (int i = 0; i < candidates.Count; i++)
            {
                int w = Catalog.Departments[candidates[i]].Weight;
                if (roll < w) return candidates[i];
                roll -= w;
            }

            return candidates[candidates.Count - 1];
        }

        // En yakın Voronoi noktasının hücresi (3×3×3 komşu). Mesafe eksen ölçeğiyle: dikey hücre boyuna göre
        // normalize (tamsayı; eşitlikte ilk bulunan, döngü sırası sabit).
        private void Nearest(long ux, long uy, long uz, int cellMeters, int cellHeightMeters, HashChannel channel,
            out long bestX, out long bestY, out long bestZ)
        {
            long h = cellMeters * Unit, v = cellHeightMeters * Unit;
            long ix = FloorDiv(ux, h), iy = FloorDiv(uy, v), iz = FloorDiv(uz, h);
            long best = long.MaxValue;
            bestX = ix;
            bestY = iy;
            bestZ = iz;
            for (long k = iz - 1; k <= iz + 1; k++)
            {
                for (long j = iy - 1; j <= iy + 1; j++)
                {
                    for (long i = ix - 1; i <= ix + 1; i++)
                    {
                        Point(i, j, k, h, v, channel, out long px, out long py, out long pz);
                        long dx = (px - ux) * v, dy = (py - uy) * h, dz = (pz - uz) * v;
                        long d = dx * dx + dy * dy + dz * dz;
                        if (d >= best) continue;

                        best = d;
                        bestX = i;
                        bestY = j;
                        bestZ = k;
                    }
                }
            }
        }

        private void Point(long i, long j, long k, long h, long v, HashChannel channel, out long px, out long py, out long pz)
        {
            ulong hash = Hash(channel, i, j, k);
            px = i * h + (long)(hash % (ulong)h);
            py = j * v + (long)((hash >> 21) % (ulong)v);
            pz = k * h + (long)((hash >> 42) % (ulong)h);
        }

        private ulong Hash(HashChannel channel, long x, long y, long z)
        {
            ulong h = WorldHash.Mix64(((ulong)(uint)seed << 32) ^ ((ulong)channel << 8));
            h = WorldHash.Mix64(h ^ (ulong)x);
            h = WorldHash.Mix64(h ^ (ulong)y * 0x9E3779B97F4A7C15UL);
            return WorldHash.Mix64(h ^ (ulong)z * 0xC2B2AE3D27D4EB4FUL);
        }

        private static long FloorDiv(long a, long b)
        {
            long q = a / b;
            return (a % b != 0 && (a < 0) != (b < 0)) ? q - 1 : q;
        }
    }
}
