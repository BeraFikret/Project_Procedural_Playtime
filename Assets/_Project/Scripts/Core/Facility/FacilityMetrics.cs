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

        // Bağlantı kapısı kararları (kural a ile bağlananlar sayılmaz): geri bağlanma, çıkmaz, yeni dal, diğer (yedek, kilit).
        public int LinkDecisions;
        public int LinkReconnects;
        public int LinkDeadEnds;
        public int LinkBranches;
        public int LinkOthers;

        // Sektörler arası bağlantılar (dal ve geri bağlanma) ve dikey olanlar.
        public int SectorLinks;
        public int VerticalLinks;
        public int ForbiddenLinks;
        public int ForbiddenTouching;
        public int TransitionsNotInTable;

        /// <summary>Taşıyıcı ayaklar (planlı + kurulmuş), kurulmuşlar ve ayak kapılarından açılan galeriler (DESIGN.md bölüm 19).</summary>
        public int Supports;
        public int SupportsBuilt;
        public int SupportGalleries;

        // Sektörlerin giriş katı (8 m ızgara) başına sayı; alan başına sektör.
        public readonly Dictionary<int, int> SectorsPerFloor = new Dictionary<int, int>();
        public readonly Dictionary<string, int> SectorsPerArea = new Dictionary<string, int>();

        // Kuşbakışı kaplanan alanın (sektör kutuları) en-boy oranı.
        public double AspectRatio = 1.0;
        public readonly Dictionary<FacilityPieceKind, int> Kinds = new Dictionary<FacilityPieceKind, int>();
        public readonly Dictionary<string, int> LockReasons = new Dictionary<string, int>();

        public double LockPercent => Decisions > 0 ? 100.0 * Locks / Decisions : 0.0;
        public double SingleDoorPercent => Rooms > 0 ? 100.0 * SingleDoorRooms / Rooms : 100.0;
        public double EmptyEndPercent => CorridorEnds > 0 ? 100.0 * EmptyCorridorEnds / CorridorEnds : 0.0;
        public double LoopPercent => Sectors > 0 ? 100.0 * LoopSectors / Sectors : 0.0;
        public double ReconnectPercent => LinkDecisions > 0 ? 100.0 * LinkReconnects / LinkDecisions : 0.0;
        public double DeadEndPercent => LinkDecisions > 0 ? 100.0 * LinkDeadEnds / LinkDecisions : 0.0;
        public double BranchPercent => LinkDecisions > 0 ? 100.0 * LinkBranches / LinkDecisions : 0.0;
        public double VerticalPercent => SectorLinks > 0 ? 100.0 * VerticalLinks / SectorLinks : 0.0;
        public int DistinctFloors => SectorsPerFloor.Count;

        /// <summary>En kalabalık katın sektör payı (yüzde).</summary>
        public double MaxFloorPercent
        {
            get
            {
                int max = 0, total = 0;
                foreach (int n in SectorsPerFloor.Values)
                {
                    max = System.Math.Max(max, n);
                    total += n;
                }

                return total > 0 ? 100.0 * max / total : 0.0;
            }
        }

        public double AreaPercent(string areaId)
        {
            int total = 0;
            foreach (int n in SectorsPerArea.Values) total += n;
            return total > 0 && SectorsPerArea.TryGetValue(areaId, out int c) ? 100.0 * c / total : 0.0;
        }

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

                if (door.Role == DoorRole.SectorLink && entry.Outcome != GrowthOutcome.Connected)
                {
                    m.LinkDecisions++;
                    FacilityPieceKind kind = FacilityPieceKind.Stub;
                    if (entry.Outcome == GrowthOutcome.Grown && pieceOf.TryGetValue(entry.SocketId, out int li) &&
                        state.TryGetPiece(li, out FacilityPieceInfo linfo))
                    {
                        kind = linfo.Kind;
                    }

                    if (kind == FacilityPieceKind.Reconnect) m.LinkReconnects++;
                    else if (kind == FacilityPieceKind.DeadEnd) m.LinkDeadEnds++;
                    else if (kind == FacilityPieceKind.Link || kind == FacilityPieceKind.Gallery) m.LinkBranches++;
                    else m.LinkOthers++;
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

                if (info.Kind == FacilityPieceKind.Link || info.Kind == FacilityPieceKind.Reconnect)
                {
                    if (info.Checkpoint) m.Checkpoints++;
                    m.SectorLinks++;
                    if (info.Link != FacilityLinkKind.Horizontal) m.VerticalLinks++;
                    if (state.TryGetSector(info.Sector, out FacilitySector from) && state.TryGetSector(info.OtherSector, out FacilitySector to))
                    {
                        bool reconnect = info.Kind == FacilityPieceKind.Reconnect;
                        if (!info.Checkpoint && (reconnect ? to.Area.Access != from.Area.Access : to.Area.Access > from.Area.Access))
                        {
                            m.AccessUpWithoutCheckpoint++;
                        }

                        if (state.Catalog.AreForbidden(from.Area.Id, to.Area.Id)) m.ForbiddenLinks++;

                        // Yön: bağlantının açıldığı kapının katından yeni sektörün giriş katına.
                        int dy = to.Plan.Level - FacilitySectorPlan.FloorOf(piece.Sockets[piece.Entry.EntrySocket].LocalY);
                        if (reconnect) dy = info.Link == FacilityLinkKind.Horizontal ? 0 : dy;
                        FacilityDirection d = dy == 0 ? FacilityDirection.Side : dy < 0 ? FacilityDirection.Down : FacilityDirection.Up;
                        if (!reconnect && !state.Catalog.IsTransition(from.Area.Id, to.Area.Id, d)) m.TransitionsNotInTable++;
                    }
                }

                // Ayağın galerisi: ayağın alanından galerinin sektörüne erişim artıyorsa kontrol noktası gerekir.
                if (info.Kind == FacilityPieceKind.Gallery && info.GrownFrom == DoorRole.SupportDoor)
                {
                    m.SupportGalleries++;
                    if (info.Checkpoint) m.Checkpoints++;
                    if (state.TryGetSector(info.OtherSector, out FacilitySector leg) && state.TryGetSector(info.Sector, out FacilitySector to) &&
                        to.Area.Access > leg.Area.Access && !info.Checkpoint)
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
            foreach (FacilitySupport s in state.Supports)
            {
                m.Supports++;
                if (s.IsBuilt) m.SupportsBuilt++;
            }

            long minX = long.MaxValue, maxX = long.MinValue, minZ = long.MaxValue, maxZ = long.MinValue;
            foreach (FacilitySector sector in state.Sectors)
            {
                if (sector.Loops > 0) m.LoopSectors++;
                m.SectorsPerFloor.TryGetValue(sector.Plan.Level, out int f);
                m.SectorsPerFloor[sector.Plan.Level] = f + 1;
                string area = sector.Area?.Id ?? "?";
                m.SectorsPerArea.TryGetValue(area, out int a);
                m.SectorsPerArea[area] = a + 1;
                GridBox box = sector.Plan.Box;
                minX = System.Math.Min(minX, box.MinX);
                maxX = System.Math.Max(maxX, box.MaxX);
                minZ = System.Math.Min(minZ, box.MinZ);
                maxZ = System.Math.Max(maxZ, box.MaxZ);
            }

            if (m.Sectors > 0)
            {
                double w = maxX - minX, h = maxZ - minZ;
                m.AspectRatio = System.Math.Max(w, h) / System.Math.Max(1.0, System.Math.Min(w, h));
            }

            // Yasak komşuluk: kutuları birbirine değen (ya da 1 m'den yakın) sektör çiftleri.
            IReadOnlyList<FacilitySector> all = state.Sectors;
            for (int i = 0; i < all.Count; i++)
            {
                for (int j = i + 1; j < all.Count; j++)
                {
                    if (all[i].Area == null || all[j].Area == null || !state.Catalog.AreForbidden(all[i].Area.Id, all[j].Area.Id)) continue;

                    GridBox a = all[i].Plan.Box, b = all[j].Plan.Box;
                    if (a.MinX <= b.MaxX + 16 && b.MinX <= a.MaxX + 16 && a.MinY <= b.MaxY + 16 && b.MinY <= a.MaxY + 16 &&
                        a.MinZ <= b.MaxZ + 16 && b.MinZ <= a.MaxZ + 16)
                    {
                        m.ForbiddenTouching++;
                    }
                }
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

        /// <summary>Başka bir ölçümü bu toplama ekler (katlar ve alanlar dahil; en-boy oranı eklenmez).</summary>
        public void Add(FacilityMetrics m)
        {
            Decisions += m.Decisions; Locks += m.Locks; Rooms += m.Rooms; SingleDoorRooms += m.SingleDoorRooms;
            SmallRoomsOnMain += m.SmallRoomsOnMain; CorridorEnds += m.CorridorEnds; EmptyCorridorEnds += m.EmptyCorridorEnds;
            Sectors += m.Sectors; LoopSectors += m.LoopSectors; AccessUpWithoutCheckpoint += m.AccessUpWithoutCheckpoint;
            Checkpoints += m.Checkpoints; ModulesWrongArea += m.ModulesWrongArea; ModulesWrongRole += m.ModulesWrongRole;
            ModulesOverSectorLimit += m.ModulesOverSectorLimit; Modules += m.Modules; Collisions += m.Collisions;
            LinkDecisions += m.LinkDecisions; LinkReconnects += m.LinkReconnects; LinkDeadEnds += m.LinkDeadEnds;
            LinkBranches += m.LinkBranches; LinkOthers += m.LinkOthers; SectorLinks += m.SectorLinks; VerticalLinks += m.VerticalLinks;
            ForbiddenLinks += m.ForbiddenLinks; ForbiddenTouching += m.ForbiddenTouching; TransitionsNotInTable += m.TransitionsNotInTable;
            Supports += m.Supports; SupportsBuilt += m.SupportsBuilt; SupportGalleries += m.SupportGalleries;
            foreach (KeyValuePair<string, int> r in m.LockReasons)
            {
                LockReasons.TryGetValue(r.Key, out int n);
                LockReasons[r.Key] = n + r.Value;
            }

            foreach (KeyValuePair<string, int> r in m.SectorsPerArea)
            {
                SectorsPerArea.TryGetValue(r.Key, out int n);
                SectorsPerArea[r.Key] = n + r.Value;
            }

            foreach (KeyValuePair<FacilityPieceKind, int> r in m.Kinds)
            {
                Kinds.TryGetValue(r.Key, out int n);
                Kinds[r.Key] = n + r.Value;
            }
        }

        /// <summary>Bağlantı ve katman ölçümlerinin kısa metni.</summary>
        public string LayoutText()
        {
            var areas = new System.Text.StringBuilder();
            foreach (KeyValuePair<string, int> r in SectorsPerArea) areas.Append($" {r.Key} %{AreaPercent(r.Key):F0}");
            return $"bağlantı kapısı {LinkDecisions}: geri bağlanma %{ReconnectPercent:F1}, çıkmaz %{DeadEndPercent:F1}, dal %{BranchPercent:F1}, " +
                $"diğer {LinkOthers}; sektör bağlantısı {SectorLinks} (dikey %{VerticalPercent:F1}); kat {DistinctFloors} (en dolu %{MaxFloorPercent:F0}); " +
                $"en-boy {AspectRatio:F2}; yasak bağlantı {ForbiddenLinks}, yasak değen {ForbiddenTouching}, tabloda olmayan {TransitionsNotInTable};" +
                $" ayak {Supports} (kurulu {SupportsBuilt}, galeri {SupportGalleries}); alanlar{areas}";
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
