using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site ızgarasından hücre veren kaynak. Bir site yalnızca kendi hücresine yapı koyar; tek istisna sahibi
    /// olduğu doğu ve kuzey trunk'larıdır, onlar komşu hücreye taşar. Bu yüzden bölgeye değen hücreler, bölgenin
    /// sitelerinde ve onların batı/güney komşularında aranır. Sıra: siteler (Z, sonra X artan), site içinde
    /// Site.Cells sırası. Önbelleği olduğu için thread-safe değildir.
    /// </summary>
    public sealed class SiteStructureSource : IStructureSource
    {
        private readonly WorldSettings settings;
        private readonly SiteCache cache;

        /// <param name="useCache">false ise her site her istekte yeniden üretilir (yalnızca testler için).</param>
        public SiteStructureSource(WorldSettings settings = null, bool useCache = true)
        {
            this.settings = settings ?? WorldSettings.Default;
            if (useCache) cache = new SiteCache(this.settings, this.settings.SiteCacheCapacity);
        }

        public WorldSettings Settings => settings;

        /// <summary>Önbellek kapalıysa null.</summary>
        public SiteCache Cache => cache;

        /// <summary>Orijindeki sabit başlangıç odası.</summary>
        public static PrismRoom SpawnRoom => TestComplex.Spawn.Rooms[0];

        public Site GetSite(int worldSeed, SiteCoord coord) =>
            cache != null ? cache.Get(worldSeed, coord) : SiteGenerator.Generate(worldSeed, settings, coord);

        /// <inheritdoc/>
        public void Query(int worldSeed, Aabb bounds, List<StructureCell> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            GetRange(bounds, out SiteCoord min, out SiteCoord max);
            for (int z = min.Z; z <= max.Z; z++)
            {
                for (int x = min.X; x <= max.X; x++)
                {
                    IReadOnlyList<StructureCell> cells = GetSite(worldSeed, new SiteCoord(x, z)).Cells;
                    for (int i = 0; i < cells.Count; i++)
                    {
                        if (cells[i].Bounds.TouchesRegion(bounds)) output.Add(cells[i]);
                    }
                }
            }
        }

        /// <summary>Hücreler yerine düz oda listesi (M4a uyarlayıcısı; ek katılar içinde yoktur).</summary>
        public void Query(int worldSeed, Aabb bounds, List<PrismRoom> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            GetRange(bounds, out SiteCoord min, out SiteCoord max);
            for (int z = min.Z; z <= max.Z; z++)
            {
                for (int x = min.X; x <= max.X; x++)
                {
                    IReadOnlyList<StructureCell> cells = GetSite(worldSeed, new SiteCoord(x, z)).Cells;
                    for (int i = 0; i < cells.Count; i++)
                    {
                        // Önce hücrenin kesin kutusu: hücre sorgusuyla aynı hücreler (oda kutusu daha bol tutulur).
                        if (!cells[i].Bounds.TouchesRegion(bounds)) continue;

                        IReadOnlyList<PrismRoom> rooms = cells[i].Rooms;
                        for (int r = 0; r < rooms.Count; r++)
                        {
                            if (rooms[r].Bounds.TouchesRegion(bounds)) output.Add(rooms[r]);
                        }
                    }
                }
            }
        }

        /// <inheritdoc/>
        public bool TryGetLinkedCell(int worldSeed, StructureCell from, int portalIndex, out StructureCell linked)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));

            linked = null;
            CellPortal portal = from.Portals[portalIndex];
            if (!portal.HasLink) return false;

            // Bağlı hücre aynı sitede ya da (trunk ile) komşu sitededir.
            Aabb box = from.Bounds;
            SiteCoord center = SiteMath.SiteOf(settings, (box.Min.X + box.Max.X) * 0.5, (box.Min.Z + box.Max.Z) * 0.5);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (GetSite(worldSeed, new SiteCoord(center.X + dx, center.Z + dz)).TryGetCell(portal.LinkedCellId, out linked))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Bölgenin değdiği siteler, batı ve güneyde bir site fazlasıyla (trunk'lar doğuya ve kuzeye taşar).
        private void GetRange(Aabb bounds, out SiteCoord min, out SiteCoord max)
        {
            SiteCoord low = SiteMath.SiteOf(settings, bounds.Min.X, bounds.Min.Z);
            max = SiteMath.SiteOf(settings, bounds.Max.X, bounds.Max.Z);
            min = new SiteCoord(low.X - 1, low.Z - 1);
        }
    }
}
