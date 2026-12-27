using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Büyüme testlerinin oyuncusu: kök sitenin çevresindeki çözülmemiş kapılardan ve büyümüş parçaların
    /// çıkışlarından sırayla rastgele (kendi hash'imizle) birini açar. Her kararı ve süresini kaydeder.
    /// </summary>
    internal sealed class GrowthRun
    {
        private readonly List<GrowthDoorRef> skeletonDoors = new List<GrowthDoorRef>();
        private readonly List<GrowthDoorRef> pieceDoors = new List<GrowthDoorRef>();
        private readonly int exitPercent;
        private int step;

        public int Seed { get; }
        public SiteStructureSource Source { get; }
        public GrowthEngine Engine { get; }

        public List<double> Milliseconds { get; } = new List<double>();

        /// <summary>Karar sırasında çöp toplama (GC) oldu mu (süre ölçümünü bozar)?</summary>
        public List<bool> HadCollection { get; } = new List<bool>();

        /// <summary>Kararın kayda yazılma payı (ms).</summary>
        public List<double> ApplyMilliseconds { get; } = new List<double>();

        /// <summary>Kararın bağlam + kural payı (ms).</summary>
        public List<double> ContextMilliseconds { get; } = new List<double>();
        public List<(GrowthDoorRef Door, LedgerEntry Entry)> Decisions { get; } = new List<(GrowthDoorRef, LedgerEntry)>();

        /// <summary>RecordContext açıksa her kararın bağlamı (Decisions ile aynı sırada).</summary>
        public List<GrowthContextSnapshot> Context { get; } = new List<GrowthContextSnapshot>();

        /// <summary>Kararların bağlamı kaydedilsin mi (süre ölçümünün dışında; bellek ayırır)?</summary>
        public bool RecordContext { get; set; }

        /// <summary>Açma denemesinde çıkan hatalar (kabul: 0).</summary>
        public List<string> Exceptions { get; } = new List<string>();

        /// <summary>Denendiği hâlde ne açılan ne kilitli olan kapılar (kabul: 0).</summary>
        public List<string> Stuck { get; } = new List<string>();

        /// <summary>Açılmamış kalan kapılar (iskelet ve parça).</summary>
        public IEnumerable<GrowthDoorRef> Unopened
        {
            get
            {
                foreach (GrowthDoorRef d in skeletonDoors) yield return d;
                foreach (GrowthDoorRef d in pieceDoors) yield return d;
            }
        }

        /// <param name="exitPercent">Seçimin yüzde kaçı parça çıkışlarından (zincirler derinleşsin).</param>
        public GrowthRun(int seed, int siteRadius = 1, int exitPercent = 70, GrowthCatalog catalog = null,
            Core.Lore.LoreCatalog lore = null, IGrowthRules rules = null)
        {
            Seed = seed;
            this.exitPercent = exitPercent;
            Source = new SiteStructureSource();
            if (catalog != null || lore != null || rules != null) Source.UseGrowth(catalog, rules, lore);
            Engine = Source.Growth(seed);

            double half = Source.Settings.SiteCellSizeMeters * (siteRadius + 0.5);
            var region = new Aabb(new Vec3(-half, -Source.Settings.MaxWorldDepthMeters - 10, -half), new Vec3(half, 100, half));
            Source.PrepareNow(seed, region);
            var cells = new List<StructureCell>();
            Source.QuerySkeleton(seed, region, cells);
            foreach (StructureCell cell in cells) AddDoors(cell, false);
        }

        public int SkeletonDoorCount => skeletonDoors.Count;

        /// <summary>count kapı açar (karar verilmiş kapılar sayılmaz).</summary>
        public void Open(int count)
        {
            var watch = new Stopwatch();
            for (int opened = 0; opened < count;)
            {
                ulong h = WorldHash.Mix64(((ulong)(uint)Seed << 32) ^ (ulong)step++ * 0x9E3779B97F4A7C15UL);
                bool fromPiece = pieceDoors.Count > 0 && (int)(h % 100) < exitPercent;
                List<GrowthDoorRef> list = fromPiece ? pieceDoors : skeletonDoors;
                if (list.Count == 0) list = pieceDoors.Count > 0 ? pieceDoors : skeletonDoors;
                if (list.Count == 0) return;

                int index = (int)((h >> 20) % (ulong)list.Count);
                GrowthDoorRef door = list[index];
                list[index] = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);

                StructureCell cell = door.Resolve(Engine);
                int portal = cell.IndexOfSlot(door.Slot);
                if (!Engine.IsUnresolved(cell.Portals[portal])) continue;

                int before = Engine.Ledger.Pieces.Count;
                int collections = GC.CollectionCount(0);
                watch.Restart();
                LedgerEntry entry;
                try
                {
                    entry = Engine.Open(cell, portal);
                }
                catch (Exception exception)
                {
                    Exceptions.Add($"{door}: {exception.GetType().Name}: {exception.Message}");
                    continue;
                }

                watch.Stop();

                // Denenen kapı ya açılabilir (arkasında hücre) ya da kilitli olmalı; başkası "açılmıyor" kalır.
                StructureCell now = door.Resolve(Engine);
                int nowPortal = now.IndexOfSlot(door.Slot);
                CellPortal after = now.Portals[nowPortal];
                bool opens = Source.TryGetLinkedCell(Seed, now, nowPortal, out _);
                if (entry == null || Engine.IsUnresolved(after) || (!opens && !Engine.IsLocked(after, out _)))
                {
                    Stuck.Add($"{door}: {(entry == null ? "karar yok" : Engine.LastDecision)}");
                    if (entry == null) continue;
                }

                Milliseconds.Add(watch.Elapsed.TotalMilliseconds);
                HadCollection.Add(GC.CollectionCount(0) != collections);
                ApplyMilliseconds.Add(Engine.LastApplyMilliseconds);
                ContextMilliseconds.Add(Engine.LastContextMilliseconds);
                Decisions.Add((door, entry));
                if (RecordContext) Context.Add(new GrowthContextSnapshot(Engine));
                opened++;
                for (int p = before; p < Engine.Ledger.Pieces.Count; p++)
                {
                    foreach (StructureCell grown in Engine.Ledger.Pieces[p].Cells) AddDoors(grown, true);
                }
            }
        }

        private void AddDoors(StructureCell cell, bool isPiece)
        {
            for (int p = 0; p < cell.Portals.Count; p++)
            {
                CellPortal portal = cell.Portals[p];
                if (!Engine.IsUnresolved(portal) || !GrowthEngine.CanGrow(portal)) continue;

                (isPiece ? pieceDoors : skeletonDoors).Add(new GrowthDoorRef(isPiece ? null : cell, cell.Id, portal.Slot));
            }
        }
    }
}
