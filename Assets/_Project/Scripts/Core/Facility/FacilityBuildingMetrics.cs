using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Gerçek bina kurallarının ölçümü (DESIGN.md bölüm 18, "Bina kuralları"): merdiven ve şaft kapısının arkası, niş ve
    /// destek odasının açıldığı yer, boş çıkmazın boyu, sektörün çıkışları ve koridor hiyerarşisi. Yalnızca okur.
    /// </summary>
    public sealed class FacilityBuildingMetrics
    {
        // Merdiven/şaft kapısı: arkasında kat koridoru dışında bir şey; oda, destek ya da niş olanlar.
        public int StairDoors;
        public int StairToOther;
        public int StairToRoom;

        /// <summary>Kesiti, boyu ya da oda yuvası yetmeyen kat koridoru.</summary>
        public int FloorCorridors;
        public int WeakFloorCorridors;

        public int NichesOffMain;
        public int LongDeadEnds;
        public int LongestDeadEnd;
        public int NarrowFeedsWide;

        // 7 ve üstü odalı, giriş katı kurulmuş sektörler; iki çıkışı olmayanlar; ana koridoru halkalı olanlar.
        public int BigSectors;
        public int SingleExitSectors;
        public int BigSectorsWithLoop;

        public readonly SortedDictionary<string, int> Behind = new SortedDictionary<string, int>();

        public static FacilityBuildingMetrics Measure(WorldLedger ledger)
        {
            var m = new FacilityBuildingMetrics();
            FacilityState state = ledger.Facility;
            FacilityBuildingRules rules = state.Catalog.Building;
            var exits = new Dictionary<ulong, int>();
            var entrances = new HashSet<ulong>();
            var pieceOfSocket = new Dictionary<ulong, GrowthPiece>();
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                foreach (GrowthSocket s in piece.Sockets) pieceOfSocket[s.Id] = piece;
            }

            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info)) continue;

                FacilityPieceInfo parent = default;
                bool hasParent = piece.Parent != null && state.TryGetPiece(piece.Parent.Index, out parent);
                bool niche = info.Kind == FacilityPieceKind.Support || piece.Template.Id == FacilityTemplates.Alcove;
                if (info.Kind == FacilityPieceKind.Stair || info.Kind == FacilityPieceKind.SupportShaft)
                {
                    foreach (GrowthSocket s in piece.Sockets) m.CountBehind(ledger, state, pieceOfSocket, piece, info, s);
                }

                if (hasParent && niche && !IsNicheHost(parent.Kind)) m.NichesOffMain++;
                if (info.Kind == FacilityPieceKind.FloorCorridor)
                {
                    m.FloorCorridors++;
                    if (!IsFloorCorridor(piece, state, rules)) m.WeakFloorCorridors++;
                }

                if (IsCorridor(info.Kind))
                {
                    int dead = EmptyEnd(ledger, piece);
                    m.LongestDeadEnd = System.Math.Max(m.LongestDeadEnd, dead);
                    if (dead > rules.DeadEndMeters * 16) m.LongDeadEnds++;
                    if (hasParent && info.Kind != FacilityPieceKind.Gallery && Feeder(state, piece, out GrowthPiece feeder) &&
                        Width(piece) > Width(feeder)) m.NarrowFeedsWide++;
                }

                if (info.Kind == FacilityPieceKind.MainCorridor && info.Floor == 0)
                {
                    entrances.Add(info.Sector);
                    foreach (GrowthSocket s in piece.Sockets)
                    {
                        if (state.TryGetDoor(s.Id, out FacilityDoor d) && (d.Role == DoorRole.SectorLink || d.Role == DoorRole.Passage))
                        {
                            exits.TryGetValue(info.Sector, out int n);
                            exits[info.Sector] = n + 1;
                        }
                    }
                }
            }

            foreach (FacilitySector sector in state.Sectors)
            {
                if (sector.Plan.Rooms < rules.TwoExitRooms || !entrances.Contains(sector.Id)) continue;

                m.BigSectors++;
                exits.TryGetValue(sector.Id, out int links);
                if (1 + links < 2) m.SingleExitSectors++;
                if (sector.Loops > 0) m.BigSectorsWithLoop++;
            }

            return m;
        }

        public void Add(FacilityBuildingMetrics m)
        {
            StairDoors += m.StairDoors; StairToOther += m.StairToOther; StairToRoom += m.StairToRoom;
            FloorCorridors += m.FloorCorridors; WeakFloorCorridors += m.WeakFloorCorridors; NichesOffMain += m.NichesOffMain;
            LongDeadEnds += m.LongDeadEnds; LongestDeadEnd = System.Math.Max(LongestDeadEnd, m.LongestDeadEnd);
            NarrowFeedsWide += m.NarrowFeedsWide; BigSectors += m.BigSectors; SingleExitSectors += m.SingleExitSectors;
            BigSectorsWithLoop += m.BigSectorsWithLoop;
            foreach (KeyValuePair<string, int> r in m.Behind)
            {
                Behind.TryGetValue(r.Key, out int n);
                Behind[r.Key] = n + r.Value;
            }
        }

        public override string ToString()
        {
            var b = new System.Text.StringBuilder();
            foreach (KeyValuePair<string, int> r in Behind) b.Append(' ').Append(r.Key).Append(' ').Append(r.Value);
            return $"merdiven/şaft kapısı {StairDoors}: oda-destek-niş {StairToRoom}, koridor olmayan {StairToOther} ({b.ToString().Trim()}); " +
                $"kat koridoru {FloorCorridors} (zayıf {WeakFloorCorridors}); yanlış yerde niş/destek {NichesOffMain}; " +
                $"{LongDeadEnds} uzun boş çıkmaz (en uzun {LongestDeadEnd / 16.0:F1} m); darın beslediği geniş {NarrowFeedsWide}; " +
                $"büyük sektör {BigSectors}: tek çıkışlı {SingleExitSectors}, halkalı {BigSectorsWithLoop}";
        }

        // Sahanlık kapısının arkasındaki parça (açılmış, kilitli ya da bağlanmış kapılar).
        private void CountBehind(WorldLedger ledger, FacilityState state, Dictionary<ulong, GrowthPiece> pieceOfSocket, GrowthPiece piece,
            FacilityPieceInfo info, in GrowthSocket s)
        {
            GrowthPiece other = null;
            bool locked = false;
            if (s.Id == piece.Sockets[piece.Entry.EntrySocket].Id) other = piece.Parent;
            else if (!ledger.TryGetEntry(s.Id, out LedgerEntry entry)) return;
            else if (entry.Outcome == GrowthOutcome.Locked) locked = true;
            else if (entry.Outcome == GrowthOutcome.Connected)
            {
                ulong id = entry.OtherSocketId == s.Id ? entry.SocketId : entry.OtherSocketId;
                pieceOfSocket.TryGetValue(id, out other);
            }
            else
            {
                foreach (GrowthPiece p in ledger.Pieces)
                {
                    if (p.Entry.SocketId == s.Id) other = p;
                }
            }

            StairDoors++;
            FacilityPieceKind kind = FacilityPieceKind.Unknown;
            if (other != null && state.TryGetPiece(other.Index, out FacilityPieceInfo behind)) kind = behind.Kind;
            string name = locked ? "kilit" : kind.ToString();
            Behind.TryGetValue(name, out int n);
            Behind[name] = n + 1;
            bool room = kind == FacilityPieceKind.Room || kind == FacilityPieceKind.Support || kind == FacilityPieceKind.Alcove ||
                kind == FacilityPieceKind.DeadEnd && info.Kind == FacilityPieceKind.Stair;
            if (room) StairToRoom++;
            if (!locked && !IsCorridor(kind)) StairToOther++;
        }

        /// <summary>Koridor türleri (kapıları olan yürüme yolları).</summary>
        public static bool IsCorridor(FacilityPieceKind kind) =>
            kind == FacilityPieceKind.MainCorridor || kind == FacilityPieceKind.SideCorridor || kind == FacilityPieceKind.Link ||
            kind == FacilityPieceKind.Loop || kind == FacilityPieceKind.Stub || kind == FacilityPieceKind.Reconnect ||
            kind == FacilityPieceKind.Passage || kind == FacilityPieceKind.Gallery || kind == FacilityPieceKind.FloorCorridor ||
            kind == FacilityPieceKind.DeadEnd;

        /// <summary>Niş ve destek odası yalnızca yan koridordan ya da odadan açılır.</summary>
        public static bool IsNicheHost(FacilityPieceKind kind) =>
            kind == FacilityPieceKind.SideCorridor || kind == FacilityPieceKind.Room || kind == FacilityPieceKind.Hub ||
            kind == FacilityPieceKind.Support || kind == FacilityPieceKind.Loop || kind == FacilityPieceKind.Stub;

        private static bool IsFloorCorridor(GrowthPiece piece, FacilityState state, FacilityBuildingRules rules)
        {
            GridBox b = piece.Shape.Boxes[0];
            int length = b.MaxX - b.MinX, width = b.MaxZ - b.MinZ - 8, height = b.MaxY - 4;
            int rooms = 0;
            foreach (GrowthSocket s in piece.Sockets)
            {
                if (state.TryGetDoor(s.Id, out FacilityDoor d) && d.Role == DoorRole.Room) rooms++;
            }

            return width >= 48 && height >= 48 && length >= rules.FloorCorridorMinMeters * 16 && length <= rules.FloorCorridorMaxMeters * 16 &&
                rooms >= rules.FloorCorridorSlots;
        }

        // Düz koridorun en uzun boş ucu (1/16 m): uç duvardan, kilitli olmayan en yakın kapıya.
        private static int EmptyEnd(WorldLedger ledger, GrowthPiece piece)
        {
            int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
            foreach (GridBox b in piece.Shape.Boxes)
            {
                minX = System.Math.Min(minX, b.MinX); maxX = System.Math.Max(maxX, b.MaxX);
                minZ = System.Math.Min(minZ, b.MinZ); maxZ = System.Math.Max(maxZ, b.MaxZ);
            }

            if (maxZ - minZ > 232) return 0; // L ve Z yollarının iki ucunda da kapı var.

            int low = int.MaxValue, high = int.MinValue;
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i != piece.Entry.EntrySocket && ledger.TryGetEntry(piece.Sockets[i].Id, out LedgerEntry e) && e.Outcome == GrowthOutcome.Locked) continue;

                int x = piece.Shape.Sockets[i].X;
                low = System.Math.Min(low, x);
                high = System.Math.Max(high, x);
            }

            return System.Math.Max(maxX - high, low - minX);
        }

        private static int Width(GrowthPiece piece)
        {
            // İlk kutu girişten +X'e uzanır; dönüşlü yolda boyu eninden kısa olabilir.
            GridBox b = piece.Shape.Boxes[0];
            return b.MaxZ - b.MinZ;
        }

        // Parçayı besleyen koridor (aradaki merdiven atlanır); oda ve holden açılan parçada yok.
        private static bool Feeder(FacilityState state, GrowthPiece piece, out GrowthPiece feeder)
        {
            feeder = piece.Parent;
            while (feeder != null && state.TryGetPiece(feeder.Index, out FacilityPieceInfo info))
            {
                if (IsCorridor(info.Kind)) return true;
                if (info.Kind != FacilityPieceKind.Stair && info.Kind != FacilityPieceKind.Hall) return false;
                feeder = feeder.Parent;
            }

            return false;
        }
    }
}
