using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir sitenin üretim durumu: katmanlar bunu okur ve doldurur. Yalnızca bir site üretimi süresince yaşar.
    /// Liste sıraları çıktının parçasıdır (portal ve hücre sırası); katmanlar yalnızca sona ekler.
    /// </summary>
    public sealed class SiteContext
    {
        private List<RampSegment> rampPlan;
        private Shaft shaft;
        private StructureCell shaftCell;

        public int WorldSeed { get; }
        public WorldSettings Settings { get; }
        public SiteCoord Coord { get; }
        public ShaftShape Shape { get; }

        /// <summary>Site merkezi (metre).</summary>
        public double CenterX { get; }
        public double CenterZ { get; }

        /// <summary>Site karesinin yarı boyu (1/16 m).</summary>
        public long Half { get; }

        public SiteStage Stage { get; internal set; }

        /// <summary>Komşulara giden trunk'lar (TrunkLayer doldurur).</summary>
        public List<SiteLink> Links { get; } = new List<SiteLink>(4);

        /// <summary>TrunkLayer'ın ilk kapısının Portals içindeki sırası (trunk i = TrunkPortalStart + i).</summary>
        public int TrunkPortalStart { get; set; }

        /// <summary>Kök sitede spawn kapısının Portals içindeki sırası (yoksa -1).</summary>
        public int SpawnPortal { get; set; } = -1;

        /// <summary>Şaftın kapıları (eklenme sırası şaftın kapı numaralarının sırasıdır).</summary>
        public List<RampPortal> Portals { get; } = new List<RampPortal>();

        /// <summary>Ayrılmış tamsayı şekiller (site merkezine göre); ilki her zaman şaftın kendisidir.</summary>
        public List<ReservedShape> Reserved { get; } = new List<ReservedShape>();

        /// <summary>
        /// Rampa planı (deneme kapılarıyla güncellenir). İlk sorulduğunda o anki kapılarla kurulur; varsayılan dünyada
        /// trunk ve spawn kapılarından sonra, oda kollarından önce. Kapılar rampaya sığmıyorsa hata verir.
        /// </summary>
        public List<RampSegment> RampPlan
        {
            get
            {
                if (rampPlan != null) return rampPlan;

                if (Portals.Count == 0)
                {
                    throw new InvalidOperationException($"{Coord}: rampa planı için şaftta henüz kapı yok (trunk katmanından sonra sorulmalı).");
                }

                rampPlan = new List<RampSegment>();
                if (!RampPlanner.TryPlan(SiteRules.SpecFor(Shape, Portals), Portals, rampPlan, out string error))
                {
                    throw new InvalidOperationException($"{Coord}: trunk kapıları rampaya sığmıyor. {error}");
                }

                return rampPlan;
            }
        }

        /// <summary>Connect aşamasından itibaren: kurulmuş şaft (kapı numaraları PortalSlots'ta, Portals sırasıyla).</summary>
        public Shaft Shaft
        {
            get => shaft ?? throw new InvalidOperationException($"{Coord}: şaft henüz kurulmadı; ShaftLayer'ın Connect aşamasından sonra okunur.");
            set => shaft = value;
        }

        /// <summary>Şaft kuruldu mu (Shaft okunabilir mi)?</summary>
        public bool HasShaft => shaft != null;

        public ShaftInterior Interior { get; set; }

        /// <summary>Şafta bağlanan portal bağlantıları (Connect aşamasında eklenir).</summary>
        public List<PortalLink> ShaftLinks { get; } = new List<PortalLink>();

        /// <summary>Build aşamasından itibaren: şaftın hücresi.</summary>
        public StructureCell ShaftCell
        {
            get => shaftCell ?? throw new InvalidOperationException($"{Coord}: şaft hücresi henüz yok; ShaftLayer'ın Build aşamasından sonra okunur.");
            set => shaftCell = value;
        }

        /// <summary>Şaft hücresi kuruldu mu?</summary>
        public bool HasShaftCell => shaftCell != null;

        /// <summary>Sitenin bütün hücreleri, sorgu sırasıyla.</summary>
        public List<StructureCell> Cells { get; } = new List<StructureCell>();

        /// <summary>Yerleşmiş hazır oda modülleri (M7 aşama 3); hücreleri Cells'tedir.</summary>
        public List<Modules.ModulePlacement> Modules { get; } = new List<Modules.ModulePlacement>();

        public List<StructureCell> Trunks { get; } = new List<StructureCell>();
        public List<ChamberChain> Chambers { get; } = new List<ChamberChain>();
        public List<StairwellChain> Stairwells { get; } = new List<StairwellChain>();
        public List<LabEntrance> LabEntrances { get; } = new List<LabEntrance>();
        public LabPlanStats LabStats { get; } = new LabPlanStats();

        public SiteContext(int worldSeed, WorldSettings settings, SiteCoord coord)
        {
            WorldSeed = worldSeed;
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Coord = coord;
            Shape = SiteShafts.ShapeOf(worldSeed, settings, coord);
            CenterX = SiteMath.CenterX(settings, coord);
            CenterZ = SiteMath.CenterZ(settings, coord);
            Half = SiteMath.HalfSizeUnits(settings);
        }

        /// <summary>Katmanın bu site için kök hash'i (seed, site, katmanın kanalı).</summary>
        public ulong LayerHash(ISiteLayer layer) => WorldHash.Hash(WorldSeed, Coord.X, Coord.Z, (HashChannel)layer.Channel);
    }
}
