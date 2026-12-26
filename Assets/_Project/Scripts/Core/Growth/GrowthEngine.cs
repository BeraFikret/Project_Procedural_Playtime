using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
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
    /// </summary>
    public sealed class GrowthEngine : IDoorLocks
    {
        /// <summary>Çarpışma payı (metre): ayrı çerçevelerden gelen double'lar için.</summary>
        public const double Tolerance = 1e-3;

        private readonly SiteStructureSource source;
        private readonly IGrowthRules rules;
        private readonly SkeletonVolumes skeleton;
        private readonly List<GrowthWeight> weights = new List<GrowthWeight>();
        private readonly List<string> order = new List<string>();
        private readonly List<StructureCell> nearby = new List<StructureCell>();
        private readonly Stopwatch watch = new Stopwatch();

        public int WorldSeed { get; }
        public GrowthCatalog Catalog { get; }
        public WorldLedger Ledger { get; }

        /// <summary>Son kararın süresi (ms) ve metni (HUD).</summary>
        public double LastDecisionMilliseconds { get; private set; }
        public string LastDecision { get; private set; } = "henüz kapı açılmadı";

        public GrowthEngine(int worldSeed, SiteStructureSource source, GrowthCatalog catalog = null, IGrowthRules rules = null,
            WorldLedger ledger = null)
        {
            WorldSeed = worldSeed;
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            Catalog = catalog ?? GrowthCatalog.Default;
            this.rules = rules ?? GrowthRuleTable.CreateDefault(Catalog);
            Ledger = ledger ?? new WorldLedger(Catalog);
            skeleton = new SkeletonVolumes(worldSeed, source.Settings);
        }

        /// <summary>Kapı çözülmemiş mi: kapı, sabit bağlantısı yok ve kayıtta kararı yok?</summary>
        public bool IsUnresolved(in CellPortal portal) =>
            portal.Kind == EdgeState.Door && !portal.HasLink && !portal.Socket.IsLocked && !Ledger.TryGetEntry(portal.DoorId, out _);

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

            watch.Restart();
            int sequence = Ledger.Count;
            LedgerEntry entry;
            if (!TryGetSocket(cell, portalIndex, out GrowthSocket socket, out string problem))
            {
                entry = LedgerEntry.Locked(sequence, portal.DoorId, cell.Id, portal.Slot, problem);
            }
            else
            {
                entry = Decide(socket, sequence, TagOf(cell));
            }

            Ledger.Apply(entry);
            watch.Stop();
            LastDecisionMilliseconds = watch.Elapsed.TotalMilliseconds;
            LastDecision = Describe(entry);
            return entry;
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
            if (Ledger.FindFacingExit(socket, out GrowthSocket match))
            {
                return LedgerEntry.Connected(sequence, socket, match, true);
            }

            if (Ledger.TryGetPiece(socket.CellId, out _) && FindSkeletonSocket(socket, out GrowthSocket door))
            {
                return LedgerEntry.Connected(sequence, socket, door, false);
            }

            // (b) Tür sırası hash(seed, soket) ile; sürüm hash(seed, soket, sıra) ile.
            int depth = Math.Max(0, -socket.Y / StructureUnits.PerMeter);
            rules.GetWeights(new GrowthQuery(depth, parentTag, socket.Type), weights);
            WeightedOrder(socket.Id, weights, order);
            string reason = null;
            foreach (string id in order)
            {
                if (TryTemplate(socket, id, sequence, out LedgerEntry grown, ref reason)) return grown;
            }

            // (c) En küçük parçalar.
            foreach (string id in Catalog.Fallbacks)
            {
                if (TryTemplate(socket, id, sequence, out LedgerEntry grown, ref reason)) return grown;
            }

            // (d) Kilit: en küçük parça da sığmadı.
            return LedgerEntry.Locked(sequence, socket.Id, socket.CellId, socket.Slot, reason ?? "uygun parça yok");
        }

        private bool TryTemplate(in GrowthSocket socket, string id, int sequence, out LedgerEntry entry, ref string reason)
        {
            entry = null;
            if (!Catalog.TryGet(id, out IGrowthTemplate template)) return false;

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

        public SkeletonVolumes Skeleton => skeleton;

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

            match = default;
            return false;
        }

        // Ağırlıklı, yerine koymadan çekiliş: k. çekiliş hash(seed, soket, k). Sıra açılış sırasından bağımsızdır.
        private void WeightedOrder(ulong socketId, List<GrowthWeight> list, List<string> output)
        {
            output.Clear();
            int total = 0;
            for (int i = 0; i < list.Count; i++) total += list[i].Weight;

            for (int k = 0; total > 0; k++)
            {
                int roll = (int)(Draw(socketId, HashChannel.GrowthType, k) % (ulong)total);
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

        private ulong Draw(ulong socketId, HashChannel channel, int k) =>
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
