using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesis yerleşiminin kabul ölçümleri (DESIGN.md bölüm 18): kayıttan ve açılış listesinden sayılır. Testler ve
    /// harita menüsü kullanır. Yalnızca okur.
    /// </summary>
    public sealed class FacilityMetrics
    {
        public int Decisions;
        public int Locks;
        public int Rooms;
        public int SingleDoorRooms;
        public int SmallRoomsOnMain;
        public int CorridorEnds;
        public int EmptyCorridorEnds;
        public int Sectors;
        public int LoopSectors;
        public int AccessUpWithoutCheckpoint;
        public int Checkpoints;
        public int ModulesWrongArea;
        public int ModulesWrongRole;
        public int ModulesOverSectorLimit;
        public int Modules;
        public int Collisions;
        public readonly Dictionary<FacilityPieceKind, int> Kinds = new Dictionary<FacilityPieceKind, int>();
        public readonly Dictionary<string, int> LockReasons = new Dictionary<string, int>();

        public double LockPercent => Decisions > 0 ? 100.0 * Locks / Decisions : 0.0;
        public double SingleDoorPercent => Rooms > 0 ? 100.0 * SingleDoorRooms / Rooms : 100.0;
        public double EmptyEndPercent => CorridorEnds > 0 ? 100.0 * EmptyCorridorEnds / CorridorEnds : 0.0;
        public double LoopPercent => Sectors > 0 ? 100.0 * LoopSectors / Sectors : 0.0;

        /// <summary>Açılış listesini ve kaydı sayar (çarpışma denetimi n² kutu çiftidir; 500 parça için kısadır).</summary>
        public static FacilityMetrics Measure(WorldLedger ledger, IReadOnlyList<(LedgerEntry Entry, FacilityDoor Door, double Milliseconds)> decisions,
            bool collisions = true)
        {
            var m = new FacilityMetrics();
            FacilityState state = ledger.Facility;
            var pieceOf = new Dictionary<ulong, int>();
            for (int i = 0; i < ledger.Pieces.Count; i++) pieceOf[ledger.Pieces[i].Entry.SocketId] = i;

            foreach ((LedgerEntry entry, FacilityDoor door, double _) in decisions)
            {
                m.Decisions++;
                bool locked = entry.Outcome == GrowthOutcome.Locked;
                if (locked)
                {
                    m.Locks++;
                    string key = $"{(char)door.Role}: {entry.LockReason}";
                    m.LockReasons.TryGetValue(key, out int n);
                    m.LockReasons[key] = n + 1;
                }

                if (door.Role != DoorRole.CorridorEnd) continue;

                m.CorridorEnds++;
                bool empty = locked;
                if (entry.Outcome == GrowthOutcome.Grown && pieceOf.TryGetValue(entry.SocketId, out int index) &&
                    state.TryGetPiece(index, out FacilityPieceInfo info) && info.Kind == FacilityPieceKind.Alcove)
                {
                    empty = true;
                }

                if (empty) m.EmptyCorridorEnds++;
            }

            var perSector = new Dictionary<(ulong, string), int>();
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info)) continue;

                m.Kinds.TryGetValue(info.Kind, out int k);
                m.Kinds[info.Kind] = k + 1;
                bool roomLike = info.Kind == FacilityPieceKind.Room || info.Kind == FacilityPieceKind.Support || info.Kind == FacilityPieceKind.Alcove;
                if (info.Kind == FacilityPieceKind.Room)
                {
                    m.Rooms++;
                    if (DoorCount(piece.Shape) == 1) m.SingleDoorRooms++;
                }

                if (roomLike && piece.Parent != null && state.TryGetPiece(piece.Parent.Index, out FacilityPieceInfo parent) &&
                    parent.Kind == FacilityPieceKind.MainCorridor)
                {
                    m.SmallRoomsOnMain++;
                }

                if (info.Kind == FacilityPieceKind.Link)
                {
                    if (info.Checkpoint) m.Checkpoints++;
                    if (state.TryGetSector(info.Sector, out FacilitySector from) && state.TryGetSector(info.Target, out FacilitySector to) &&
                        to.Area.Access > from.Area.Access && !info.Checkpoint)
                    {
                        m.AccessUpWithoutCheckpoint++;
                    }
                }

                ModuleDefinition module = Lore.LoreGrowthRules.ModuleOf(piece.Template);
                if (module == null) continue;

                m.Modules++;
                state.TryGetSector(info.Sector, out FacilitySector sector);
                if (sector == null || FacilityModules.AreaOf(module) != sector.Area.Id) m.ModulesWrongArea++;
                string role = FacilityModules.RoleOf(module);
                bool roleFits = info.Kind == FacilityPieceKind.Room ? role == FacilityModules.RoleRoom
                    : info.Kind == FacilityPieceKind.Support ? role == FacilityModules.RoleSupport
                    : info.Kind == FacilityPieceKind.Hub && role == FacilityModules.RoleHub;
                if (!roleFits) m.ModulesWrongRole++;
                var key = (info.Sector, module.Id);
                perSector.TryGetValue(key, out int count);
                perSector[key] = ++count;
                if (count > module.MaxPerSite) m.ModulesOverSectorLimit++;
            }

            m.Sectors = state.Sectors.Count;
            foreach (FacilitySector sector in state.Sectors)
            {
                if (sector.Loops > 0) m.LoopSectors++;
            }

            if (collisions)
            {
                IReadOnlyList<GrowthPiece> pieces = ledger.Pieces;
                for (int a = 0; a < pieces.Count; a++)
                {
                    for (int b = a + 1; b < pieces.Count; b++)
                    {
                        if (!WorldLedger.Intersect(pieces[a].Bounds, pieces[b].Bounds, GrowthEngine.Tolerance)) continue;

                        foreach (Geometry.Aabb x in pieces[a].Boxes)
                        {
                            foreach (Geometry.Aabb y in pieces[b].Boxes)
                            {
                                if (WorldLedger.Intersect(x, y, GrowthEngine.Tolerance)) m.Collisions++;
                            }
                        }
                    }
                }
            }

            return m;
        }

        public override string ToString() =>
            $"karar {Decisions}, kilit %{LockPercent:F2}, oda {Rooms} (tek kapılı %{SingleDoorPercent:F1}), ana koridora küçük oda {SmallRoomsOnMain}, " +
            $"koridor ucu {CorridorEnds} (boş %{EmptyEndPercent:F1}), sektör {Sectors} (halkalı %{LoopPercent:F1}), kontrol noktası {Checkpoints}, " +
            $"kontrolsüz erişim artışı {AccessUpWithoutCheckpoint}, modül {Modules} (yanlış alan {ModulesWrongArea}, yanlış rol {ModulesWrongRole}, " +
            $"sektör sınırı aşımı {ModulesOverSectorLimit}), çarpışma {Collisions}";

        private static int DoorCount(GrowthShape shape)
        {
            int n = 0;
            foreach (Socket q in shape.Sockets)
            {
                if (q.Type == SocketTypeCatalog.Door && (int)q.Facing <= 3) n++;
            }

            return n;
        }
    }
}
