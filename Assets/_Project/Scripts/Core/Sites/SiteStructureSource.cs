using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site ızgarasından hücre veren kaynak. Bir site yalnızca kendi hücresine yapı koyar; tek istisna sahibi
    /// olduğu doğu ve kuzey trunk'larıdır, onlar komşu hücreye taşar. Bu yüzden bölgeye değen hücreler, bölgenin
    /// sitelerinde ve onların batı/güney komşularında aranır. Sıra: siteler (Z, sonra X artan), site içinde
    /// Site.Cells sırası. Önbelleği olduğu için thread-safe değildir.
    /// <para>
    /// Prefetch siteyi arka planda üretir (saf fonksiyon, paylaşılan durum yok); sonuç ana iş parçacığında,
    /// CompletePrefetches ya da ilk GetSite ile önbelleğe girer. Sonuç senkron üretimle birebir aynıdır.
    /// </para>
    /// </summary>
    public sealed class SiteStructureSource : IStructureSource
    {
        private readonly WorldSettings settings;
        private readonly WorldDefinition definition;
        private readonly SiteCache cache;
        private readonly Dictionary<SiteKey, SitePrefetchJob> pending = new Dictionary<SiteKey, SitePrefetchJob>();
        private readonly List<SiteKey> finished = new List<SiteKey>();
        private readonly List<int> scratch = new List<int>();
        private readonly List<StructureCell> touching = new List<StructureCell>();
        private readonly Dictionary<int, GrowthEngine> growth = new Dictionary<int, GrowthEngine>();
        private GrowthCatalog growthCatalog;
        private IGrowthRules growthRules;
        private Lore.LoreCatalog growthLore;
        private Facility.FacilityCatalog growthFacility;

        /// <param name="useCache">false ise her site her istekte yeniden üretilir (yalnızca testler için).</param>
        /// <param name="definition">Dünyanın katman listesi; null ise WorldDefinition.Default.</param>
        public SiteStructureSource(WorldSettings settings = null, bool useCache = true, WorldDefinition definition = null)
        {
            this.settings = settings ?? WorldSettings.Default;
            this.definition = definition ?? WorldDefinition.Default;
            if (useCache) cache = new SiteCache(this.settings, this.settings.SiteCacheCapacity, this.definition);
        }

        public WorldDefinition Definition => definition;

        public WorldSettings Settings => settings;

        /// <summary>Önbellek kapalıysa null.</summary>
        public SiteCache Cache => cache;

        /// <summary>
        /// Büyümenin şablonları ve kuralları (M8). Yalnızca o seed'in büyümesi başlamadan önce verilir; null ise
        /// prosedürel set ve varsayılan tablo. lore null ise varsayılan lore verisi (docs/LORE.md); rules null ise
        /// lore kuralları (temel tablo + lore satırları).
        /// </summary>
        public void UseGrowth(GrowthCatalog catalog, IGrowthRules rules = null, Lore.LoreCatalog lore = null,
            Facility.FacilityCatalog facility = null)
        {
            if (growth.Count > 0) throw new InvalidOperationException("Büyüme başladıktan sonra şablonlar değiştirilemez.");

            growthCatalog = catalog;
            growthRules = rules;
            growthLore = lore;
            growthFacility = facility;
        }

        /// <summary>Seed'in büyümesi (kapı açılınca üretim ve kaydı); ilk istekte kurulur.</summary>
        public GrowthEngine Growth(int worldSeed)
        {
            if (growth.TryGetValue(worldSeed, out GrowthEngine engine)) return engine;

            GrowthCatalog catalog = growthCatalog ?? (definition.IsFacility ? GrowthCatalog.Facility : null);
            engine = new GrowthEngine(worldSeed, this, catalog, growthRules, lore: growthLore, facility: growthFacility);
            growth.Add(worldSeed, engine);
            return engine;
        }

        /// <summary>Seed'in büyümesi kurulduysa onu verir (sorgu yeni kayıt açmasın).</summary>
        public bool TryGetGrowth(int worldSeed, out GrowthEngine engine) => growth.TryGetValue(worldSeed, out engine);

        /// <summary>
        /// Hücrenin güncel nesnesi: büyümüş parçanın hücreleri bir kapısı bağlanınca yeniden kurulur (aynı kimlik,
        /// yeni nesne). Hücre nesnesi saklayan her yer (hedef hücre, kapı görünümü, adres) bunu kullanır. İskelet
        /// hücresi değişmez, olduğu gibi döner. Null için null.
        /// </summary>
        public StructureCell Current(int worldSeed, StructureCell cell)
        {
            if (cell == null || !growth.TryGetValue(worldSeed, out GrowthEngine engine)) return cell;

            return engine.Ledger.TryGetCell(cell.Id, out StructureCell current) ? current : cell;
        }

        /// <summary>Orijindeki sabit başlangıç odası.</summary>
        public static PrismRoom SpawnRoom => TestComplex.Spawn.Rooms[0];

        /// <summary>Arka planda üretilmekte olan site sayısı.</summary>
        public int PendingCount => pending.Count;

        /// <summary>Arka planda üretilip önbelleğe alınan site sayısı.</summary>
        public long PrefetchedCount { get; private set; }

        /// <summary>Ana iş parçacığında üretilmek zorunda kalınan site sayısı (önbellek kapalıyken her istek).</summary>
        public long GeneratedNowCount { get; private set; }

        public Site GetSite(int worldSeed, SiteCoord coord)
        {
            if (cache == null)
            {
                GeneratedNowCount++;
                return SiteGenerator.Generate(worldSeed, settings, coord, definition);
            }

            if (pending.Count > 0 && !cache.Contains(worldSeed, coord) &&
                pending.TryGetValue(new SiteKey(worldSeed, coord), out SitePrefetchJob job))
            {
                // Başlamış iş beklenir (kalan süresi baştan üretmekten kısadır). Kuyrukta, başka işlerin arkasında
                // bekleyen iş beklenmez: site burada üretilir, sonuç aynıdır; arka plandaki sonuç atılır.
                pending.Remove(new SiteKey(worldSeed, coord));
                if (job.HasStarted)
                {
                    cache.Add(job.Task.Result, worldSeed);
                    PrefetchedCount++;
                }
                else
                {
                    GeneratedNowCount++;
                    cache.Add(SiteGenerator.Generate(worldSeed, settings, coord, definition), worldSeed);
                }
            }
            else if (!cache.Contains(worldSeed, coord))
            {
                GeneratedNowCount++;
            }

            return cache.Get(worldSeed, coord);
        }

        /// <summary>Siteyi önbellekte yoksa arka planda üretmeye başlar. Önbellek kapalıysa bir şey yapmaz.</summary>
        public void Prefetch(int worldSeed, SiteCoord coord)
        {
            if (cache == null || cache.Contains(worldSeed, coord)) return;

            var key = new SiteKey(worldSeed, coord);
            if (pending.ContainsKey(key)) return;

            pending.Add(key, new SitePrefetchJob(worldSeed, settings, coord, definition));
        }

        /// <summary>
        /// Bölgenin sorgusunun okuyacağı siteleri (değen siteler ve batı/güney komşuları) hemen hazırlar:
        /// eksik olanlar paralel üretilir, hepsi beklenir. Akış başlarken kullanılır; sıralı üretimden kısa sürer,
        /// sonuç aynıdır. Bellek ayırır.
        /// </summary>
        public void PrepareNow(int worldSeed, Aabb bounds)
        {
            if (cache == null) return;

            GetRange(bounds, out SiteCoord min, out SiteCoord max);
            var keys = new List<SiteKey>();
            var tasks = new List<Task<Site>>();
            for (int z = min.Z; z <= max.Z; z++)
            {
                for (int x = min.X; x <= max.X; x++)
                {
                    var coord = new SiteCoord(x, z);
                    if (cache.Contains(worldSeed, coord)) continue;

                    var key = new SiteKey(worldSeed, coord);
                    Task<Site> task;
                    if (pending.TryGetValue(key, out SitePrefetchJob job) && job.HasStarted) task = job.Task;
                    else task = Task.Run(() => SiteGenerator.Generate(worldSeed, settings, coord, definition)); // Kuyruktaki iş beklenmez.

                    pending.Remove(key);
                    keys.Add(key);
                    tasks.Add(task);
                }
            }

            for (int i = 0; i < tasks.Count; i++)
            {
                cache.Add(tasks[i].Result, keys[i].Seed);
                PrefetchedCount++;
            }
        }

        /// <summary>
        /// Biten arka plan işlerini önbelleğe alır; bitmeyenleri beklemez. Ana iş parçacığından, her karede
        /// çağrılabilir: bekleyen iş yoksa bellek ayırmaz.
        /// </summary>
        public int CompletePrefetches()
        {
            if (pending.Count == 0) return 0;

            finished.Clear();
            foreach (KeyValuePair<SiteKey, SitePrefetchJob> pair in pending)
            {
                if (pair.Value.Task.IsCompleted) finished.Add(pair.Key);
            }

            for (int i = 0; i < finished.Count; i++)
            {
                Task<Site> task = pending[finished[i]].Task;
                pending.Remove(finished[i]);
                cache.Add(task.Result, finished[i].Seed);
                PrefetchedCount++;
            }

            return finished.Count;
        }

        /// <inheritdoc/>
        /// <summary>İskeletin hücreleri (site sırasıyla), sonra büyümüş hücreler (kayıt sırasıyla).</summary>
        public void Query(int worldSeed, Aabb bounds, List<StructureCell> output)
        {
            QuerySkeleton(worldSeed, bounds, output);
            if (growth.TryGetValue(worldSeed, out GrowthEngine engine)) engine.Ledger.Query(bounds, output);
        }

        /// <summary>Yalnızca iskeletin hücreleri.</summary>
        public void QuerySkeleton(int worldSeed, Aabb bounds, List<StructureCell> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            GetRange(bounds, out SiteCoord min, out SiteCoord max);
            for (int z = min.Z; z <= max.Z; z++)
            {
                for (int x = min.X; x <= max.X; x++)
                {
                    GetSite(worldSeed, new SiteCoord(x, z)).AddTouching(bounds, output, scratch);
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
                    // Önce hücrenin kesin kutusu: hücre sorgusuyla aynı hücreler (oda kutusu daha bol tutulur).
                    touching.Clear();
                    GetSite(worldSeed, new SiteCoord(x, z)).AddTouching(bounds, touching, scratch);
                    AddRooms(touching, bounds, output);
                }
            }

            if (!growth.TryGetValue(worldSeed, out GrowthEngine engine)) return;

            touching.Clear();
            engine.Ledger.Query(bounds, touching);
            AddRooms(touching, bounds, output);
        }

        private static void AddRooms(List<StructureCell> cells, Aabb bounds, List<PrismRoom> output)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                IReadOnlyList<PrismRoom> rooms = cells[i].Rooms;
                for (int r = 0; r < rooms.Count; r++)
                {
                    if (rooms[r].Bounds.TouchesRegion(bounds)) output.Add(rooms[r]);
                }
            }
        }

        /// <inheritdoc/>
        /// <summary>Hücre bir hazır oda modülünün kutusuysa yerleşimi (büyüme kaydında aranır).</summary>
        public bool TryGetModule(int worldSeed, StructureCell cell, out Modules.ModulePlacement placement)
        {
            if (cell == null) throw new ArgumentNullException(nameof(cell));

            placement = null;
            if (!growth.TryGetValue(worldSeed, out GrowthEngine engine) || !engine.Ledger.TryGetPiece(cell.Id, out GrowthPiece piece))
            {
                return false;
            }

            placement = piece.ModulePlacement;
            return placement != null;
        }

        public bool TryGetLinkedCell(int worldSeed, StructureCell from, int portalIndex, out StructureCell linked)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));

            linked = null;
            CellPortal portal = from.Portals[portalIndex];
            growth.TryGetValue(worldSeed, out GrowthEngine engine);
            ulong target;
            if (portal.HasLink) target = portal.LinkedCellId;
            else if (engine == null || !engine.Ledger.TryGetSkeletonLink(portal.DoorId, out target)) return false;

            // Önce büyümüş hücreler; sonra bağlı hücre aynı sitede ya da (trunk ile) komşu sitededir.
            if (engine != null && engine.Ledger.TryGetCell(target, out linked)) return true;

            Aabb box = from.Bounds;
            SiteCoord center = SiteMath.SiteOf(settings, (box.Min.X + box.Max.X) * 0.5, (box.Min.Z + box.Max.Z) * 0.5);
            if (GetSite(worldSeed, center).TryGetCell(target, out linked)) return true;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    if (GetSite(worldSeed, new SiteCoord(center.X + dx, center.Z + dz)).TryGetCell(target, out linked))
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
