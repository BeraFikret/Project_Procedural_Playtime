using ProjectProceduralPlaytime.Core.Hashing;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Geçerken titreyen lambalar (DESIGN.md bölüm 24): takipçi bir lambanın yanından ilk kez geçince alanın şansıyla en
    /// yakın 1-2 lamba kısaca titrer. İz sayılmaz, iz saatini kullanmaz. Her takipçinin kendi defteri vardır.
    /// </summary>
    internal sealed class StalkerPassing
    {
        // Son geçilen lambalar; taşan en eskisi unutulur.
        private const int Memory = 64;
        private const float MoveStep = 0.5f;

        private readonly StalkerBrain brain;
        private readonly StalkerSettings settings;
        private readonly TraceClock clock;
        private readonly ulong seed;
        private readonly float[] passed = new float[Memory];
        private readonly float[] phases = new float[8], squares = new float[8];
        private int passedCount;
        private ulong counter;
        private float nextAt = float.NegativeInfinity;
        private Vector3 lastAt = new Vector3(0f, float.NegativeInfinity, 0f);

        public StalkerPassing(StalkerBrain brain, StalkerSettings settings, TraceClock clock, ulong seed)
        {
            this.brain = brain;
            this.settings = settings;
            this.clock = clock;
            this.seed = WorldHash.Mix64(seed ^ 0x4C414D42UL);
        }

        /// <summary>Titretme sayısı (testler, hata ayıklama).</summary>
        public int Count { get; private set; }

        public void Tick(KitViewSet kit, float chance)
        {
            if (!brain.IsActive || !brain.IsPlaced || brain.IsPaused || (brain.Position - lastAt).sqrMagnitude < MoveStep * MoveStep) return;

            lastAt = brain.Position;
            if (!kit.IsShown(brain.Cell)) return;

            LampOutage outage = kit.Outage;
            if (outage.IsActive || outage.HasSmall || outage.HasShiver(Time.time)) return;

            int count = kit.CollectNearLamps(brain.Position, settings.PassingRange, phases, squares);
            bool isHit = false;
            for (int i = 0; i < count; i++)
            {
                if (IsPassed(phases[i])) continue;

                // Her lamba için bir kez zar atılır; bekleme süresindeyse de geçilmiş sayılır.
                passed[passedCount++ % Memory] = phases[i];
                isHit |= Unit() < chance;
            }

            if (!isHit || clock.Now < nextAt) return;

            outage.BeginShiver(phases, Mathf.Min(count, Unit() < 0.5f ? 1 : 2), Time.time, Mathf.Lerp(settings.PassingSeconds.x, settings.PassingSeconds.y, Unit()));
            nextAt = clock.Now + settings.PassingGap;
            Count++;
        }

        private bool IsPassed(float phase)
        {
            for (int i = 0; i < passedCount && i < Memory; i++) if (passed[i] == phase) return true;
            return false;
        }

        private float Unit() => (float)WorldHash.ToUnitDouble(WorldHash.Mix64(seed + counter++));
    }
}
