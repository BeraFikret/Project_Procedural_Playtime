using System;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Nav;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçilerin tamamı (DESIGN.md bölüm 24): sayısı oyuncunun alanından gelir ve yavaş değişir. Yol ağı ile uzaklık
    /// alanı ortaktır, yalnızca yol aramaları ayrıdır.
    /// </summary>
    internal sealed class StalkerPack
    {
        public const int Most = 3;

        private readonly NavGraph graph;
        private readonly StalkerSettings settings;
        private readonly Func<ulong, bool> isSeen;
        private readonly StalkerBrain[] brains = new StalkerBrain[Most];
        private float countWait;
        private int turn;

        public StalkerPack(NavGraphBuilder nav, StalkerSettings settings, int worldSeed, Func<ulong, bool> isSeen)
        {
            graph = nav.Graph;
            this.settings = settings;
            this.isSeen = isSeen;
            Field = new StalkerField(graph);
            for (int i = 0; i < Most; i++)
            {
                brains[i] = new StalkerBrain(nav, Field, settings, WorldHash.Mix64((ulong)(uint)worldSeed ^ 0x54414B4950UL ^ (ulong)i << 48), isSeen, brains);
            }
        }

        public StalkerField Field { get; }

        public StalkerBrain this[int index] => brains[index];

        /// <summary>Dünyada olan takipçi sayısı.</summary>
        public int Count { get; private set; }

        /// <summary>Bu karede biri hedef seçti (ağır iş): aynı karede iz bırakılmaz.</summary>
        public bool HasChosen { get; private set; }

        /// <summary>wanted: oyuncunun alanının istediği sayı.</summary>
        public void Tick(float deltaTime, StalkerView view, int wanted)
        {
            HasChosen = false;
            Field.Tick(deltaTime, view);
            if (!view.IsPaused) UpdateCount(deltaTime, Mathf.Clamp(wanted, 0, Most));

            // Sıra her karede döner: karede bir takipçi hedef seçer, hiçbiri hep sona kalmaz.
            turn = (turn + 1) % Most;
            for (int i = 0; i < Most; i++)
            {
                StalkerBrain brain = brains[(turn + i) % Most];
                if (!brain.IsActive) continue;

                view.MustWait = HasChosen;
                brain.Tick(deltaTime, view);
                HasChosen |= brain.HasChosen;
            }
        }

        private void UpdateCount(float deltaTime, int wanted)
        {
            countWait -= deltaTime;
            if (Count == wanted || countWait > 0f) return;

            StalkerBrain best = null;
            foreach (StalkerBrain brain in brains)
            {
                if (brain.IsActive == Count < wanted) continue;
                if (Count < wanted)
                {
                    best = brain;
                    break;
                }

                // Fazlası görünmeyen yerde kaybolur; en uzaktaki önce.
                if (brain.IsPlaced && isSeen(brain.Cell)) continue;
                if (best == null || brain.NetDistance > best.NetDistance) best = brain;
            }

            if (best == null) return;
            best.SetActive(Count < wanted);
            Count += Count < wanted ? 1 : -1;
            countWait = settings.CountSeconds;
        }

        /// <summary>Oyuncuya ağ üzerinden en yakın takipçinin uzaklığı; yoksa sonsuz.</summary>
        public float NearestDistance
        {
            get
            {
                float least = float.PositiveInfinity;
                foreach (StalkerBrain brain in brains) if (brain.IsActive && brain.IsPlaced && !brain.IsPaused) least = Mathf.Min(least, brain.NetDistance);
                return least;
            }
        }
    }
}
