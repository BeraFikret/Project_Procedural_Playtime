using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir site: ortasında bir şaft, ona bağlı oda kolları ve sahibi olduğu (doğu, kuzey) trunk koridorları.
    /// Kök sitede spawn kompleksi de vardır. Saf fonksiyonun sonucudur, değişmez.
    /// </summary>
    public sealed class Site
    {
        // Bundan yüksek hücreler (şaft) dikey aramaya girmez, her sorguda denenir (metre).
        private const double TallCellMeters = 96.0;

        private readonly StructureCell[] cells;
        private readonly Dictionary<ulong, int> indexById;

        // Alçak hücreler tabanlarına göre sıralı; en yükseğinin boyu aramanın payıdır.
        private readonly int[] byBottom;
        private readonly double[] bottoms;
        private readonly double maxLowHeight;
        private readonly int[] tallCells;
        private readonly SiteLink[] links;
        private readonly ChamberChain[] chambers;
        private readonly StairwellChain[] stairwells;
        private readonly StructureCell[] trunks;
        private readonly Labs.LabEntrance[] labEntrances;
        private readonly Labs.LabBlock[] labBlocks;
        private readonly Dictionary<ulong, Labs.LabBlock> labByKey;
        private readonly Modules.ModulePlacement[] modules;

        public SiteCoord Coord { get; }
        public int Tier => Coord.Tier;
        public ShaftShape Shape { get; }
        public Shaft Shaft { get; }
        public StructureCell ShaftCell { get; }

        /// <summary>Şaftın iç dolgusu (bantlar istendikçe üretilir).</summary>
        public Interiors.ShaftInterior Interior => (Interiors.ShaftInterior)ShaftCell.Interior;

        public bool HasParent { get; }

        /// <summary>Ebeveyn siteye giden yön (kökte anlamsız).</summary>
        public SiteDirection ParentDirection { get; }

        /// <summary>Komşulara giden trunk'lar (doğu, kuzey, batı, güney sırasıyla, olanlar).</summary>
        public IReadOnlyList<SiteLink> Links => links;

        public IReadOnlyList<ChamberChain> Chambers => chambers;

        /// <summary>Oda yerine merdiven boşluğuna (insan ölçekli şafta) giden kollar.</summary>
        public IReadOnlyList<StairwellChain> Stairwells => stairwells;

        /// <summary>Bu sitenin sahibi olduğu trunk hücreleri.</summary>
        public IReadOnlyList<StructureCell> Trunks => trunks;

        /// <summary>Bütün hücreler, sorgu sırasıyla: sabit kök hücreleri, şaft, trunk'lar, oda kolları.</summary>
        public IReadOnlyList<StructureCell> Cells => cells;

        /// <summary>Lab blokları (M6b). Katları tembeldir: Cells'te yoktur, istendikçe üretilir.</summary>
        public IReadOnlyList<Labs.LabBlock> LabBlocks => labBlocks;

        /// <summary>Blokların şaft girişleri (L koridorları; hücreleri Cells'tedir).</summary>
        public IReadOnlyList<Labs.LabEntrance> LabEntrances => labEntrances;

        /// <summary>Blok yerleştirme sayıları (tanılama).</summary>
        public Labs.LabPlanStats LabStats { get; }

        /// <summary>Yerleşmiş hazır oda modülleri (M7 aşama 3).</summary>
        public IReadOnlyList<Modules.ModulePlacement> Modules => modules;

        /// <summary>Hücre bir modülün kutusuysa o modül.</summary>
        public bool TryGetModule(ulong cellId, out Modules.ModulePlacement placement)
        {
            foreach (Modules.ModulePlacement module in modules)
            {
                if (!module.OwnsCell(cellId)) continue;

                placement = module;
                return true;
            }

            placement = null;
            return false;
        }

        public Site(
            SiteCoord coord, ShaftShape shape, Shaft shaft, StructureCell shaftCell, bool hasParent,
            SiteDirection parentDirection, SiteLink[] links, ChamberChain[] chambers, StairwellChain[] stairwells,
            StructureCell[] trunks, StructureCell[] cells, Labs.LabEntrance[] labEntrances = null,
            Labs.LabPlanStats labStats = null, Modules.ModulePlacement[] modules = null)
        {
            this.modules = modules ?? new Modules.ModulePlacement[0];
            this.labEntrances = labEntrances ?? new Labs.LabEntrance[0];
            labBlocks = new Labs.LabBlock[this.labEntrances.Length];
            labByKey = new Dictionary<ulong, Labs.LabBlock>(labBlocks.Length);
            for (int i = 0; i < labBlocks.Length; i++)
            {
                labBlocks[i] = this.labEntrances[i].Block;
                labByKey[labBlocks[i].Key] = labBlocks[i];
            }

            LabStats = labStats ?? new Labs.LabPlanStats();
            this.stairwells = stairwells;
            Coord = coord;
            Shape = shape;
            Shaft = shaft;
            ShaftCell = shaftCell;
            HasParent = hasParent;
            ParentDirection = parentDirection;
            this.links = links;
            this.chambers = chambers;
            this.trunks = trunks;
            this.cells = cells;

            indexById = new Dictionary<ulong, int>(cells.Length);
            var low = new List<int>(cells.Length);
            var tall = new List<int>();
            for (int i = 0; i < cells.Length; i++)
            {
                indexById.Add(cells[i].Id, i);
                Aabb box = cells[i].Bounds;
                double height = box.Max.Y - box.Min.Y;
                if (height > TallCellMeters)
                {
                    tall.Add(i);
                    continue;
                }

                low.Add(i);
                maxLowHeight = Math.Max(maxLowHeight, height);
            }

            // Eşit tabanlarda küçük indeks önce: sıralama tamdır.
            low.Sort((a, b) =>
            {
                int byY = cells[a].Bounds.Min.Y.CompareTo(cells[b].Bounds.Min.Y);
                return byY != 0 ? byY : a.CompareTo(b);
            });
            byBottom = low.ToArray();
            bottoms = new double[byBottom.Length];
            for (int i = 0; i < byBottom.Length; i++) bottoms[i] = cells[byBottom[i]].Bounds.Min.Y;
            tallCells = tall.ToArray();
        }

        /// <summary>Kimliği verilen hücre bu sitede mi?</summary>
        public bool TryGetCell(ulong id, out StructureCell cell)
        {
            if (indexById.TryGetValue(id, out int index))
            {
                cell = cells[index];
                return true;
            }

            if (labByKey.TryGetValue(id & ~0xFFFFUL, out Labs.LabBlock block)) return block.TryGetCell(id, out cell);

            cell = null;
            return false;
        }

        /// <summary>
        /// Bölgeye değen hücreleri Cells sırasıyla output'un sonuna ekler. Hücre sayısına değil yalnızca bölgenin
        /// yüksekliğindeki hücrelere bakar. scratch geçici tampondur (bellek ayırmamak için).
        /// </summary>
        public void AddTouching(Aabb region, List<StructureCell> output, List<int> scratch)
        {
            scratch.Clear();
            for (int i = 0; i < tallCells.Length; i++)
            {
                if (cells[tallCells[i]].Bounds.TouchesRegion(region)) scratch.Add(tallCells[i]);
            }

            // Tabanı (bölgenin dibi - en yüksek alçak hücre) altında kalanlar bölgeye yetişemez.
            double from = region.Min.Y - maxLowHeight - 1e-9;
            int lo = 0, hi = bottoms.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (bottoms[mid] < from) lo = mid + 1;
                else hi = mid;
            }

            for (int i = lo; i < bottoms.Length && bottoms[i] < region.Max.Y; i++)
            {
                if (cells[byBottom[i]].Bounds.TouchesRegion(region)) scratch.Add(byBottom[i]);
            }

            // Cells sırası: eklemeli sıralama (liste kısadır, bellek ayırmaz).
            for (int i = 1; i < scratch.Count; i++)
            {
                int value = scratch[i];
                int j = i - 1;
                while (j >= 0 && scratch[j] > value)
                {
                    scratch[j + 1] = scratch[j];
                    j--;
                }

                scratch[j + 1] = value;
            }

            for (int i = 0; i < scratch.Count; i++) output.Add(cells[scratch[i]]);

            // Lab katları: blok sırası, kat sırası (tembel üretilir).
            for (int i = 0; i < labBlocks.Length; i++) labBlocks[i].AddTouching(region, output);
        }

        /// <summary>Hücre bu sitenin bir lab bloğundaysa o blok.</summary>
        public bool TryGetLabBlock(ulong id, out Labs.LabBlock block) => labByKey.TryGetValue(id & ~0xFFFFUL, out block);

        public override string ToString() => $"{Coord} tier {Tier} {Shape.Form} {Shape.Size} {Shape.DescribeSize()} {Shape.DepthMeters:F0} m";
    }
}
