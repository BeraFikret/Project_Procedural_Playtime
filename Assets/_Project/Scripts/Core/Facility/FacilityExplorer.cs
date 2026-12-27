using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesisi kapı kapı gezen oyuncu benzeri (harita menüsü ve testler): açılmamış kapıları tutar ve her adımda
    /// birini açar. Nearest: son açılan kapıya en yakın olan (oyuncunun yürüdüğü gibi); değilse hash ile rastgele.
    /// Yalnızca kendi hash'imizi kullanır; aynı seed ve kipte aynı sırayı açar.
    /// </summary>
    public sealed class FacilityExplorer
    {
        private readonly List<Door> doors = new List<Door>();
        private readonly GrowthEngine engine;
        private double x, y, z;
        private int step;

        private struct Door
        {
            public ulong Cell;
            public int Slot;
            public double X, Y, Z;
        }

        public FacilityExplorer(GrowthEngine engine)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            foreach (GrowthPiece piece in engine.Ledger.Pieces) AddDoors(piece);
        }

        /// <summary>Açılmamış kapı sayısı.</summary>
        public int Unopened => doors.Count;

        /// <summary>Açma denemesinde çıkan hatalar.</summary>
        public List<string> Exceptions { get; } = new List<string>();

        /// <summary>Kararlar (açılış sırasıyla) ve her birinde kapının rolü.</summary>
        public List<(LedgerEntry Entry, FacilityDoor Door, double Milliseconds)> Decisions { get; } =
            new List<(LedgerEntry, FacilityDoor, double)>();

        /// <summary>
        /// Kararlarla aynı sırada: kaydın uygulanması (parçanın kurulması) kaç ms sürdü ve o sırada çöp toplayıcı (GC)
        /// çalıştı mı (GC duraklaması kararın kendi süresi değildir; testler ayrı raporlar).
        /// </summary>
        public List<(double ApplyMilliseconds, bool Collected)> Details { get; } = new List<(double, bool)>();

        /// <summary>count kapı açar (karar verilmiş kapılar sayılmaz); açılabilecek kapı kalmazsa erken biter.</summary>
        public void Open(int count, bool nearest)
        {
            var watch = new System.Diagnostics.Stopwatch();
            for (int opened = 0; opened < count && doors.Count > 0;)
            {
                int index = nearest ? Nearest() : Random();
                Door door = doors[index];
                doors[index] = doors[doors.Count - 1];
                doors.RemoveAt(doors.Count - 1);
                if (!engine.Ledger.TryGetCell(door.Cell, out StructureCell cell)) continue;

                int portal = cell.IndexOfSlot(door.Slot);
                if (portal < 0 || !engine.IsUnresolved(cell.Portals[portal])) continue;

                engine.Ledger.Facility.TryGetDoor(cell.Portals[portal].DoorId, out FacilityDoor role);
                int before = engine.Ledger.Pieces.Count;
                LedgerEntry entry;
                int collections = GC.CollectionCount(0);
                watch.Restart();
                try
                {
                    entry = engine.Open(cell, portal);
                }
                catch (Exception exception)
                {
                    Exceptions.Add($"{door.Cell:X}/{door.Slot}: {exception.GetType().Name}: {exception.Message}");
                    continue;
                }

                watch.Stop();
                if (entry == null) continue;

                Decisions.Add((entry, role, watch.Elapsed.TotalMilliseconds));
                Details.Add((engine.LastApplyMilliseconds, GC.CollectionCount(0) != collections));
                opened++;
                x = door.X;
                y = door.Y;
                z = door.Z;
                for (int p = before; p < engine.Ledger.Pieces.Count; p++) AddDoors(engine.Ledger.Pieces[p]);
            }
        }

        /// <summary>Açılmamış kapılar arasında bu rolde olan var mı?</summary>
        public bool AnyUnopened(DoorRole role)
        {
            foreach (Door door in doors)
            {
                if (!engine.Ledger.TryGetCell(door.Cell, out StructureCell cell)) continue;

                int portal = cell.IndexOfSlot(door.Slot);
                if (portal < 0 || !engine.IsUnresolved(cell.Portals[portal])) continue;
                if (engine.Ledger.Facility.TryGetDoor(cell.Portals[portal].DoorId, out FacilityDoor d) && d.Role == role) return true;
            }

            return false;
        }

        private int Nearest()
        {
            int best = 0;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                double dx = doors[i].X - x, dy = (doors[i].Y - y) * 4.0, dz = doors[i].Z - z;
                double d = dx * dx + dy * dy + dz * dz;

                // Eşitlikte küçük kimlik (sıra listenin karışmasından bağımsız kalsın).
                if (d < bestDistance - 1e-9 || (Math.Abs(d - bestDistance) <= 1e-9 && Less(doors[i], doors[best])))
                {
                    best = i;
                    bestDistance = d;
                }
            }

            return best;
        }

        private static bool Less(in Door a, in Door b) => a.Cell != b.Cell ? a.Cell < b.Cell : a.Slot < b.Slot;

        private int Random()
        {
            ulong h = WorldHash.Mix64(((ulong)(uint)engine.WorldSeed << 32) ^ (ulong)step++ * 0x9E3779B97F4A7C15UL);
            return (int)(h % (ulong)doors.Count);
        }

        private void AddDoors(GrowthPiece piece)
        {
            foreach (StructureCell cell in piece.Cells)
            {
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    CellPortal portal = cell.Portals[p];
                    if (!engine.IsUnresolved(portal) || !GrowthEngine.CanGrow(portal)) continue;
                    if (!engine.Ledger.TryGetExit(portal.DoorId, out GrowthSocket socket)) continue;

                    doors.Add(new Door
                    {
                        Cell = cell.Id, Slot = portal.Slot, X = socket.X, Y = StructureUnits.ToMeters(socket.Y), Z = socket.Z,
                    });
                }
            }
        }
    }
}
