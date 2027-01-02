using ProjectProceduralPlaytime.Core.Hashing;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Gerilim yöneticisi (DESIGN.md bölüm 24): 0-100 gerilim izin zamanını ve türünü seçer. Alanın süre sınırı,
    /// alana girişteki sessizlik ve "aynı tür art arda iki kez olmaz" kuralı buradadır.
    /// </summary>
    internal sealed class StalkerTension
    {
        private const int Kinds = (int)StalkerTraceKind.None;

        private readonly StalkerSettings settings;
        private readonly TraceClock clock;
        private readonly ulong seed;
        private readonly StalkerTraceKind[] order = new StalkerTraceKind[Kinds];
        private readonly float[] scores = new float[Kinds];
        private ulong counter;
        private float enteredAt, draw, alone, knownLast = float.NegativeInfinity;
        private bool hasRow, wasEvent;
        private StalkerAreaData row;

        public StalkerTension(StalkerSettings settings, TraceClock clock, ulong seed)
        {
            this.settings = settings;
            this.clock = clock;
            this.seed = WorldHash.Mix64(seed ^ 0x47455249UL);
            enteredAt = clock.Now;
            draw = Unit();
        }

        public float Value { get; private set; }
        public string Area { get; private set; }
        public StalkerTraceKind Last { get; private set; } = StalkerTraceKind.None;

        /// <summary>Bu alanda elektrik olayına yaklaşılır mı?</summary>
        public bool FollowsEvents => hasRow && row.PowerEvent;

        public bool Allows(StalkerTraceKind kind) => hasRow && row.Allows(kind);

        /// <summary>Oyuncunun alanının satırı; yoksa false (takipçi yok).</summary>
        public bool TryGetRow(out StalkerAreaData current)
        {
            current = row;
            return hasRow;
        }

        /// <summary>Alana girileli geçen süre.</summary>
        public float SecondsInArea => clock.Now - enteredAt;

        /// <summary>Son izden beri istenen ara: gerilim arttıkça en kısaya iner, hep alanın sınırları içindedir.</summary>
        public float WantedGap => hasRow ? Mathf.Lerp(row.Seconds.y, row.Seconds.x, Mathf.Clamp01(Value / 100f * 0.7f + draw * 0.5f)) : float.PositiveInfinity;

        public bool IsDue => hasRow && SecondsInArea >= row.QuietSeconds && clock.Now - clock.LastAt >= WantedGap;

        public void Tick(float deltaTime, string area, int access, bool isEvent)
        {
            if (area != Area)
            {
                Area = area;
                enteredAt = clock.Now;
                hasRow = area != null && settings.TryGetArea(area, out row);
            }

            clock.MinimumGap = hasRow ? row.Seconds.x : 0f;
            if (clock.LastAt != knownLast)
            {
                // Başka bir olay da (KitPropEvents) saati kurmuş olabilir.
                knownLast = clock.LastAt;
                Value = Mathf.Max(0f, Value - settings.TraceRelief);
                alone = 0f;
                draw = Unit();
            }

            if (isEvent && !wasEvent) Value += settings.EventTension;
            wasEvent = isEvent;
            alone += deltaTime;
            Vector3 rate = settings.TensionPerSecond;
            Value = Mathf.Clamp(Value + (rate.x + rate.y * access + rate.z * alone / 60f) * deltaTime, 0f, 100f);
        }

        /// <summary>Denenecek türler, istek sırasıyla; son tür ve alanda yasak olanlar hiç girmez. Sayısını döner.</summary>
        public int Pick(out StalkerTraceKind[] kinds)
        {
            kinds = order;
            int count = 0;
            float t = Value / 100f;
            for (int i = 0; i < Kinds; i++)
            {
                var kind = (StalkerTraceKind)i;
                if (!hasRow || !row.Allows(kind) || kind == Last) continue;

                // Gerilim düşükken hafif izler (lamba, eşya), yükselince kapı ve yer değiştirme öne geçer.
                bool isStrong = kind == StalkerTraceKind.Door || kind == StalkerTraceKind.Move;
                float score = (isStrong ? Mathf.Lerp(0.5f, 1.5f, t) : Mathf.Lerp(1.2f, 0.8f, t)) * (0.3f + Unit());
                int at = count++;
                while (at > 0 && scores[at - 1] < score)
                {
                    scores[at] = scores[at - 1];
                    order[at] = order[at - 1];
                    at--;
                }

                scores[at] = score;
                order[at] = kind;
            }

            return count;
        }

        public void OnTrace(StalkerTraceKind kind)
        {
            Last = kind;
            clock.Mark();
        }

        private float Unit() => (float)WorldHash.ToUnitDouble(WorldHash.Mix64(seed + counter++));
    }
}
