using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Şaftın iç dolgusu: en üst platformdan aşağı BandHeight'lık bantlar. Kurulurken her bandın ucuz
    /// özeti (InteriorBandSpec: yoğunluk, bağlantı sahanlığı, çerçeve) hesaplanır; böylece Shaft hangi
    /// sahanlığın korkuluğunu açacağını bilir. Bandın parçaları ancak bir chunk o yüksekliği isteyince
    /// üretilir ve küçük bir önbellekte tutulur; 3000 m'lik şaft hiçbir zaman bütün üretilmez.
    /// <para>
    /// Yoğunluk bölgeleri: üç bantlık gruplar 0-3 seviyesi çeker (0: bant boş), bant kendi küçük oynamasını
    /// ekler. Kule (CentralCore) her bantta vardır, boş bantlarda da.
    /// </para>
    /// <para>
    /// Tabansız şaftta bantlar rampanın bittiği en alt sahanlıkta biter. Asılı küp kuralı verilirse (ucu açık taşıyıcı
    /// ayak) küpler bantlardan önce yerleşir (HangingPlanner) ve bantlar onları engel sayar; küpler kurulurken bir kez
    /// katı olur, uzak halkada da çizilir (ayrıntı değil).
    /// </para>
    /// </summary>
    public sealed class ShaftInterior : ICellInterior
    {
        /// <summary>Önbellekteki bant sayısı: 64 × 28 m = 1792 m; görüş mesafesinin (512 m) iki katından fazlası.</summary>
        public const int CacheCapacity = 64;

        /// <summary>Bütçe çarpanının her adımı (yarım genişlik, 1/16 m; 48 m) ve en büyük çarpan.</summary>
        public const int SizeStepUnits = 48 * 16;
        public const int MaxSizeFactor = 3;

        // Her karar kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private const int DrawTower = 1;
        private const int DrawConnector = 2;
        private const int DrawJitter = 3;
        private const int DrawBand = 1000;
        private const int DrawZone = 100000;
        private const int ZoneBands = 3;

        private readonly InteriorBandSpec[] bands;
        private readonly HangingSite[] hangingSites;
        private readonly ConvexSolid[] hangingSolids;
        private readonly HashSet<int> openRails = new HashSet<int>();
        private readonly int topY;
        private readonly int bandHeight;

        private readonly object gate = new object();

        // Arka planda üretilmekte olan bantlar (gate altında).
        private readonly HashSet<int> pending = new HashSet<int>();

        // Bunlardan sırası gelmeyenler: şaft başına tek iş parçacığı üretir (hepsi birden bellek ayırınca GC ana iş
        // parçacığını durduruyordu).
        private readonly Queue<int> queued = new Queue<int>();
        private bool isGenerating;
        private readonly int[] cachedBand = new int[CacheCapacity];
        private readonly ConvexSolid[][] cachedSolids = new ConvexSolid[CacheCapacity][];
        private readonly long[] cachedStamp = new long[CacheCapacity];
        private long clock;

        public InteriorLayout Layout { get; }

        /// <summary>Bağlantı köprüsü alan sahanlıklar (Segments sırası): Shaft bunların korkuluğunu açar.</summary>
        public ICollection<int> OpenRails => openRails;

        public int BandCount => bands.Length;

        /// <summary>Asılı küpler ("asılı yer" kayıtları), yukarıdan aşağıya; kural yoksa boş.</summary>
        public IReadOnlyList<HangingSite> HangingSites => hangingSites;

        /// <summary>Küplerin katıları (HangingSites ile aynı sırada).</summary>
        public IReadOnlyList<ConvexSolid> HangingSolids => hangingSolids;

        /// <summary>Tanı: bütçesi olan (kasıtlı boş bölge değil) bantlar; bunlardan sahanlığı olmadığı için ve hub sığmadığı için boş kalanlar.</summary>
        public int BudgetedBandCount { get; }
        public int NoLandingBandCount { get; }
        public int HubMissBandCount { get; }
        public int BandHeight => bandHeight;

        /// <summary>Bugüne dek üretilen bant sayısı (önbellek kaçırmaları).</summary>
        public int GeneratedBandCount { get; private set; }

        /// <param name="plan">Şaftın rampası (RampPlanner.Plan(spec, kapılar)).</param>
        /// <param name="bandHeightMeters">WorldSettings.InteriorBandMeters.</param>
        /// <param name="hanging">Asılı küplerin kuralı (yalnızca ucu açık şaft); null ise küp yok.</param>
        public ShaftInterior(
            int worldSeed, ShaftSpec spec, IReadOnlyList<RampSegment> plan, double centerX, double centerZ,
            InteriorLayout layout, int bandHeightMeters, HangingRule hanging = null)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            Layout = layout;
            topY = spec.TopLandingY;
            bandHeight = bandHeightMeters * StructureUnits.PerMeter;
            for (int i = 0; i < CacheCapacity; i++) cachedBand[i] = -1;

            ulong shaftHash = WorldHash.Hash(worldSeed, unchecked((int)spec.Id), unchecked((int)(spec.Id >> 32)),
                HashChannel.ShaftInterior);
            // Tabansız şaftta bantlar rampanın sonuna (en alt sahanlık) kadar; ötesi çıplak duvardır.
            int lowestLanding = LowestLanding(plan);
            int count = spec.HasFloor
                ? Math.Max(0, (topY - spec.FloorY + bandHeight - 1) / bandHeight)
                : Math.Max(0, (topY - lowestLanding) / bandHeight + 1);
            bands = new InteriorBandSpec[count];

            InteriorStyle style = InteriorStyle.For(layout);
            bool hasTower = layout == InteriorLayout.CentralCore && spec.Form == ShaftForm.Rectangle;
            int towerHalf = hasTower ? 192 + 16 * SiteRandom.Pick(shaftHash, DrawTower, 9) : 0;

            // Büyük şaft seyrek görünmesin: bütçe yarım genişlikle büyür (48 m'de bir kat, en çok 3 kat; tamsayı).
            int half = spec.Form == ShaftForm.Polygon ? spec.Radius : Math.Min(spec.HalfWidth, spec.HalfDepth);
            int sizeFactor = Math.Max(1, Math.Min(MaxSizeFactor, (half + SizeStepUnits / 2) / SizeStepUnits));

            // Sahanlıklar bantlarına: her bantta adayların sayısı, sonra seçilen sıradaki aday.
            var candidates = new int[count];
            var budgets = new int[count];
            var hashes = new ulong[count];
            var levels = new int[count];
            for (int b = 0; b < count; b++)
            {
                hashes[b] = SiteRandom.Draw(shaftHash, DrawBand + b);
                int level = layout == InteriorLayout.Empty ? 0 : SiteRandom.Pick(shaftHash, DrawZone + b / ZoneBands, 4);
                levels[b] = level;
                int budget = style.BudgetFor(level);
                budgets[b] = budget > 0 ? (budget + SiteRandom.Pick(hashes[b], DrawJitter, 3)) * sizeFactor : 0;
            }

            for (int i = 0; i < plan.Count; i++)
            {
                if (IsCandidate(spec, plan[i], out int band)) candidates[band]++;
            }

            var chosen = new int[count];
            for (int b = 0; b < count; b++)
            {
                chosen[b] = budgets[b] > 0 && candidates[b] > 0 ? SiteRandom.Pick(hashes[b], DrawConnector, candidates[b]) : -1;
            }

            var connector = new int[count];
            for (int b = 0; b < count; b++) connector[b] = -1;
            for (int i = 0; i < plan.Count; i++)
            {
                if (!IsCandidate(spec, plan[i], out int band) || chosen[band] < 0) continue;
                if (chosen[band]-- == 0) connector[band] = i;
            }

            var footprint = new RoomFootprint();
            footprint.Compute(Shaft.BareRoom(spec, centerX, centerZ));
            double ramp = StructureUnits.ToMeters(spec.RampWidth);
            for (int b = 0; b < count; b++)
            {
                int rawTop = topY - b * bandHeight;
                int rawBottom = rawTop - bandHeight;
                int bottom = Math.Max(rawBottom, spec.FloorY + InteriorPlanner.SlabThickness);
                int segment = connector[b];

                // Çerçeve: +X bağlantı sahanlığına doğru (yoksa +X dünya). Dikdörtgende tam eksene oturtulur.
                double axisX = 1.0;
                double axisZ = 0.0;
                double landingEdge = 0.0;
                int landingY = 0;
                int axisCos = 65536, axisSin = 0;
                if (segment >= 0)
                {
                    Shaft.GetPathLine(spec, footprint, plan[segment].Edge, ramp, out Vec3 a, out Vec3 c);
                    double dx = (a.X + c.X) * 0.5 - centerX;
                    double dz = (a.Z + c.Z) * 0.5 - centerZ;
                    double length = Math.Sqrt(dx * dx + dz * dz);
                    axisX = dx / length;
                    axisZ = dz / length;
                    landingEdge = length * StructureUnits.PerMeter;
                    if (spec.Form == ShaftForm.Rectangle)
                    {
                        bool alongX = Math.Abs(axisX) >= Math.Abs(axisZ);
                        axisX = alongX ? Math.Sign(axisX) : 0.0;
                        axisZ = alongX ? 0.0 : Math.Sign(axisZ);
                    }

                    landingY = (int)Math.Round(plan[segment].StartY * StructureUnits.PerMeter);

                    // Aynı eksenin tamsayı hali (asılı küplerin çerçeveye çevrilmesi; kararlar yalnızca bunu kullanır).
                    if (spec.Form == ShaftForm.Polygon)
                    {
                        StructureUnits.EdgeNormalQ16(spec.Sides, plan[segment].Edge, out axisCos, out axisSin);
                    }
                    else
                    {
                        axisCos = (int)axisX * 65536;
                        axisSin = (int)axisZ * 65536;
                    }
                }

                // İç apothem (kenar ortasına uzaklık) bant çerçevesinin X ve Z eksenleri boyunca.
                bool frameAlongX = Math.Abs(axisX) >= Math.Abs(axisZ);
                int apothemX = spec.Form == ShaftForm.Polygon
                    ? (int)(((long)spec.Radius * StructureUnits.CosQ16(spec.Sides)) >> 16)
                    : frameAlongX ? spec.HalfWidth : spec.HalfDepth;
                int apothemZ = spec.Form == ShaftForm.Polygon ? apothemX : frameAlongX ? spec.HalfDepth : spec.HalfWidth;
                int inset = spec.RampWidth + InteriorPlanner.WallMargin;

                var bandSpec = new InteriorBandSpec(
                    b, layout, hashes[b], budgets[b], bottom, rawTop, segment, landingY,
                    apothemX - spec.RampWidth + InteriorPlanner.ConnectorOverlap, landingEdge, spec.Form == ShaftForm.Polygon,
                    apothemX - inset, apothemX - inset, apothemZ - inset, towerHalf,
                    Math.Max(rawBottom, spec.FloorY), rawTop, centerX, centerZ, axisX, axisZ, levels[b], axisCos, axisSin);

                if (budgets[b] > 0)
                {
                    BudgetedBandCount++;
                    if (segment < 0) NoLandingBandCount++;
                }

                // Hub sığmazsa bant boş kalır; korkuluk da açılmaz.
                if (segment >= 0 && !InteriorPlanner.HubFits(bandSpec))
                {
                    HubMissBandCount++;
                    bandSpec = new InteriorBandSpec(
                        b, layout, hashes[b], 0, bottom, rawTop, -1, 0, bandSpec.LandingX, 0.0, bandSpec.IsRound,
                        bandSpec.Radius, bandSpec.HalfX, bandSpec.HalfZ, towerHalf, bandSpec.TowerBottom, rawTop,
                        centerX, centerZ, 1.0, 0.0, levels[b]);
                }

                bands[b] = bandSpec;
                if (bandSpec.HasConnector) openRails.Add(segment);
            }

            // Asılı küpler bantlardan önce (bağlantı köprüsü ve hub'ı kapatmadan) yerleşir; bantlar onları engel sayar.
            hangingSites = HangingPlanner.Plan(hanging, shaftHash, spec, topY, lowestLanding, bands, bandHeight);
            hangingSolids = new ConvexSolid[hangingSites.Length];
            if (hangingSites.Length == 0) return;

            int clearance = hanging.CatwalkClearanceMeters * StructureUnits.PerMeter;
            var obstacles = new List<InteriorObstacle>();
            for (int b = 0; b < count; b++)
            {
                if (!bands[b].HasContent) continue;

                obstacles.Clear();
                foreach (HangingSite site in hangingSites)
                {
                    if (HangingPlanner.TouchesBand(site, bands[b], clearance)) obstacles.Add(HangingPlanner.ToBandFrame(site, bands[b], clearance));
                }

                if (obstacles.Count > 0) bands[b] = bands[b].WithObstacles(obstacles.ToArray());
            }

            for (int i = 0; i < hangingSites.Length; i++) hangingSolids[i] = CubeSolid(hangingSites[i], centerX, centerZ);
        }

        // Küpün katısı: düz gri, çizilir ve çarpışır; üstü yürünebilir (düşen oyuncu üstüne inebilir); ayrıntı değil.
        private static ConvexSolid CubeSolid(in HangingSite site, double centerX, double centerZ)
        {
            double x0 = centerX + (site.X - site.Half) / (double)StructureUnits.PerMeter;
            double x1 = centerX + (site.X - site.Half + site.Size) / (double)StructureUnits.PerMeter;
            double z0 = centerZ + (site.Z - site.Half) / (double)StructureUnits.PerMeter;
            double z1 = centerZ + (site.Z - site.Half + site.Size) / (double)StructureUnits.PerMeter;
            double y = site.Y / (double)StructureUnits.PerMeter;
            return ConvexSolid.CreateSlab(new Vec3(x0, y, z0), new Vec3(x0, y, z1), new Vec3(x1, y, z0), new Vec3(x1, y, z1),
                site.Size / (double)StructureUnits.PerMeter, true);
        }

        // Rampanın en alçak sahanlığı (1/16 m).
        private static int LowestLanding(IReadOnlyList<RampSegment> plan)
        {
            int lowest = int.MaxValue;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].IsLanding) lowest = Math.Min(lowest, (int)Math.Round(plan[i].StartY * StructureUnits.PerMeter));
            }

            return lowest;
        }

        public InteriorBandSpec GetBandSpec(int band) => bands[band];

        /// <summary>Yüksekliğin bandı (en üst platformun altında 0'dan başlar); bant dışıysa -1.</summary>
        public int BandOf(int y)
        {
            if (y > topY) return -1;
            int band = WorldMath.FloorDiv(topY - y, bandHeight);
            return band < bands.Length ? band : -1;
        }

        /// <summary>Bandın planı (önbelleğe girmez; testler ve tanılama için).</summary>
        public InteriorBand PlanBand(int band) => InteriorPlanner.Plan(bands[band]);

        public void AddSolids(Aabb region, List<ConvexSolid> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            for (int i = 0; i < hangingSolids.Length; i++)
            {
                if (hangingSolids[i].Bounds.TouchesRegion(region)) output.Add(hangingSolids[i]);
            }

            if (!TryGetBandRange(region, out int first, out int last)) return;

            for (int b = first; b <= last; b++)
            {
                if (!bands[b].HasContent) continue;

                ConvexSolid[] solids = GetSolids(b);
                for (int i = 0; i < solids.Length; i++) output.Add(solids[i]);
            }
        }

        public bool IsReady(Aabb region)
        {
            if (!TryGetBandRange(region, out int first, out int last)) return true;

            lock (gate)
            {
                for (int b = first; b <= last; b++)
                {
                    if (bands[b].HasContent && FindCached(b) < 0) return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Bölgenin önbellekte olmayan bantlarını arka planda, tek iş parçacığında sırayla üretir; bitince önbelleğe girer.
        /// Üretim saf fonksiyondur: hangi iş parçacığında, hangi sırayla yapıldığı sonucu değiştirmez.
        /// </summary>
        public void Prefetch(Aabb region)
        {
            if (!TryGetBandRange(region, out int first, out int last)) return;

            lock (gate)
            {
                for (int b = first; b <= last; b++)
                {
                    if (!bands[b].HasContent || FindCached(b) >= 0 || !pending.Add(b)) continue;

                    queued.Enqueue(b);
                }

                if (queued.Count == 0 || isGenerating) return;
                isGenerating = true;
            }

            Task.Run(GenerateQueued);
        }

        /// <summary>Arka planda üretilmekte olan bant sayısı.</summary>
        private int failedBands;

        public int PendingBandCount
        {
            get
            {
                lock (gate) return pending.Count;
            }
        }

        /// <summary>Arka planda hata veren bant sayısı (o bantlar ilk sorguda senkron üretilir).</summary>
        public int FailedBandCount
        {
            get
            {
                lock (gate) return failedBands;
            }
        }

        // Sıradaki bantları tek iş parçacığında, art arda üretir.
        private void GenerateQueued()
        {
            while (true)
            {
                int band;
                lock (gate)
                {
                    if (queued.Count == 0)
                    {
                        isGenerating = false;
                        return;
                    }

                    band = queued.Dequeue();
                }

                GenerateInBackground(band);
            }
        }

        private void GenerateInBackground(int band)
        {
            ConvexSolid[] solids = null;
            try
            {
                solids = InteriorSolids.Create(InteriorPlanner.Plan(bands[band]));
            }
            catch (Exception)
            {
                // Hata bandı sonsuza dek "bekliyor" bırakmasın: kayıt düşülür, sorgu senkron dener.
                solids = null;
            }
            finally
            {
                lock (gate)
                {
                    pending.Remove(band);
                    if (solids == null) failedBands++;
                    else if (FindCached(band) < 0) Store(band, solids); // Ana iş parçacığı kendisi üretmediyse.
                }
            }
        }

        // Bölgenin değdiği bantlar; hiç bant yoksa ya da bölge şaftın üstündeyse false.
        private bool TryGetBandRange(Aabb region, out int first, out int last)
        {
            first = 0;
            last = -1;
            if (bands.Length == 0) return false;

            int high = (int)Math.Ceiling(region.Max.Y * StructureUnits.PerMeter);
            int low = (int)Math.Floor(region.Min.Y * StructureUnits.PerMeter);
            if (low > topY) return false;

            first = high >= topY ? 0 : WorldMath.FloorDiv(topY - high, bandHeight);
            last = Math.Min(bands.Length - 1, WorldMath.FloorDiv(topY - low, bandHeight));
            return first <= last;
        }

        // gate altında çağrılır.
        private int FindCached(int band)
        {
            for (int i = 0; i < CacheCapacity; i++)
            {
                if (cachedBand[i] == band) return i;
            }

            return -1;
        }

        // gate altında çağrılır: en eskisinin yerine koyar.
        private void Store(int band, ConvexSolid[] solids)
        {
            clock++;
            int oldest = 0;
            for (int i = 1; i < CacheCapacity; i++)
            {
                if (cachedStamp[i] < cachedStamp[oldest]) oldest = i;
            }

            GeneratedBandCount++;
            cachedBand[oldest] = band;
            cachedSolids[oldest] = solids;
            cachedStamp[oldest] = clock;
        }

        // Önbellekte varsa onu verir (bellek ayırmaz); yoksa üretir ve en eskisinin yerine koyar.
        private ConvexSolid[] GetSolids(int band)
        {
            lock (gate)
            {
                clock++;
                int oldest = 0;
                for (int i = 0; i < CacheCapacity; i++)
                {
                    if (cachedBand[i] == band)
                    {
                        cachedStamp[i] = clock;
                        return cachedSolids[i];
                    }

                    if (cachedStamp[i] < cachedStamp[oldest]) oldest = i;
                }

                ConvexSolid[] solids = InteriorSolids.Create(InteriorPlanner.Plan(bands[band]));
                Store(band, solids);
                return solids;
            }
        }

        // Düz sahanlık (köşe değil) ve yüzeyi bandın kullanılabilir aralığında mı?
        private bool IsCandidate(ShaftSpec spec, in RampSegment segment, out int band)
        {
            band = -1;
            if (!segment.IsLanding) return false;

            int y = (int)Math.Round(segment.StartY * StructureUnits.PerMeter);
            if (y >= topY) return false;

            band = (topY - y) / bandHeight;
            if (band >= bands.Length) return false;

            int top = topY - band * bandHeight;
            int bottom = Math.Max(top - bandHeight, spec.FloorY + InteriorPlanner.SlabThickness);
            return y >= bottom + InteriorPlanner.BandClearance && y <= top - InteriorPlanner.BandClearance;
        }
    }
}
