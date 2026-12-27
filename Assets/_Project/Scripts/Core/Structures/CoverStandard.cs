using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Kapı ve vent model standardı (metre). Yerel çerçeve DoorPlacement'ınkidir: orijin zeminde (vent'te açıklığın
    /// altında), açıklığın ortasında, sahibin duvarının DIŞ yüzünde; +X sağ, +Y yukarı, +Z dışarı (sahibin
    /// odasından çıkan yön). Sahibin duvarı -Z'dedir. Çarpışma modelden değil, buradaki kutulardan gelir.
    /// <para>
    /// Kapı: açıklık 1.8 × 2.4. Çerçeve direkleri 0.1 geniş, üst kiriş 0.1 yüksek, dış yüzden 0.1-0.3 içeride (net
    /// geçiş 1.6 × 2.3). Kanatlar 0.9 × 2.4 × 0.1, dış yüzden 0-0.1 içeride; her biri kendi yanına 0.8 kayar.
    /// Vent: açıklık 1 × 1. Çerçeve kenarı 0.06, dış yüzden 0.1-0.3 içeride. Kapak 0.88 × 0.88 × 0.04, dış yüzden
    /// 0.1-0.14 içeride; sağına (+X) kendi genişliği kadar kayar.
    /// </para>
    /// </summary>
    public static class CoverStandard
    {
        public const double DoorWidth = 1.8;
        public const double DoorHeight = 2.4;
        public const double FramePost = 0.1;
        public const double FrameTop = 0.1;
        public const double FrameNear = 0.1;
        public const double FrameFar = 0.3;
        public const double LeafThickness = 0.1;

        public const double VentSize = 1.0;
        public const double VentEdge = 0.06;
        public const double VentCoverNear = 0.1;
        public const double VentCoverFar = 0.14;

        /// <summary>Kanadın (ya da kapağın) açılınca kaydığı yol; açıklığın kenarından öteye taşan kısım budur.</summary>
        public static double Slide(CoverStyle style, double width) =>
            style == CoverStyle.SlidingPair ? width * 0.5 - FramePost
            : style == CoverStyle.SlidingSingle ? width - 2.0 * VentEdge
            : 0.0;

        /// <summary>Açıklığın kenarından yana, kapak açıkken dolu kalması gereken duvar (metre): sol ve sağ.</summary>
        public static void SideClearance(CoverStyle style, double width, out double left, out double right)
        {
            double slide = Slide(style, width);
            left = style == CoverStyle.SlidingPair ? slide : 0.0;
            right = slide;
        }

        /// <summary>
        /// Çerçeve kutuları. mirrored: öbür odanın duvarında (+Z tarafı); wallDepth o duvarın kalınlığıdır.
        /// Duvar 0.1 m'den inceyse çerçeve yoktur.
        /// </summary>
        public static void FrameBoxes(CoverStyle style, double width, double height, double wallDepth, bool mirrored, List<CoverBox> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            double far = Math.Min(FrameFar, wallDepth);
            if (style == CoverStyle.None || far <= FrameNear) return;

            double z0 = mirrored ? FrameNear : -far, z1 = mirrored ? far : -FrameNear;
            double half = width * 0.5;
            double post = style == CoverStyle.SlidingPair ? FramePost : VentEdge;
            double top = style == CoverStyle.SlidingPair ? FrameTop : VentEdge;
            output.Add(new CoverBox(-half, -half + post, 0.0, height, z0, z1));
            output.Add(new CoverBox(half - post, half, 0.0, height, z0, z1));
            output.Add(new CoverBox(-half + post, half - post, height - top, height, z0, z1));
            if (style == CoverStyle.SlidingSingle) output.Add(new CoverBox(-half + post, half - post, 0.0, VentEdge, z0, z1));
        }

        /// <summary>Kanatlar ya da kapak, kapalı halde (açılınca X boyunca LeafShift kadar kayar). İkinci kanat yoksa leftOnly.</summary>
        public static void LeafBoxes(CoverStyle style, double width, double height, List<CoverBox> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            output.Clear();
            double half = width * 0.5;
            if (style == CoverStyle.SlidingPair)
            {
                output.Add(new CoverBox(-half, 0.0, 0.0, height, -LeafThickness, 0.0));
                output.Add(new CoverBox(0.0, half, 0.0, height, -LeafThickness, 0.0));
            }
            else if (style == CoverStyle.SlidingSingle)
            {
                output.Add(new CoverBox(-half + VentEdge, half - VentEdge, VentEdge, height - VentEdge, -VentCoverFar, -VentCoverNear));
            }
        }

        /// <summary>leaf. kanadın açıklık oranına (0 kapalı, 1 açık) göre X kayması.</summary>
        public static double LeafShift(CoverStyle style, double width, int leaf, double openness)
        {
            double slide = Slide(style, width) * openness;
            return style == CoverStyle.SlidingPair && leaf == 0 ? -slide : slide;
        }

        /// <summary>Kapak açıkken geçilebilen net açıklık (metre).</summary>
        public static void ClearOpening(CoverStyle style, double width, double height, out double clearWidth, out double clearHeight)
        {
            double post = style == CoverStyle.SlidingPair ? FramePost : style == CoverStyle.SlidingSingle ? VentEdge : 0.0;
            double top = style == CoverStyle.SlidingPair ? FrameTop : post;
            double bottom = style == CoverStyle.SlidingSingle ? VentEdge : 0.0;
            clearWidth = width - 2.0 * post;
            clearHeight = height - top - bottom;
        }
    }
}
