using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir site: ortasında bir şaft, ona bağlı oda kolları ve sahibi olduğu (doğu, kuzey) trunk koridorları.
    /// Kök sitede spawn kompleksi de vardır. Saf fonksiyonun sonucudur, değişmez.
    /// </summary>
    public sealed class Site
    {
        private readonly StructureCell[] cells;
        private readonly SiteLink[] links;
        private readonly ChamberChain[] chambers;
        private readonly StructureCell[] trunks;

        public SiteCoord Coord { get; }
        public int Tier => Coord.Tier;
        public ShaftShape Shape { get; }
        public Shaft Shaft { get; }
        public StructureCell ShaftCell { get; }

        public bool HasParent { get; }

        /// <summary>Ebeveyn siteye giden yön (kökte anlamsız).</summary>
        public SiteDirection ParentDirection { get; }

        /// <summary>Komşulara giden trunk'lar (doğu, kuzey, batı, güney sırasıyla, olanlar).</summary>
        public IReadOnlyList<SiteLink> Links => links;

        public IReadOnlyList<ChamberChain> Chambers => chambers;

        /// <summary>Bu sitenin sahibi olduğu trunk hücreleri.</summary>
        public IReadOnlyList<StructureCell> Trunks => trunks;

        /// <summary>Bütün hücreler, sorgu sırasıyla: sabit kök hücreleri, şaft, trunk'lar, oda kolları.</summary>
        public IReadOnlyList<StructureCell> Cells => cells;

        public Site(
            SiteCoord coord, ShaftShape shape, Shaft shaft, StructureCell shaftCell, bool hasParent,
            SiteDirection parentDirection, SiteLink[] links, ChamberChain[] chambers, StructureCell[] trunks,
            StructureCell[] cells)
        {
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
        }

        /// <summary>Kimliği verilen hücre bu sitede mi?</summary>
        public bool TryGetCell(ulong id, out StructureCell cell)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Id != id) continue;

                cell = cells[i];
                return true;
            }

            cell = null;
            return false;
        }

        public override string ToString() => $"{Coord} tier {Tier} {Shape.Variant} {Shape.DepthMeters:F0} m";
    }
}
