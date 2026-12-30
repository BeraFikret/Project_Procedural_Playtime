using System;
using System.Collections.Generic;
using System.IO;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyümüş dünyanın sıralı kaydı (M8): her satır bir soketin kalıcı kararıdır. Hücreler, bağlantılar ve uzay
    /// indeksi satırlardan kurulur; aynı satırlar aynı dünyayı verir (metne yazılıp okunabilir). Oyuncu uzaklaşınca
    /// GameObject'ler bırakılır, kayıt kalır. Thread-safe değildir (ana iş parçacığı).
    /// </summary>
    public sealed class WorldLedger
    {
        // Uzay indeksinin hücresi (metre, XZ).
        private const double GridMeters = 16.0;

        private readonly GrowthCatalog catalog;
        private readonly List<LedgerEntry> entries = new List<LedgerEntry>();
        private readonly Dictionary<ulong, LedgerEntry> bySocket = new Dictionary<ulong, LedgerEntry>();
        private readonly List<GrowthPiece> pieces = new List<GrowthPiece>();
        private readonly Dictionary<ulong, GrowthPiece> pieceByCell = new Dictionary<ulong, GrowthPiece>();
        private readonly Dictionary<ulong, ulong> skeletonLinks = new Dictionary<ulong, ulong>();

        // Parçaların çıkış soketleri (kimlik = kapı kimliği) ve hâlâ boş olanlar.
        private readonly Dictionary<ulong, GrowthSocket> exits = new Dictionary<ulong, GrowthSocket>();
        private readonly HashSet<ulong> openExits = new HashSet<ulong>();

        private readonly Dictionary<long, List<int>> pieceGrid = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<ulong>> exitGrid = new Dictionary<long, List<ulong>>();

        // Sorgu için yeniden kullanılan listeler.
        private readonly List<int> found = new List<int>();
        private int[] stamps = new int[64];
        private int stamp;

        public WorldLedger(GrowthCatalog catalog, FacilityCatalog facility = null)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Facility = new FacilityState(facility);
        }

        /// <summary>Tesis durumu (sektörler, kapı rolleri, parseller); satırların notlarından kurulur.</summary>
        public FacilityState Facility { get; }

        public GrowthCatalog Catalog => catalog;

        public IReadOnlyList<LedgerEntry> Entries => entries;

        public IReadOnlyList<GrowthPiece> Pieces => pieces;

        public int Count => entries.Count;

        /// <summary>Her değişiklikte artar (akış yeniden sorgular).</summary>
        public int Version { get; private set; }

        public bool TryGetEntry(ulong socketId, out LedgerEntry entry) => bySocket.TryGetValue(socketId, out entry);

        public bool TryGetPiece(ulong cellId, out GrowthPiece piece) => pieceByCell.TryGetValue(cellId, out piece);

        /// <summary>
        /// Akış açar: hücreleri ağır kurulan parça (taşıyıcı ayak) arka planda hazırlanırken yokmuş gibi atlanır (kapısı
        /// bekler; ana iş parçacığı kurmaz). Testler ve harita kapalı kullanır (senkron).
        /// </summary>
        public bool DeferUnreadyCells { get; set; }

        // Atlanan (arka planda hazırlanan) parçaların sırası; hazır olunca akış yenilenir.
        private readonly List<int> deferred = new List<int>();

        /// <summary>
        /// Atlanan parçalardan biri hazır oldu mu? Olduysa listeden çıkar ve true döner (akış bu karede yeniler).
        /// Her kare çağrılır; liste boşken bir karşılaştırmadır.
        /// </summary>
        public bool DeferredBecameReady()
        {
            bool any = false;
            for (int i = deferred.Count - 1; i >= 0; i--)
            {
                if (!pieces[deferred[i]].CellsReady) continue;

                deferred.RemoveAt(i);
                any = true;
            }

            return any;
        }

        private bool Defer(GrowthPiece piece)
        {
            if (!DeferUnreadyCells || piece.CellsReady) return false;

            if (!deferred.Contains(piece.Index)) deferred.Add(piece.Index);
            return true;
        }

        public bool TryGetCell(ulong cellId, out StructureCell cell)
        {
            cell = null;
            if (!pieceByCell.TryGetValue(cellId, out GrowthPiece piece)) return false;
            if (Defer(piece)) return false;

            foreach (StructureCell c in piece.Cells)
            {
                if (c.Id != cellId) continue;
                cell = c;
                return true;
            }

            return false;
        }

        /// <summary>İskelet kapısının arkasındaki büyümüş hücre (kapının kimliğiyle).</summary>
        public bool TryGetSkeletonLink(ulong socketId, out ulong cellId) => skeletonLinks.TryGetValue(socketId, out cellId);

        /// <summary>Parçanın çıkış soketi (kimlik = DoorId.Create(hücre, numara)).</summary>
        public bool TryGetExit(ulong socketId, out GrowthSocket socket) => exits.TryGetValue(socketId, out socket);

        /// <summary>Kararın açılan taraftan (fromCell) bakınca arkasındaki hücre; kilitliyse 0.</summary>
        public ulong CellBehind(LedgerEntry entry, ulong fromCell)
        {
            switch (entry.Outcome)
            {
                case GrowthOutcome.Connected: return entry.SocketCell == fromCell ? entry.OtherCell : entry.SocketCell;
                case GrowthOutcome.Grown:
                    if (entry.SocketCell != fromCell) return entry.SocketCell;
                    catalog.TryGet(entry.TemplateId, out IGrowthTemplate template);
                    return GrowthPiece.CellIdOf(entry.SocketId, GrowthPiece.ShapeOf(entry, template).CellOf(entry.EntrySocket));
                default: return 0;
            }
        }

        /// <summary>Kararın kapısının kimliği (sahibin portalı).</summary>
        public static ulong DoorOf(LedgerEntry entry) =>
            entry.Outcome == GrowthOutcome.Connected && !entry.SocketOwnsDoor ? entry.OtherSocketId : entry.SocketId;

        /// <summary>Kutu bir parçanın kutusuyla (paydan fazla) kesişiyor mu?</summary>
        public bool Overlaps(in Aabb box, double tolerance)
        {
            CollectPieces(box, found);
            foreach (int index in found)
            {
                foreach (Aabb other in pieces[index].Boxes)
                {
                    if (Intersect(box, other, tolerance)) return true;
                }
            }

            return false;
        }

        /// <summary>Kural (a): soketle tam karşı karşıya duran boş çıkış.</summary>
        public bool FindFacingExit(in GrowthSocket socket, out GrowthSocket match)
        {
            double t = GrowthSocket.Tolerance;
            long x0 = Cell(socket.X - t), x1 = Cell(socket.X + t), z0 = Cell(socket.Z - t), z1 = Cell(socket.Z + t);
            for (long gx = x0; gx <= x1; gx++)
            {
                for (long gz = z0; gz <= z1; gz++)
                {
                    if (!exitGrid.TryGetValue(Key(gx, gz), out List<ulong> ids)) continue;

                    foreach (ulong id in ids)
                    {
                        if (id == socket.Id || !openExits.Contains(id)) continue;

                        GrowthSocket other = exits[id];
                        if (!socket.Faces(other)) continue;

                        match = other;
                        return true;
                    }
                }
            }

            match = default;
            return false;
        }

        /// <summary>Bölgeye değen büyümüş hücreleri listeye ekler (kayıt sırasıyla).</summary>
        public void Query(in Aabb bounds, List<StructureCell> output)
        {
            CollectPieces(bounds, found);
            found.Sort();
            foreach (int index in found)
            {
                if (Defer(pieces[index])) continue;

                foreach (StructureCell cell in pieces[index].Cells)
                {
                    if (cell.Bounds.TouchesRegion(bounds)) output.Add(cell);
                }
            }
        }

        /// <summary>Bölgeye değen parçaların sıraları (sırasız; hücreleri kurdurmaz).</summary>
        public void QueryPieces(in Aabb bounds, List<int> output) => CollectPieces(bounds, output);

        /// <summary>Satırı uygular (karar motoru da, diskten okuma da yalnızca bunu kullanır).</summary>
        public void Apply(LedgerEntry entry) => Apply(entry, null);

        /// <summary>
        /// Satırı uygular; prepared bu satır için önceden kurulmuş parçadır (karar motoru kurulabildiğini kayda
        /// yazmadan önce denetler, parça iki kez kurulmaz). Null ise parça burada kurulur.
        /// </summary>
        public void Apply(LedgerEntry entry, GrowthPiece prepared)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (entry.Sequence != entries.Count) throw new ArgumentException($"Satır sırası {entry.Sequence}, beklenen {entries.Count}.", nameof(entry));
            if (bySocket.ContainsKey(entry.SocketId)) throw new ArgumentException($"Soket zaten kararlı: {entry.SocketId:X}", nameof(entry));

            switch (entry.Outcome)
            {
                case GrowthOutcome.Grown:
                    ApplyGrown(entry, prepared);
                    break;
                case GrowthOutcome.Connected:
                    ApplyConnected(entry);
                    break;
                default:
                    openExits.Remove(entry.SocketId);
                    break;
            }

            Facility.Apply(entry, entry.Outcome == GrowthOutcome.Grown ? pieces[pieces.Count - 1] : null);

            bySocket[entry.SocketId] = entry;
            entries.Add(entry);
            Version++;
        }

        private void ApplyGrown(LedgerEntry entry, GrowthPiece prepared)
        {
            if (!catalog.TryGet(entry.TemplateId, out IGrowthTemplate template))
            {
                throw new InvalidOperationException($"Kayıttaki şablon katalogda yok: {entry.TemplateId}");
            }

            // Parça önce kurulur; kurulamazsa kayıt hiç değişmeden hata çıkar.
            GrowthPiece piece = prepared != null && prepared.Entry == entry && prepared.Index == pieces.Count
                ? prepared
                : new GrowthPiece(pieces.Count, entry, template);
            GrowthSocket entrySocket = piece.Sockets[entry.EntrySocket];
            var link = new PortalLink(entry.SocketCell, entry.SocketSlot, entrySocket.CellId, entrySocket.Slot);
            LinkSide(entry.SocketId, entry.SocketCell, entrySocket.CellId, link);

            // Yol: kapının sahibi parçaysa o, değilse iskelet (bağlam yalnızca yoldan türer).
            pieceByCell.TryGetValue(entry.SocketCell, out GrowthPiece parent);
            piece.SetParent(parent);
            pieces.Add(piece);
            foreach (ulong id in piece.CellIds) pieceByCell.Add(id, piece);
            AddToGrid(piece);
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i == entry.EntrySocket) continue;

                GrowthSocket exit = piece.Sockets[i];
                exits.Add(exit.Id, exit);
                openExits.Add(exit.Id);
                Add(exitGrid, Key(Cell(exit.X), Cell(exit.Z)), exit.Id);
            }
        }

        private void ApplyConnected(LedgerEntry entry)
        {
            if (bySocket.ContainsKey(entry.OtherSocketId)) throw new ArgumentException($"Öbür soket zaten kararlı: {entry.OtherSocketId:X}");

            PortalLink link = entry.SocketOwnsDoor
                ? new PortalLink(entry.SocketCell, entry.SocketSlot, entry.OtherCell, entry.OtherSlot)
                : new PortalLink(entry.OtherCell, entry.OtherSlot, entry.SocketCell, entry.SocketSlot);
            LinkSide(entry.SocketId, entry.SocketCell, entry.OtherCell, link);
            LinkSide(entry.OtherSocketId, entry.OtherCell, entry.SocketCell, link);
            bySocket[entry.OtherSocketId] = entry;
        }

        // Bir ucun bağlantısı: parçaysa hücreleri bağlantıyla yeniden kurulur, iskeletse kayıtta tutulur.
        private void LinkSide(ulong socketId, ulong cellId, ulong otherCell, in PortalLink link)
        {
            openExits.Remove(socketId);
            if (pieceByCell.TryGetValue(cellId, out GrowthPiece piece)) piece.AddLink(link);
            else skeletonLinks[socketId] = otherCell;
        }

        /// <summary>Kaydı metne yazar (satır başına bir karar).</summary>
        public void Write(TextWriter writer)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));

            foreach (LedgerEntry entry in entries) writer.WriteLine(entry.ToLine());
        }

        /// <summary>Metinden okuyup satırları sırayla uygular.</summary>
        public static WorldLedger Read(TextReader reader, GrowthCatalog catalog, FacilityCatalog facility = null)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));

            var ledger = new WorldLedger(catalog, facility);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length > 0) ledger.Apply(LedgerEntry.Parse(line));
            }

            return ledger;
        }

        private void AddToGrid(GrowthPiece piece)
        {
            Aabb b = piece.Bounds;
            for (long gx = Cell(b.Min.X); gx <= Cell(b.Max.X); gx++)
            {
                for (long gz = Cell(b.Min.Z); gz <= Cell(b.Max.Z); gz++) Add(pieceGrid, Key(gx, gz), piece.Index);
            }
        }

        private void CollectPieces(in Aabb box, List<int> output)
        {
            output.Clear();
            if (stamps.Length < pieces.Count) Array.Resize(ref stamps, Math.Max(pieces.Count, stamps.Length * 2));
            stamp++;
            long x1 = Cell(box.Max.X), z1 = Cell(box.Max.Z);
            for (long gx = Cell(box.Min.X); gx <= x1; gx++)
            {
                for (long gz = Cell(box.Min.Z); gz <= z1; gz++)
                {
                    if (!pieceGrid.TryGetValue(Key(gx, gz), out List<int> list)) continue;

                    foreach (int index in list)
                    {
                        if (stamps[index] == stamp) continue;
                        stamps[index] = stamp;
                        if (pieces[index].Bounds.TouchesRegion(box)) output.Add(index);
                    }
                }
            }
        }

        /// <summary>İki kutu her eksende paydan fazla iç içe mi?</summary>
        public static bool Intersect(in Aabb a, in Aabb b, double tolerance) =>
            a.Min.X < b.Max.X - tolerance && b.Min.X < a.Max.X - tolerance &&
            a.Min.Y < b.Max.Y - tolerance && b.Min.Y < a.Max.Y - tolerance &&
            a.Min.Z < b.Max.Z - tolerance && b.Min.Z < a.Max.Z - tolerance;

        private static long Cell(double meters) => (long)Math.Floor(meters / GridMeters);

        private static long Key(long gx, long gz) => (gx << 32) ^ (gz & 0xFFFFFFFFL);

        private static void Add<T>(Dictionary<long, List<T>> grid, long key, T value)
        {
            if (!grid.TryGetValue(key, out List<T> list))
            {
                list = new List<T>(4);
                grid.Add(key, list);
            }

            list.Add(value);
        }
    }
}
