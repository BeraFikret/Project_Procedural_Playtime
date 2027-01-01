using System;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Interiors;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te ucu açık taşıyıcı ayağın verisi (Inspector; DESIGN.md bölüm 19): uzantılar, sonsuz düşüş ve asılı
    /// küpler. Core karşılığı FacilitySupportOpening + HangingRule. Uzantılar 0 ise ayak kapaklıdır (eski biçim).
    /// </summary>
    [Serializable]
    public sealed class SupportOpeningData
    {
        [Tooltip("Borunun en üst kapının üstüne uzaması (m); 0 ise kapaklı ayak.")]
        public int topExtensionMeters = 600;
        [Tooltip("Borunun en alt kapının altına uzaması (m).")]
        public int bottomExtensionMeters = 1200;
        [Tooltip("En alt kapının bu kadar altına inen oyuncu yukarı taşınır (m).")]
        public int wrapDepthMeters = 500;
        [Tooltip("Taşıma adımı (m; 32'nin katı).")]
        public int wrapStepMeters = 96;
        [Tooltip("GEÇİCİ: bu kadar taşınmadan sonra düşüş ayağın tepesinden sürer (ileride ölüm).")]
        public int wrapRepeats = 4;
        [Tooltip("GEÇİCİ (ileride ölüm): tepeden sürerken başlangıç, en üst kapının bu kadar üstü (m).")]
        public int topStartMeters = 404;
        [Tooltip("Tepeye taşınma karesinde sisin bitişi (m): ne en üstteki lambalar ne borunun ucu görünmeli.")]
        public int topFogEndMeters = 190;
        [Tooltip("Normal görüş: sisin bittiği yer (m); yalnızca denetim.")]
        public int viewMeters = 512;
        [Tooltip("En yüksek düşme hızı (m/sn).")]
        public int maxFallSpeed = 60;
        [Tooltip("Sis en alt kapının bu kadar altında yaklaşmaya başlar (m).")]
        public int fogFromMeters = 100;
        [Tooltip("Sis en alt kapının bu kadar altında en yakındır, aşağısında sabit (m).")]
        public int fogFullMeters = 400;
        [Tooltip("Yaklaşmış sisin bitişi (m); başlangıcı bunun yarısı.")]
        public int fogNearEndMeters = 330;

        [Header("Asılı küpler")]
        [Tooltip("Küp kenarı, şaft çapının binde kaçı.")]
        public int cubeSizePerMille = 100;
        [Tooltip("Kenarın oynaması (±yüzde).")]
        public int cubeVariationPercent = 20;
        [Tooltip("Ölçü ve konum ızgarası (1/16 m; 4 = 0.25 m).")]
        public int cubeGridUnits = 4;
        [Tooltip("Küplerin en üst kapının üstüne çıkabileceği yer (m).")]
        public int cubeAboveMeters = 60;
        [Tooltip("Küplerin en alt kapının altına inebileceği yer (m); taşınmadan sonra görünmemeli (en çok taşınma sonrası derinlik - yaklaşmış sis = 74).")]
        public int cubeBelowMeters = 60;
        [Tooltip("Dikey dilim (m); merkezi her dilimde en çok bir küp.")]
        public int cubeSlotMeters = 20;
        [Tooltip("Catwalk'ı seyrek ya da boş bantta küp olasılığı (%).")]
        public int cubeSparseChancePercent = 60;
        [Tooltip("Catwalk'ı dolu bantta küp olasılığı (%).")]
        public int cubeFullChancePercent = 25;
        [Tooltip("Bu yoğunluk düzeyi (0-3) ve üstü dolu sayılır.")]
        public int cubeFullLevel = 2;
        public int cubeRampClearanceMeters = 4;
        public int cubeCatwalkClearanceMeters = 3;
        public int cubeSpacingMeters = 12;
        public int cubeAttempts = 8;
        [Tooltip("Varyasyon numarası sayısı (ileride oturacak prefab türü).")]
        public int cubeVariants = 3;

        public FacilitySupportOpening ToOpening() => new FacilitySupportOpening(topExtensionMeters, bottomExtensionMeters, wrapDepthMeters,
            wrapStepMeters, wrapRepeats, viewMeters, maxFallSpeed, fogFromMeters, fogFullMeters, fogNearEndMeters,
            new HangingRule(cubeSizePerMille, cubeVariationPercent, cubeGridUnits, cubeAboveMeters, cubeBelowMeters, cubeSlotMeters,
                cubeSparseChancePercent, cubeFullChancePercent, cubeFullLevel, cubeRampClearanceMeters, cubeCatwalkClearanceMeters,
                cubeSpacingMeters, cubeAttempts, cubeVariants), topStartMeters, topFogEndMeters);

        public static SupportOpeningData From(FacilitySupportOpening o)
        {
            HangingRule h = o.Hanging;
            return new SupportOpeningData
            {
                topExtensionMeters = o.TopExtensionMeters, bottomExtensionMeters = o.BottomExtensionMeters, wrapDepthMeters = o.WrapDepthMeters,
                wrapStepMeters = o.WrapStepMeters, wrapRepeats = o.WrapRepeats, viewMeters = o.ViewMeters, maxFallSpeed = o.MaxFallSpeed,
                fogFromMeters = o.FogFromMeters, fogFullMeters = o.FogFullMeters, fogNearEndMeters = o.FogNearEndMeters,
                topStartMeters = o.TopStartMeters, topFogEndMeters = o.TopFogEndMeters,
                cubeSizePerMille = h.SizePerMille, cubeVariationPercent = h.VariationPercent, cubeGridUnits = h.GridUnits,
                cubeAboveMeters = h.AboveMeters, cubeBelowMeters = h.BelowMeters, cubeSlotMeters = h.SlotMeters,
                cubeSparseChancePercent = h.SparseChancePercent, cubeFullChancePercent = h.FullChancePercent, cubeFullLevel = h.FullLevel,
                cubeRampClearanceMeters = h.RampClearanceMeters, cubeCatwalkClearanceMeters = h.CatwalkClearanceMeters,
                cubeSpacingMeters = h.SpacingMeters, cubeAttempts = h.Attempts, cubeVariants = h.Variants,
            };
        }
    }
}
