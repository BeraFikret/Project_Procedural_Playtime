namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Taşıyıcı ayağın bir boyu (veri): iç çap (metre), kenar sayısı (4'ün katı: kapılar dört ana yöne bakar) ve iki
    /// kapı arası dikey aralık (metre, 8 m'lik kat ızgarasının katı). Değişmez.
    /// </summary>
    public sealed class FacilitySupportSize
    {
        public FacilitySupportSize(int diameterMeters, int sides, int intervalMeters)
        {
            DiameterMeters = diameterMeters;
            Sides = sides;
            IntervalMeters = intervalMeters;
        }

        public int DiameterMeters { get; }
        public int Sides { get; }
        public int IntervalMeters { get; }

        public override string ToString() => $"Ø{DiameterMeters} ({Sides} kenar, {IntervalMeters} m)";
    }
}
