using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kapı açılınca üretim (M8). Çözülmemiş kapının arkasında hiçbir şey yoktur; karar yalnızca oyuncu açmaya
    /// çalışınca, aynı karede ve şu sırayla verilir:
    /// (a) arkasında konumu, yönü, türü ve ölçüsü TAM tutan boş bir soket varsa ona bağlanır;
    /// (b) yoksa tür hash(seed, soket) ve kural ağırlıklarıyla, sürüm hash(seed, soket, açılış sırası) ile seçilir;
    /// (c) seçilen sığmazsa aynı hash sırasıyla sonraki türler, sonra en küçük parçalar denenir;
    /// (d) hiçbiri sığmazsa kapı kilitlenir ve nedeni yazılır. Kilit yalnızca burada doğar.
    /// Çarpışma: kayıttaki parçalar ve iskelet (üretilmemiş siteler dahil, seed'den). Kararlar kalıcıdır.
    /// <para>
    /// Kurallara sorulan bağlam (GrowthQuery) yalnızca kapının konumundan ve kapıya giden yoldan türer. Tesis
    /// yerleşiminde (WorldDefinition.Facility) karar FacilityPlanner'dadır: kapının rolü ne büyüyeceğini söyler; alan,
    /// sektör, kat ve rol bağlama eklenir. Modülün site/sektör sınırı (maxPerSite) bir sığma denetimidir.
    /// </para>
    /// </summary>
    public sealed class GrowthEngine : IDoorLocks
    {
        /// <summary>Çarpışma payı (metre): ayrı çerçevelerden gelen double'lar için.</summary>
        public const double Tolerance = 1e-3;

        private readonly SiteStructureSource source;
        private readonly IGrowthRules rules;
        private readonly ISkeletonSpace skeleton;
        private readonly FacilityPlanner planner;
        private readonly List<GrowthWeight> weights = new List<GrowthWeight>();
        private readonly List<string> order = new List<string>();
        private readonly List<StructureCell> nearby = new List<StructureCell>();
        private readonly Stopwatch watch = new Stopwatch();
        private readonly HashSet<string> reportedFailures = new HashSet<string>();
        private readonly List<IGrowthTemplate> path = new List<IGrowthTemplate>();
        private readonly Dictionary<(long Site, string Template), int> siteModules = new Dictionary<(long, string), int>();
        private readonly List<LoreRule> lastApplied = new List<LoreRule>();
        private readonly List<LoreRule> lastRelaxed = new List<LoreRule>();
        private int countedPieces;
        private GrowthPiece prepared;

        /// <summary>Bağlamdaki yolun en çok uzunluğu (parça).</summary>
        public const int MaxPathLength = 8;

        public LoreCatalog Lore { get; }

        /// <summary>Tesis yerleşiminin planlayıcısı; eski iskelet dünyasında null.</summary>
        public FacilityPlanner Facility => planner;

        /// <summary>Tesis yerleşimi mi?</summary>
        public bool IsFacility => planner != null;

        /// <summary>Son kararın bağlamı, aşaması, şartı tutan kuralları ve gevşetilen yasakları (HUD, testler).</summary>
        public GrowthQuery LastQuery { get; private set; }
        public GrowthStage LastStage { get; private set; }
        public IReadOnlyList<LoreRule> LastAppliedRules => lastApplied;
        public IReadOnlyList<LoreRule> LastRelaxedRules => lastRelaxed;

        /// <summary>Son kararda kural (b) sırasının ilk türü (önce denenen); sıra boşsa null.</summary>
        public string LastFirstChoice { get; private set; }

        /// <summary>Son kararda site sınırı (maxPerSite) yüzünden atlanan modül sayısı.</summary>
        public int LastSiteLimitSkips { get; private set; }

        public int WorldSeed { get; }
        public GrowthCatalog Catalog { get; }
        public WorldLedger Ledger { get; }

        /// <summary>Son kararın süresi (ms) ve metni (HUD).</summary>
        public double LastDecisionMilliseconds { get; private set; }

        /// <summary>Son kararın kayda yazılma (parça hücrelerinin kurulması) payı (ms).</summary>
        public double LastApplyMilliseconds { get; private set; }

        /// <summary>Son kararda bağlamın (bölge, yol) ve lore kurallarının payı (ms; ölçüm).</summary>
        public double LastContextMilliseconds { get; private set; }
        public string LastDecision { get; private set; } = "henüz kapı açılmadı";

        /// <summary>Kurulurken hata veren şablon denemeleri (her biri reddedildi, sıradaki şablon denendi).</summary>
        public int TemplateFailures { get; private set; }

        /// <summary>
        /// Şablon kurulamayınca hata metni; her şablon sürümü için bir kez çağrılır (World bunu Unity günlüğüne
        /// bağlar; Core Unity'yi bilmez).
        /// </summary>
        public Action<string> ReportError { get; set; }

        public GrowthEngine(int worldSeed, SiteStructureSource source, GrowthCatalog catalog = null, IGrowthRules rules = null,
            WorldLedger ledger = null, LoreCatalog lore = null, FacilityCatalog facility = null)
        {
            WorldSeed = worldSeed;
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            Catalog = catalog ?? GrowthCatalog.Default;
            Lore = lore ?? LoreCatalog.Default;
            this.rules = rules ?? new LoreGrowthRules(GrowthRuleTable.CreateDefault(Catalog), Catalog, Lore);
            bool isFacility = source.Definition.IsFacility;
            Ledger = ledger ?? new WorldLedger(Catalog, isFacility ? facility ?? FacilityCatalog.Default : null);
            if (isFacility)
            {
                skeleton = new FacilitySkeleton(source.Settings);
                planner = new FacilityPlanner(this, Ledger.Facility.Catalog, this.rules as LoreGrowthRules);
                Bootstrap();
            }
            else
            {
                skeleton = new SkeletonVolumes(worldSeed, source.Settings);
            }
        }

        /// <summary>Kapı çözülmemiş mi: kapı, sabit bağlantısı yok ve kayıtta kararı yok?</summary>
        public bool IsUnresolved(in CellPortal portal) =>
            portal.Kind == EdgeState.Door && !portal.HasLink && !portal.Socket.IsLocked && !Ledger.TryGetEntry(portal.DoorId, out _);

        /// <summary>
        /// Arkası büyüyebilir mi? Aşama 1'de yalnızca duvardaki kapı ("door"); vent ve zemin/tavan kapağı aşama 2'de.
        /// </summary>
        public static bool CanGrow(in CellPortal portal) =>
            portal.Socket.Type == SocketTypeCatalog.Door && portal.Socket.Facing != SocketFacing.Up &&
            portal.Socket.Facing != SocketFacing.Down;

        /// <summary>Kapı kilitli mi (sabit kilit ya da denenmiş ve sığmamış)?</summary>
        public bool IsLocked(in CellPortal portal, out string reason)
        {
            if (portal.Socket.IsLocked)
            {
                reason = portal.Socket.LockReason;
                return true;
            }

            if (!portal.HasLink && Ledger.TryGetEntry(portal.DoorId, out LedgerEntry entry) && entry.Outcome == GrowthOutcome.Locked)
            {
                reason = entry.LockReason;
                return true;
            }

            reason = null;
            return false;
        }

        /// <summary>
        /// Kapı açılmaya çalışılıyor: kararı yoksa şimdi verir (kurallar a-d), varsa kayıttakini döndürür. Kapı
        /// değilse ya da sabit bağlıysa null.
        /// </summary>
        public LedgerEntry Open(StructureCell cell, int portalIndex)
        {
            if (cell == null) throw new ArgumentNullException(nameof(cell));

            CellPortal portal = cell.Portals[portalIndex];
            if (portal.Kind != EdgeState.Door || portal.HasLink || portal.Socket.IsLocked) return null;
            if (Ledger.TryGetEntry(portal.DoorId, out LedgerEntry existing)) return existing;
            if (!CanGrow(portal)) return null;

            watch.Restart();
            prepared = null;
            int sequence = Ledger.Count;
            LedgerEntry entry;
            if (!TryGetSocket(cell, portalIndex, out GrowthSocket socket, out string problem))
            {
                LastStage = GrowthStage.Locked;
                LastQuery = default;
                lastApplied.Clear();
                lastRelaxed.Clear();
                entry = LedgerEntry.Locked(sequence, portal.DoorId, cell.Id, portal.Slot, problem);
            }
            else
            {
                entry = Decide(socket, sequence, TagOf(cell));
            }

            double decided = watch.Elapsed.TotalMilliseconds;
            Ledger.Apply(entry, prepared);
            prepared = null;
            watch.Stop();
            LastDecisionMilliseconds = watch.Elapsed.TotalMilliseconds;
            LastApplyMilliseconds = LastDecisionMilliseconds - decided;
            LastDecision = Describe(entry);
            return entry;
        }

        /// <summary>
        /// Isınma (oyun başında bir kez): karar yolunu kayda hiçbir şey yazmadan bir kez dolaşır; ilk kapının açılış
        /// karesi kodun ilk çağrı maliyetini (JIT) ve kök çevresinin iskelet hacimlerini ödemesin.
        /// </summary>
        public void WarmUp()
        {
            if (IsFacility)
            {
                WarmUpFacility();
                return;
            }

            // Kökün üstünde, havada bir soket (şaft sütunu ve trunk'lar dışında): şablonların çoğu sığar.
            var frame = new GrowthFrame(200.0, 300 * StructureUnits.PerMeter, 200.0);
            var socket = new GrowthSocket(0x5EEDUL, 0UL, 0, SocketTypeCatalog.Door, SocketFacing.East, 180, 240, frame, 0, 0, 0);
            Decide(socket, Ledger.Count, "trunk");
            FindSkeletonSocket(socket, out _);

            // Kayda yazma ve okuma yolları atılacak bir kayıtta; gerçek kayıt değişmez.
            var scratch = new WorldLedger(Catalog);
            foreach (IGrowthTemplate template in Catalog.Templates)
            {
                for (int v = 0; v < template.VersionCount; v++)
                {
                    if (!TryPlace(socket, template, v, scratch.Count, out LedgerEntry entry, out _)) continue;

                    scratch.Apply(entry);
                    Describe(entry);
                    scratch.Overlaps(scratch.Pieces[scratch.Count - 1].Bounds, Tolerance);
                    socket = new GrowthSocket(socket.Id + 1, 0UL, 0, socket.Type, socket.Facing, socket.Width, socket.Height,
                        new GrowthFrame(frame.OriginX, frame.OriginY, frame.OriginZ + 64.0 * (scratch.Count + 1)), 0, 0, 0);
                }
            }

            // Kök sitenin ilk çözülmemiş kapısı: iskelet soketinin okunması ve karar (yazılmadan).
            foreach (StructureCell cell in source.GetSite(WorldSeed, SiteCoord.Root).Cells)
            {
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (!IsUnresolved(cell.Portals[p]) || !CanGrow(cell.Portals[p])) continue;
                    if (TryGetSocket(cell, p, out GrowthSocket door, out _)) Decide(door, Ledger.Count, TagOf(cell));
                    lastApplied.Clear();
                    lastRelaxed.Clear();
                    return;
                }
            }
        }

        // Tesis: kaydın kopyası üzerinde, başlangıç sektörünün ilk birkaç kapısının kararı (yazılmaz).
        // Tesis ısınmasında atılacak kayıtta açılan kapı sayısı.
        private const int WarmUpOpenings = 64;

        private void WarmUpFacility()
        {
            var scratch = new WorldLedger(Catalog, Ledger.Facility.Catalog);
            foreach (LedgerEntry e in Ledger.Entries) scratch.Apply(e);

            var probe = new GrowthEngine(WorldSeed, source, Catalog, rules, scratch, Lore, Ledger.Facility.Catalog);
            for (int k = 0; k < 4 && k < scratch.Pieces.Count; k++)
            {
                GrowthPiece piece = scratch.Pieces[k];
                for (int s = 0; s < piece.Sockets.Length; s++)
                {
                    if (s == piece.Entry.EntrySocket || scratch.TryGetEntry(piece.Sockets[s].Id, out _)) continue;

                    probe.prepared = null;
                    probe.Decide(piece.Sockets[s], scratch.Count, piece.Template.Tag);
                    break;
                }
            }

            // Atılacak kayıtta kısa bir gezinti: bağlantı, merdiven, geri bağlanma ve geçit yolları da ilk gerçek kapıdan
            // önce bir kez çalışır.
            new Facility.FacilityExplorer(probe).Open(WarmUpOpenings, false);

            Describe(LedgerEntry.Locked(0, 0, 0, 0, string.Empty));
        }

        // Tesis: kayıt boşsa ilk satır giriş holünün kapısıdır (başlangıç sektörü ve ilk ana koridor hazır gelir).
        private void Bootstrap()
        {
            if (Ledger.Count > 0) return;

            foreach (StructureCell cell in source.GetSite(WorldSeed, SiteCoord.Root).Cells)
            {
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (IsUnresolved(cell.Portals[p]) && CanGrow(cell.Portals[p]))
                    {
                        Open(cell, p);
                        return;
                    }
                }
            }
        }

        /// <summary>Portalın büyüme soketi: parçada kayıttan, iskelette duvarın dış yüzünden (yeni çerçeve).</summary>
        public bool TryGetSocket(StructureCell cell, int portalIndex, out GrowthSocket socket, out string problem)
        {
            CellPortal portal = cell.Portals[portalIndex];
            if (Ledger.TryGetPiece(cell.Id, out _))
            {
                problem = null;
                if (Ledger.TryGetExit(portal.DoorId, out socket)) return true;

                problem = "parçanın soketi kayıtta yok";
                return false;
            }

            return TryGetSkeletonSocket(cell, portalIndex, out socket, out problem);
        }

        private bool TryGetSkeletonSocket(StructureCell cell, int portalIndex, out GrowthSocket socket, out string problem)
        {
            CellPortal portal = cell.Portals[portalIndex];
            PrismRoom room = cell.Rooms[portal.RoomIndex];
            RoomFootprint footprint = cell.GetFootprint(portal.RoomIndex);
            int edge;
            Vec3 middle;
            int sill, width, height;
            string type;
            if (portal.IsExtraOpening())
            {
                RoomOpening opening = room.ExtraOpenings[portal.Socket.OpeningIndex];
                if (opening.IsHorizontal)
                {
                    socket = default;
                    problem = "zemin/tavan kapağı (aşama 2)";
                    return false;
                }

                edge = opening.Edge;
                middle = footprint.OuterMiddle(edge) + footprint.Along(edge) * StructureUnits.ToMeters(opening.Offset);
                sill = room.FloorY + opening.Sill;
                width = opening.Width;
                height = opening.Height;
                type = opening.Type;
            }
            else
            {
                edge = portal.Edge;
                middle = footprint.OuterMiddle(edge);
                room.GetOpeningHeights(edge, out double sillMeters, out double lintel);
                sill = (int)Math.Round(sillMeters * StructureUnits.PerMeter);
                width = (int)Math.Round(PrismRoom.DoorWidthMeters * 100.0);
                height = (int)Math.Round(PrismRoom.DoorHeightMeters * 100.0);
                type = SocketTypeCatalog.Door;
            }

            SocketFacing facing = FacingOf(footprint.Normals[edge]);
            if (facing == SocketFacing.Angled)
            {
                socket = default;
                problem = "eğik duvar";
                return false;
            }

            socket = new GrowthSocket(portal.DoorId, cell.Id, portal.Slot, type, facing, width, height,
                new GrowthFrame(middle.X, sill, middle.Z), 0, 0, 0);
            problem = null;
            return true;
        }

        private LedgerEntry Decide(in GrowthSocket socket, int sequence, string parentTag)
        {
            // (a) Tam karşısında boş soket. Kapının sahibi iskelet tarafıdır; iki parça arasında açılan taraf.
            lastApplied.Clear();
            lastRelaxed.Clear();
            LastSiteLimitSkips = 0;
            LastFirstChoice = null;
            double t0 = watch.Elapsed.TotalMilliseconds;
            LastQuery = QueryOf(socket, parentTag);
            LastContextMilliseconds = watch.Elapsed.TotalMilliseconds - t0;
            if (Ledger.FindFacingExit(socket, out GrowthSocket match))
            {
                LastStage = GrowthStage.Connected;
                return LedgerEntry.Connected(sequence, socket, match, true);
            }

            if (IsFacility)
            {
                // Tesis: kapının rolü ne büyüyeceğini söyler (FacilityPlanner).
                LastStage = GrowthStage.Ordered;
                return planner.Decide(socket, sequence, parentTag);
            }

            if (Ledger.TryGetPiece(socket.CellId, out _) && FindSkeletonSocket(socket, out GrowthSocket door))
            {
                LastStage = GrowthStage.Connected;
                return LedgerEntry.Connected(sequence, socket, door, false);
            }

            // (b) Tür sırası hash(seed, soket) ve kurallarla ("önce dene" başta); sürüm hash(seed, soket, sıra) ile.
            double t1 = watch.Elapsed.TotalMilliseconds;
            CountSiteModules();
            rules.GetWeights(LastQuery, weights);
            if (rules is LoreGrowthRules lore)
            {
                lastApplied.AddRange(lore.Applied);
                lastRelaxed.AddRange(lore.Relaxed);
            }

            WeightedOrder(socket.Id, weights, order);
            LastContextMilliseconds += watch.Elapsed.TotalMilliseconds - t1;
            LastFirstChoice = order.Count > 0 ? order[0] : null;
            string reason = null;
            LastStage = GrowthStage.Ordered;
            foreach (string id in order)
            {
                if (TryTemplate(socket, id, sequence, out LedgerEntry grown, ref reason)) return grown;
            }

            // (c) En küçük parçalar.
            LastStage = GrowthStage.Fallback;
            foreach (string id in Catalog.Fallbacks)
            {
                if (TryTemplate(socket, id, sequence, out LedgerEntry grown, ref reason)) return grown;
            }

            // (d) Kilit: en küçük parça da sığmadı.
            LastStage = GrowthStage.Locked;
            return LedgerEntry.Locked(sequence, socket.Id, socket.CellId, socket.Slot, reason ?? "uygun parça yok");
        }

        private bool TryTemplate(in GrowthSocket socket, string id, int sequence, out LedgerEntry entry, ref string reason)
        {
            entry = null;
            if (!Catalog.TryGet(id, out IGrowthTemplate template)) return false;

            // Modülün site sınırı: sığma gibi (sıradaki tür denenir).
            ModuleDefinition module = LoreGrowthRules.ModuleOf(template);
            if (module != null && siteModules.TryGetValue((SiteKey(socket.Frame.OriginX, socket.Frame.OriginZ), template.Id), out int placed) &&
                placed >= module.MaxPerSite)
            {
                LastSiteLimitSkips++;
                reason = $"{template.Name}: site sınırı ({module.MaxPerSite})";
                return false;
            }

            int count = template.VersionCount;
            int first = (int)(Draw(socket.Id, HashChannel.GrowthVersion, sequence) % (ulong)count);
            for (int k = 0; k < count; k++)
            {
                int version = (first + k) % count;
                if (TryPlace(socket, template, version, sequence, out entry, out string why)) return true;
                if (why != null) reason = $"{template.Name}: {why}";
            }

            return false;
        }

        /// <summary>Şablonun sürümü sokete sığıyor mu? Sığarsa kaydın satırı.</summary>
        public bool TryPlace(in GrowthSocket socket, IGrowthTemplate template, int version, int sequence, out LedgerEntry entry,
            out string reason)
        {
            entry = null;
            GrowthShape shape = template.GetVersion(version);
            int e = EntryOf(shape, socket);
            if (e < 0)
            {
                reason = null; // Bu türe uygun girişi yok; neden sayılmaz.
                return false;
            }

            Socket q = shape.Sockets[e];
            SocketFacing want = Socket.Opposite(socket.Facing);
            int turns = 0;
            while (Socket.Rotate(q.Facing, turns) != want) turns++;

            SocketPiece.Rotate(q.X, q.Z, turns, out int qx, out int qz);
            int dx = socket.LocalX - qx, dy = socket.LocalY - q.Y, dz = socket.LocalZ - qz;
            if (!Fits(shape, socket.Frame, turns, dx, dy, dz, out reason)) return false;

            entry = LedgerEntry.Grown(sequence, socket, template.Id, version, turns, dx, dy, dz, e);

            // Kayda yazmadan önce parça kurulur: kurulamayan şablon reddedilir, kayıt değişmez, sıradaki denenir.
            try
            {
                prepared = new GrowthPiece(Ledger.Pieces.Count, entry, template);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                TemplateFailures++;
                string key = $"{template.Id}#{version}";
                if (reportedFailures.Add(key))
                {
                    ReportError?.Invoke($"Büyüme şablonu kurulamadı, atlandı ({key}): {exception.Message}");
                }

                entry = null;
                prepared = null;
                reason = $"kurulamadı ({exception.GetType().Name})";
                return false;
            }

            return true;
        }

        /// <summary>Biçimin kutuları kayda ve iskelete çarpmıyor mu?</summary>
        public bool Fits(GrowthShape shape, in GrowthFrame frame, int turns, int dx, int dy, int dz, out string reason)
        {
            foreach (GridBox local in shape.Boxes)
            {
                Aabb box = GrowthPiece.WorldBox(frame, local.Placed(turns, dx, dy, dz));
                if (Ledger.Overlaps(box, Tolerance))
                {
                    reason = "başka bir parça";
                    return false;
                }

                if (skeleton.Overlaps(box, Tolerance, out reason)) return false;
            }

            reason = null;
            return true;
        }

        public ISkeletonSpace Skeleton => skeleton;

        // ---------- Tesis planlayıcısının kullandıkları ----------

        /// <summary>Kök çerçevedeki kutu (1/16 m) kayda ve iskelete çarpmıyor mu?</summary>
        internal bool FitsWorld(in GrowthFrame frame, in GridBox local, out string reason)
        {
            Aabb box = GrowthPiece.WorldBox(frame, local);
            if (Ledger.Overlaps(box, Tolerance))
            {
                reason = "başka bir parça";
                return false;
            }

            return !skeleton.Overlaps(box, Tolerance, out reason);
        }

        /// <summary>Satırın parçasını kayda yazmadan kurar ve bütün kutularını denetler; olmazsa false.</summary>
        internal bool Prepare(LedgerEntry entry, IGrowthTemplate template, out string reason)
        {
            try
            {
                var piece = new GrowthPiece(Ledger.Pieces.Count, entry, template);
                foreach (GridBox local in piece.Shape.Boxes)
                {
                    if (!FitsWorld(entry.Frame, local.Placed(entry.QuarterTurns, entry.OffsetX, entry.OffsetY, entry.OffsetZ), out reason)) return false;
                }

                prepared = piece;
                reason = null;
                return true;
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                TemplateFailures++;
                Report($"Büyüme parçası kurulamadı, atlandı ({template.Id}#{entry.Version}): {exception.Message}");
                reason = $"kurulamadı ({exception.GetType().Name})";
                return false;
            }
        }

        internal void Report(string message)
        {
            if (reportedFailures.Add(message)) ReportError?.Invoke(message);
        }

        internal void ClearTrace()
        {
            lastApplied.Clear();
            lastRelaxed.Clear();
            LastFirstChoice = null;
        }

        internal void SetStage(GrowthStage stage) => LastStage = stage;

        internal void Trace(in GrowthQuery query, IReadOnlyList<LoreRule> applied, IReadOnlyList<LoreRule> relaxed)
        {
            LastQuery = query;
            if (applied != null) lastApplied.AddRange(applied);
            if (relaxed != null) lastRelaxed.AddRange(relaxed);
        }

        // Girişe uygun ilk dış soket: aynı tür ve ölçü, duvarda.
        private static int EntryOf(GrowthShape shape, in GrowthSocket socket)
        {
            IReadOnlyList<Socket> sockets = shape.Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                Socket q = sockets[i];
                if (q.Type == socket.Type && q.Width == socket.Width && q.Height == socket.Height && (int)q.Facing <= 3) return i;
            }

            return -1;
        }

        // Kural (a), iskelet tarafı: parçanın çıkışının tam karşısındaki çözülmemiş iskelet kapısı.
        private bool FindSkeletonSocket(in GrowthSocket socket, out GrowthSocket match)
        {
            const double Reach = 0.25;
            var probe = new Aabb(new Vec3(socket.X - Reach, StructureUnits.ToMeters(socket.Y) - Reach, socket.Z - Reach),
                new Vec3(socket.X + Reach, StructureUnits.ToMeters(socket.Y) + Reach, socket.Z + Reach));

            // İskelet kapısı iskeletin dış yüzündedir: seed'den hesaplanan hacme değmeyen çıkış için site ve iç
            // dolgu bandı üretilmez (kararın süresi buna bağlı kalmasın).
            match = default;
            if (!skeleton.Overlaps(probe, Tolerance, out _)) return false;

            source.QuerySkeleton(WorldSeed, probe, nearby);
            foreach (StructureCell cell in nearby)
            {
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (!IsUnresolved(cell.Portals[p])) continue;
                    if (!TryGetSkeletonSocket(cell, p, out GrowthSocket door, out _)) continue;
                    if (!socket.Faces(door)) continue;

                    match = door;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Soketin kural bağlamı: konumdan (bölge etiketi) ve yoldan (ebeveyn parçalar). Açılış sırasına ve dünyadaki
        /// toplam sayılara bağlı değildir.
        /// </summary>
        public GrowthQuery QueryOf(in GrowthSocket socket, string parentTag)
        {
            int depth = Math.Max(0, -socket.Y / StructureUnits.PerMeter);
            path.Clear();
            int distance = 0;
            if (Ledger.TryGetPiece(socket.CellId, out GrowthPiece piece))
            {
                distance = piece.SkeletonDistance;
                for (GrowthPiece p = piece; p != null && path.Count < MaxPathLength; p = p.Parent) path.Add(p.Template);
            }

            return new GrowthQuery(depth, parentTag, socket.Type, distance, path);
        }

        // Kayıttaki modülleri site başına sayar (yalnızca yeni parçalar; kayıt dışarıdan da büyüyebilir).
        private void CountSiteModules()
        {
            IReadOnlyList<GrowthPiece> pieces = Ledger.Pieces;
            for (; countedPieces < pieces.Count; countedPieces++)
            {
                GrowthPiece piece = pieces[countedPieces];
                if (LoreGrowthRules.ModuleOf(piece.Template) == null) continue;

                // Site: büyüdüğü kapının çerçevesinin olduğu site (karar anındaki denetimle aynı).
                var key = (SiteKey(piece.Entry.Frame.OriginX, piece.Entry.Frame.OriginZ), piece.Template.Id);
                siteModules.TryGetValue(key, out int n);
                siteModules[key] = n + 1;
            }
        }

        private long SiteKey(double x, double z)
        {
            SiteCoord site = SiteMath.SiteOf(source.Settings, x, z);
            return ((long)site.X << 32) ^ (site.Z & 0xFFFFFFFFL);
        }

        // Önce "önce dene" işaretliler (büyük sıra önce, eşitse liste sırası); sonra ağırlıklı, yerine koymadan
        // çekiliş: k. çekiliş hash(seed, soket, k). Sıra açılış sırasından bağımsızdır.
        internal void WeightedOrder(ulong socketId, List<GrowthWeight> list, List<string> output,
            HashChannel channel = HashChannel.GrowthType)
        {
            output.Clear();
            while (true)
            {
                int best = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Preferred > 0 && (best < 0 || list[i].Preferred > list[best].Preferred)) best = i;
                }

                if (best < 0) break;
                output.Add(list[best].TemplateId);
                list[best] = new GrowthWeight(list[best].TemplateId, 0);
            }

            int total = 0;
            for (int i = 0; i < list.Count; i++) total += list[i].Weight;

            for (int k = 0; total > 0; k++)
            {
                int roll = (int)(Draw(socketId, channel, k) % (ulong)total);
                for (int i = 0; i < list.Count; i++)
                {
                    int w = list[i].Weight;
                    if (w <= 0 || roll >= w)
                    {
                        if (w > 0) roll -= w;
                        continue;
                    }

                    output.Add(list[i].TemplateId);
                    total -= w;
                    list[i] = new GrowthWeight(list[i].TemplateId, 0);
                    break;
                }
            }
        }

        internal ulong Draw(ulong socketId, HashChannel channel, int k) =>
            WorldHash.Mix64(socketId ^ WorldHash.Mix64(((ulong)(uint)WorldSeed << 32) ^ ((ulong)channel << 24) ^ (uint)k));

        private string TagOf(StructureCell cell)
        {
            if (Ledger.TryGetPiece(cell.Id, out GrowthPiece piece)) return piece.Template.Tag;

            switch (cell.Kind)
            {
                case CellKind.Shaft: return "shaft";
                case CellKind.Trunk: return "trunk";
                default: return "spawn";
            }
        }

        private string Describe(LedgerEntry entry)
        {
            switch (entry.Outcome)
            {
                case GrowthOutcome.Connected: return "bağlandı (hizalı soket)";
                case GrowthOutcome.Grown:
                    Catalog.TryGet(entry.TemplateId, out IGrowthTemplate template);
                    return $"yeni parça: {template?.Name ?? entry.TemplateId} (sürüm {entry.Version + 1})";
                default: return $"kilitli: {entry.LockReason}";
            }
        }

        private static SocketFacing FacingOf(Vec3 normal)
        {
            const double t = 1e-6;
            if (normal.X > 1.0 - t) return SocketFacing.East;
            if (normal.X < -1.0 + t) return SocketFacing.West;
            if (normal.Z > 1.0 - t) return SocketFacing.North;
            if (normal.Z < -1.0 + t) return SocketFacing.South;
            return SocketFacing.Angled;
        }
    }
}
