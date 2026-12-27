using ProjectProceduralPlaytime.Core.Interiors;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Ucu açık taşıyıcı ayağın verisi (DESIGN.md bölüm 19, "Ucu açık şaft"). Taban ve kapak yoktur: boru en üst kapının
    /// TopExtensionMeters üstüne, en alt kapının BottomExtensionMeters altına çıplak duvar olarak uzar (sis ViewMeters'ta
    /// bittiği için uçlar görünmez). Sonsuz düşüş: en alt kapının WrapDepthMeters altına inen oyuncu fark edilmeden
    /// WrapStepMeters yukarı taşınır; düşme hızı en çok MaxFallSpeed m/sn. ReturnSeconds kesintisiz düşen oyuncu son bastığı
    /// yere döner (GEÇİCİ; ileride ölüm). Hanging: asılı küpler. TopExtensionMeters 0 ise ayak kapaklıdır (eski biçim). Değişmez.
    /// </summary>
    public sealed class FacilitySupportOpening
    {
        public FacilitySupportOpening(int topExtensionMeters, int bottomExtensionMeters, int wrapDepthMeters, int wrapStepMeters,
            int viewMeters, int maxFallSpeed, int returnSeconds, HangingRule hanging)
        {
            TopExtensionMeters = topExtensionMeters;
            BottomExtensionMeters = bottomExtensionMeters;
            WrapDepthMeters = wrapDepthMeters;
            WrapStepMeters = wrapStepMeters;
            ViewMeters = viewMeters;
            MaxFallSpeed = maxFallSpeed;
            ReturnSeconds = returnSeconds;
            Hanging = hanging ?? HangingRule.None;
        }

        public int TopExtensionMeters { get; }
        public int BottomExtensionMeters { get; }
        public int WrapDepthMeters { get; }
        public int WrapStepMeters { get; }

        /// <summary>Görüş (sisin bittiği yer; ChunkStreamer3D.farRangeMeters). Yalnızca denetim için.</summary>
        public int ViewMeters { get; }

        public int MaxFallSpeed { get; }
        public int ReturnSeconds { get; }
        public HangingRule Hanging { get; }

        public bool IsOpen => TopExtensionMeters > 0 && BottomExtensionMeters > 0;

        /// <summary>Taşınma bölgesinden görülebilen en yüksek nokta (en alt kapının altında, metre): görüş içinde başka şey olmamalı.</summary>
        public int WrapVisibleTopMeters => WrapDepthMeters - WrapStepMeters - ViewMeters;

        /// <summary>Başlangıç verisi.</summary>
        public static FacilitySupportOpening Default { get; } = new FacilitySupportOpening(600, 1200, 640, 64, 512, 60, 10, HangingRule.Default);

        /// <summary>Kapaklı (eski) ayak.</summary>
        public static FacilitySupportOpening Closed { get; } = new FacilitySupportOpening(0, 0, 0, 0, 512, 60, 10, HangingRule.None);
    }
}
