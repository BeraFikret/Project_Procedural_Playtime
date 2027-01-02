using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Kitin organik kuralı: parçanın yıpranması, tavası, borusu ve yanı kayıtta KENDİNDEN ÖNCE gelen parçalardan
    /// (ebeveyn ve yakındakiler) türer. Kararlar kayıt sırasıyla bir kez verilir; sonradan açılan kapı eskiyi değiştirmez.
    /// Kayda hiçbir şey yazmaz. Thread-safe değildir.
    /// </summary>
    public sealed class KitHistory
    {
        // Komşuluk (metre), paylar (yüzde) ve hash oynaması.
        private const double NearHorizontal = 60.0;
        private const double NearVertical = 16.0;
        private const int BaseShare = 50;
        private const int ParentShare = 30;
        private const int NearShare = 20;
        private const int Jitter = 10;
        private const int ValvePercent = 15;

        private readonly int worldSeed;
        private readonly WorldLedger ledger;
        private readonly KitAreaTable table;
        private readonly List<KitPieceState> states = new List<KitPieceState>();
        private readonly List<int> near = new List<int>();

        public KitHistory(int worldSeed, WorldLedger ledger, KitAreaTable table)
        {
            this.worldSeed = worldSeed;
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.table = table ?? KitAreaTable.Default;
        }

        /// <summary>Alanın satırı.</summary>
        public KitAreaRule RuleOf(string areaId) => table.Get(areaId);

        /// <summary>Alanın ikinci kit satırı.</summary>
        public KitDecorRule DecorOf(string areaId) => table.Decor(areaId);

        /// <summary>Kararı verilmiş parça sayısı.</summary>
        public int Count => states.Count;

        /// <summary>Kararı verilmemiş en çok maxPieces parçayı sırayla işler; hepsi bittiyse true.</summary>
        public bool CatchUp(int maxPieces)
        {
            for (int i = 0; i < maxPieces && states.Count < ledger.Pieces.Count; i++) states.Add(Decide(ledger.Pieces[states.Count]));
            return states.Count >= ledger.Pieces.Count;
        }

        public KitPieceState Get(int pieceIndex)
        {
            while (states.Count <= pieceIndex) states.Add(Decide(ledger.Pieces[states.Count]));
            return states[pieceIndex];
        }

        /// <summary>Hücrenin bağlamı. Tesisin olmayan, prefab'lı ya da kitsiz hücrede kapsam None'dır.</summary>
        public KitCellContext ContextOf(StructureCell cell)
        {
            if (cell.Id == FacilityEntranceLayer.HallId) return new KitCellContext(KitCoverage.LampsOnly, StartState(), 0, 0, false);
            if (!ledger.TryGetPiece(cell.Id, out GrowthPiece piece) || piece.ModulePlacement != null) return default;
            if (!ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info)) return default;

            KitCoverage coverage = CoverageOf(info.Kind, cell.Kind);
            if (coverage == KitCoverage.None) return default;

            KitPieceState state = Get(piece.Index);
            GrowthSocket entry = piece.Sockets[piece.Entry.EntrySocket];
            int index = Array.IndexOf(piece.CellIds, cell.Id);
            double fromX = entry.X, fromZ = entry.Z;
            if (entry.CellId != cell.Id && index > 0 && index - 1 < piece.Boxes.Length)
            {
                Aabb previous = piece.Boxes[index - 1];
                fromX = (previous.Min.X + previous.Max.X) * 0.5;
                fromZ = (previous.Min.Z + previous.Max.Z) * 0.5;
            }

            ulong hash = HashOf(piece.CellIds[0], HashChannel.KitServices);
            bool valve = coverage == KitCoverage.Corridor && state.HasPipe && SiteRandom.Pick(hash, 4, 100) < ValvePercent &&
                SiteRandom.Pick(hash, 5, piece.CellIds.Length) == index;
            bool trackway = info.Kind == FacilityPieceKind.Gallery || info.Kind == FacilityPieceKind.Link && IsLogisticsChannel(piece, cell);
            ulong stairDoor = entry.CellId == cell.Id && piece.Parent != null &&
                (piece.Parent.Shape is FacilitySupportShape || piece.Parent.Shape.Kind == CellKind.Stairwell) ? piece.Entry.SocketId : 0;
            return new KitCellContext(coverage, state, fromX, fromZ, valve, piece.CellIds[0], trackway && !HasTurn(piece), stairDoor,
                piece.Shape is ModuleGrowthShape shape && shape.Profile != CorridorProfile.None ? shape.Profile : CorridorProfile.Plain);
        }

        // Dönen koridora ray döşenmez (ray kavis yapamaz).
        private static bool HasTurn(GrowthPiece piece)
        {
            for (int i = 1; i < piece.Shape.Boxes.Count - 1; i++) if (FacilityPaths.IsTurn(piece.Shape.Boxes, i)) return true;
            return false;
        }

        // Lojistik kanalı 5 × 4 m'lik en az 60 m'lik bağlantıdır; aynı kesitli bağlantı koridoru en çok 40 m'dir (FacilityCatalog).
        private const double ChannelMeters = 52.0;

        private static bool IsLogisticsChannel(GrowthPiece piece, StructureCell cell)
        {
            double total = 0.0;
            foreach (Aabb box in piece.Boxes) total += Math.Max(box.Max.X - box.Min.X, box.Max.Z - box.Min.Z);
            if (total < ChannelMeters) return false;

            PrismRoom room = cell.Rooms[0];
            return Math.Min(room.HalfWidth, room.HalfDepth) * 2 == 5 * StructureUnits.PerMeter && room.Height == 4 * StructureUnits.PerMeter;
        }

        /// <summary>Kitin hash'i: hücre kimliğinin iki yarısı ve kanal.</summary>
        internal ulong HashOf(ulong id, HashChannel channel) => WorldHash.Hash(worldSeed, unchecked((int)(uint)(id >> 32)), unchecked((int)(uint)id), channel);

        private static KitCoverage CoverageOf(FacilityPieceKind kind, CellKind cell)
        {
            switch (kind)
            {
                case FacilityPieceKind.MainCorridor:
                case FacilityPieceKind.SideCorridor:
                case FacilityPieceKind.Link:
                case FacilityPieceKind.Loop:
                case FacilityPieceKind.Stub:
                case FacilityPieceKind.Reconnect:
                case FacilityPieceKind.DeadEnd:
                case FacilityPieceKind.Passage:
                case FacilityPieceKind.Gallery:
                case FacilityPieceKind.FloorCorridor:
                case FacilityPieceKind.Hall:
                    return cell == CellKind.Stairwell ? KitCoverage.Stairs : KitCoverage.Corridor;
                case FacilityPieceKind.Room:
                case FacilityPieceKind.Support:
                case FacilityPieceKind.Hub:
                case FacilityPieceKind.Alcove:
                    return KitCoverage.LampsOnly;
                case FacilityPieceKind.Stair:
                    return cell == CellKind.Stairwell ? KitCoverage.Stairs : KitCoverage.None;
                default:
                    return KitCoverage.None;
            }
        }

        private KitPieceState StartState()
        {
            string area = ledger.Facility.Catalog.StartAreaId;
            return new KitPieceState(area, table.Get(area).Wear, false, false, false);
        }

        private KitPieceState Decide(GrowthPiece piece)
        {
            KitPieceState parent = piece.Parent != null ? states[piece.Parent.Index] : StartState();
            bool hasInfo = ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info);
            string area = hasInfo && ledger.Facility.TryGetSector(info.Sector, out FacilitySector sector) ? sector.Area.Id : parent.AreaId;
            KitAreaRule rule = table.Get(area);

            // Yıpranma: alan + ebeveyn + yakındaki eski parçalar; olmayanın payı alanındır.
            int share = 100, total = 0;
            if (piece.Parent != null)
            {
                share -= ParentShare;
                total += ParentShare * parent.Wear;
            }

            var m = new Vec3(NearHorizontal, NearVertical, NearHorizontal);
            ledger.QueryPieces(new Aabb(piece.Bounds.Min - m, piece.Bounds.Max + m), near);
            int sum = 0, count = 0;
            foreach (int index in near)
            {
                if (index >= piece.Index) continue;

                sum += states[index].Wear;
                count++;
            }

            if (count > 0)
            {
                share -= NearShare;
                total += NearShare * sum / count;
            }

            total += share * rule.Wear;
            ulong wearHash = HashOf(piece.CellIds[0], HashChannel.KitWear);
            int wear = Math.Max(0, Math.Min(100, total / 100 + SiteRandom.Pick(wearHash, 0, 2 * Jitter + 1) - Jitter));

            // Tava ve boru yalnızca tam kitli parçada; ebeveynde varsa olasılığı artar ve aynı yanda sürer.
            if (!hasInfo || piece.ModulePlacement != null || CoverageOf(info.Kind, piece.Shape.Kind) != KitCoverage.Corridor)
            {
                KitRoomSet set = KitRoomSet.None;
                if (hasInfo && piece.ModulePlacement == null && (info.Kind == FacilityPieceKind.Room || info.Kind == FacilityPieceKind.Support)) set = PickRoomSet(piece, info.Sector, area);
                return new KitPieceState(area, wear, false, false, parent.LeftSide, set);
            }

            ulong hash = HashOf(piece.CellIds[0], HashChannel.KitServices);
            bool tray = SiteRandom.Pick(hash, 0, 1000) < Chance(rule.TrayPercent, piece.Parent != null, parent.HasTray);
            bool pipe = SiteRandom.Pick(hash, 1, 1000) < Chance(rule.PipePercent, piece.Parent != null, parent.HasPipe);
            bool left = parent.HasTray || parent.HasPipe ? parent.LeftSide : SiteRandom.Pick(hash, 2, 2) == 0;
            return new KitPieceState(area, wear, tray, pipe, left);
        }

        private readonly Dictionary<ulong, KitRoomSet> lastSets = new Dictionary<ulong, KitRoomSet>();

        // Alanın paylarından; sektörde bir önce kurulan odanın takımı yeniden gelmez (ikinci zar, yine aynıysa boş oda).
        private KitRoomSet PickRoomSet(GrowthPiece piece, ulong sector, string area)
        {
            int[] shares = table.Decor(area).RoomSets;
            ulong hash = HashOf(piece.CellIds[0], HashChannel.KitRoomSet);
            lastSets.TryGetValue(sector, out KitRoomSet last);
            KitRoomSet chosen = KitRoomSet.None;
            for (int k = 0; k < 2; k++)
            {
                int pick = SiteRandom.Pick(hash, k, 100);
                chosen = KitRoomSet.None;
                for (int i = 0; i < shares.Length; i++)
                {
                    pick -= shares[i];
                    if (pick >= 0) continue;
                    chosen = (KitRoomSet)(i + 1);
                    break;
                }

                if (chosen == KitRoomSet.None || chosen != last) break;
                chosen = KitRoomSet.None;
            }

            if (chosen != KitRoomSet.None) lastSets[sector] = chosen;
            return chosen;
        }

        /// <summary>Hücrede koridoru kapatan yıkıntı var mı? Dünyadaki yeri (x, z) döner.</summary>
        public bool TryGetCollapse(StructureCell cell, out double x, out double z)
        {
            x = z = 0.0;
            return ledger.TryGetPiece(cell.Id, out GrowthPiece piece) && FacilityCollapse.TryFind(ledger.Facility, piece, out ulong id, out x, out z) && id == cell.Id;
        }

        // Binde olasılık: ebeveynde varsa 1.5 katı, yoksa 0.6 katı.
        private static int Chance(int percent, bool hasParent, bool parentHas) => percent * (!hasParent ? 10 : parentHas ? 15 : 6);
    }
}
