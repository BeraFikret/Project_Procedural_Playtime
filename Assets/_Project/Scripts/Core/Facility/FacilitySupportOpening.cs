using ProjectProceduralPlaytime.Core.Interiors;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Ucu açık taşıyıcı ayağın verisi (DESIGN.md bölüm 19, "Ucu açık şaft"). Taban ve kapak yoktur: boru en üst kapının
    /// TopExtensionMeters üstüne, en alt kapının BottomExtensionMeters altına çıplak duvar olarak uzar.
    /// <para>
    /// Sonsuz düşüş: en alt kapının (D) WrapDepthMeters altına inen oyuncu fark edilmeden WrapStepMeters yukarı taşınır;
    /// bu WrapRepeats kez olur, sonra yeniden o derinliğe inen oyuncu en üst kapının TopStartMeters üstüne taşınır ve ayağın
    /// içinden yeniden düşer (GEÇİCİ; ileride ölüm). Düşme hızı en çok MaxFallSpeed m/sn.
    /// </para>
    /// <para>
    /// Sis: ayağın içinde D-FogFromMeters'ın altında sis yumuşakça yaklaşır; D-FogFullMeters'ta bitişi FogNearEndMeters
    /// (başlangıcı bitişin yarısı), daha aşağıda sabit. Normal sis ViewMeters'ta biter. Hanging: asılı küpler.
    /// Tepeye taşınma karesinde sis iki yanda da TopFogEndMeters'tadır: ne en üst kapı (ve üstündeki lambalar, küpler) ne de
    /// borunun üst ucu görünür; aşağı indikçe açılır.
    /// TopExtensionMeters 0 ise ayak kapaklıdır (eski biçim). Değişmez.
    /// </para>
    /// </summary>
    public sealed class FacilitySupportOpening
    {
        public FacilitySupportOpening(int topExtensionMeters, int bottomExtensionMeters, int wrapDepthMeters, int wrapStepMeters,
            int wrapRepeats, int viewMeters, int maxFallSpeed, int fogFromMeters, int fogFullMeters, int fogNearEndMeters,
            HangingRule hanging, int topStartMeters = 404, int topFogEndMeters = 190)
        {
            TopStartMeters = topStartMeters;
            TopFogEndMeters = topFogEndMeters;
            TopExtensionMeters = topExtensionMeters;
            BottomExtensionMeters = bottomExtensionMeters;
            WrapDepthMeters = wrapDepthMeters;
            WrapStepMeters = wrapStepMeters;
            WrapRepeats = wrapRepeats;
            ViewMeters = viewMeters;
            MaxFallSpeed = maxFallSpeed;
            FogFromMeters = fogFromMeters;
            FogFullMeters = fogFullMeters;
            FogNearEndMeters = fogNearEndMeters;
            Hanging = hanging ?? HangingRule.None;
        }

        public int TopExtensionMeters { get; }
        public int BottomExtensionMeters { get; }

        /// <summary>En alt kapının bu kadar altında taşınma (ya da bitiş) olur (m).</summary>
        public int WrapDepthMeters { get; }

        /// <summary>Taşınma adımı (m; 32'nin katı, chunk ızgarası bozulmasın).</summary>
        public int WrapStepMeters { get; }

        /// <summary>Kaç taşınmadan sonra düşüş tepeden sürer (GEÇİCİ; ileride ölüm).</summary>
        public int WrapRepeats { get; }

        /// <summary>Normal görüş: sisin bittiği yer (ChunkStreamer3D.farRangeMeters). Yalnızca denetim için.</summary>
        public int ViewMeters { get; }

        public int MaxFallSpeed { get; }

        /// <summary>Sis en alt kapının bu kadar altında yaklaşmaya başlar (m).</summary>
        public int FogFromMeters { get; }

        /// <summary>Sis en alt kapının bu kadar altında en yakındır, daha aşağıda sabit (m).</summary>
        public int FogFullMeters { get; }

        /// <summary>Yaklaşmış sisin bitişi (m).</summary>
        public int FogNearEndMeters { get; }

        /// <summary>Tepeden sürerken başlangıç: en üst kapının bu kadar üstü (m).</summary>
        public int TopStartMeters { get; }

        /// <summary>Tepeye taşınma karesinde sisin bitişi (m).</summary>
        public int TopFogEndMeters { get; }

        public HangingRule Hanging { get; }

        public bool IsOpen => TopExtensionMeters > 0 && BottomExtensionMeters > 0;

        /// <summary>Taşınma sonrası derinlik (en alt kapının altında, m).</summary>
        public int WrapTargetMeters => WrapDepthMeters - WrapStepMeters;

        /// <summary>
        /// Taşınma sonrası yerden yaklaşmış sisin içinde görülebilen en yüksek nokta (en alt kapının altında, m): bunun
        /// üstünde (kapıya doğru) bir şey olmalı ki görüşe girmesin; küpler en çok bu kadar inebilir.
        /// </summary>
        public int WrapClearMeters => WrapTargetMeters - FogNearEndMeters;

        /// <summary>Başlangıç verisi.</summary>
        public static FacilitySupportOpening Default { get; } =
            new FacilitySupportOpening(600, 1200, 500, 96, 4, 512, 60, 100, 400, 330, HangingRule.Default);

        /// <summary>Kapaklı (eski) ayak.</summary>
        public static FacilitySupportOpening Closed { get; } =
            new FacilitySupportOpening(0, 0, 0, 0, 0, 512, 60, 100, 400, 330, HangingRule.None);
    }
}
