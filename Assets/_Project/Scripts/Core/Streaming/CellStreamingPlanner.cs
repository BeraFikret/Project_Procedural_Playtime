using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Streaming
{
    /// <summary>
    /// ChunkStreamingPlanner3D'nin hücreli hali. Bir parça, chunk'ı yarıçap içindeyse VE hücresi görünür
    /// ya da hazırlanan kümedeyse kurulur. Kümeden çıkan hücre hemen Hidden olur ama geometrisi
    /// bekleme süresi dolana kadar durur; böylece kapıyı açıp kapamak yeniden kurulum yaptırmaz.
    /// </summary>
    public sealed class CellStreamingPlanner
    {
        public const double DefaultGraceSeconds = 3.0;

        private readonly WorldSettings settings;
        private readonly Dictionary<ulong, CellTier> tiers = new Dictionary<ulong, CellTier>();
        private readonly Dictionary<ulong, double> hiddenSince = new Dictionary<ulong, double>();
        private readonly List<ulong> expired = new List<ulong>();
        private readonly PartComparer order;

        public ChunkStreamingPlanner3D Range { get; }
        public double GraceSeconds { get; }

        /// <summary>Bekleme süresi en erken dolacak hücrenin zamanı; yoksa sonsuz. O an yeniden Plan gerekir.</summary>
        public double NextExpiry { get; private set; } = double.PositiveInfinity;

        public CellStreamingPlanner(
            WorldSettings settings, ChunkStreamingPlanner3D range, double graceSeconds = DefaultGraceSeconds)
        {
            if (!(graceSeconds >= 0.0))
            {
                throw new ArgumentOutOfRangeException(nameof(graceSeconds), graceSeconds, "Negatif olamaz.");
            }

            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Range = range ?? throw new ArgumentNullException(nameof(range));
            GraceSeconds = graceSeconds;
            order = new PartComparer(tiers);
        }

        /// <summary>Son plana göre hücrenin kademesi.</summary>
        public CellTier GetTier(ulong cellId) => tiers.TryGetValue(cellId, out CellTier tier) ? tier : CellTier.Hidden;

        /// <summary>
        /// Listeleri temizleyip doldurur. Zaten kurulu bir parça asla yeniden yüklenmez; kademesi değiştiyse
        /// GetTier yeni değeri verir. toLoad: önce Rendered, sonra Prepared; kendi içinde yakından uzağa.
        /// toUnload uzaktan yakınadır.
        /// </summary>
        /// <param name="now">Saniye; hiç geri gitmeyen herhangi bir saat.</param>
        public void Plan(
            Chunk3Coord center, List<StructureCell> rendered, List<StructureCell> prepared, double now,
            HashSet<CellPart> isLoaded, List<CellPart> toLoad, List<CellPart> toUnload)
        {
            if (rendered == null) throw new ArgumentNullException(nameof(rendered));
            if (prepared == null) throw new ArgumentNullException(nameof(prepared));
            if (isLoaded == null) throw new ArgumentNullException(nameof(isLoaded));
            if (toLoad == null) throw new ArgumentNullException(nameof(toLoad));
            if (toUnload == null) throw new ArgumentNullException(nameof(toUnload));

            UpdateTiers(rendered, prepared, now);

            toLoad.Clear();
            toUnload.Clear();
            AddMissingParts(center, rendered, isLoaded, toLoad);
            AddMissingParts(center, prepared, isLoaded, toLoad);
            foreach (CellPart part in isLoaded)
            {
                bool isKept = tiers.ContainsKey(part.CellId) || hiddenSince.ContainsKey(part.CellId);
                if (!isKept || !Range.IsInKeepRange(center, part.Chunk)) toUnload.Add(part);
            }

            // HashSet'in gezilme sırası garanti değildir; sıralama sonucu deterministik yapar.
            order.Center = center;
            order.IsLoading = true;
            toLoad.Sort(order);
            order.IsLoading = false;
            toUnload.Sort(order);
        }

        private void UpdateTiers(List<StructureCell> rendered, List<StructureCell> prepared, double now)
        {
            // Önceki planda kümede olan herkes "şimdi gizlendi" sayılır; hâlâ kümede olanlar aşağıda geri alınır.
            foreach (KeyValuePair<ulong, CellTier> pair in tiers) hiddenSince[pair.Key] = now;
            tiers.Clear();
            for (int i = 0; i < prepared.Count; i++) SetTier(prepared[i].Id, CellTier.Prepared);
            for (int i = 0; i < rendered.Count; i++) SetTier(rendered[i].Id, CellTier.Rendered);

            expired.Clear();
            NextExpiry = double.PositiveInfinity;
            foreach (KeyValuePair<ulong, double> pair in hiddenSince)
            {
                double expiry = pair.Value + GraceSeconds;
                if (now >= expiry) expired.Add(pair.Key);
                else NextExpiry = Math.Min(NextExpiry, expiry);
            }

            for (int i = 0; i < expired.Count; i++) hiddenSince.Remove(expired[i]);
        }

        private void SetTier(ulong cellId, CellTier tier)
        {
            tiers[cellId] = tier;
            hiddenSince.Remove(cellId);
        }

        private void AddMissingParts(
            Chunk3Coord center, List<StructureCell> cells, HashSet<CellPart> isLoaded, List<CellPart> toLoad)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                StructureCell cell = cells[i];

                // Hücrenin kutusuyla yükleme yarıçapının kesiştiği chunk aralığı.
                Chunk3Coord min = Chunk3Math.FromWorld(settings, cell.Bounds.Min.X, cell.Bounds.Min.Y, cell.Bounds.Min.Z);
                Chunk3Coord max = Chunk3Math.FromWorld(settings, cell.Bounds.Max.X, cell.Bounds.Max.Y, cell.Bounds.Max.Z);
                int maxY = Math.Min(max.Y, center.Y + Range.VerticalRadius);
                int maxZ = Math.Min(max.Z, center.Z + Range.LoadRadius);
                int maxX = Math.Min(max.X, center.X + Range.LoadRadius);
                for (int y = Math.Max(min.Y, center.Y - Range.VerticalRadius); y <= maxY; y++)
                {
                    for (int z = Math.Max(min.Z, center.Z - Range.LoadRadius); z <= maxZ; z++)
                    {
                        for (int x = Math.Max(min.X, center.X - Range.LoadRadius); x <= maxX; x++)
                        {
                            var part = new CellPart(new Chunk3Coord(x, y, z), cell.Id);
                            if (!isLoaded.Contains(part)) toLoad.Add(part);
                        }
                    }
                }
            }
        }

        private sealed class PartComparer : IComparer<CellPart>
        {
            private readonly Dictionary<ulong, CellTier> tiers;

            public Chunk3Coord Center { get; set; }
            public bool IsLoading { get; set; }

            public PartComparer(Dictionary<ulong, CellTier> tiers)
            {
                this.tiers = tiers;
            }

            public int Compare(CellPart a, CellPart b)
            {
                if (IsLoading)
                {
                    int byTier = ((int)tiers[b.CellId]).CompareTo((int)tiers[a.CellId]);
                    if (byTier != 0) return byTier;
                }

                int byChunk = ChunkStreamingPlanner3D.CompareNearestFirst(Center, a.Chunk, b.Chunk);
                if (byChunk != 0) return IsLoading ? byChunk : -byChunk;
                return a.CellId.CompareTo(b.CellId);
            }
        }
    }
}
