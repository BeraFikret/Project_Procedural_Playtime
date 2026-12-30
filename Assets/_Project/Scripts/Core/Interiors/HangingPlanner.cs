using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Ucu açık şaftın asılı küplerini yerleştirir (DESIGN.md bölüm 19): saf fonksiyon (seed, şaft, bant özetleri). Küpler
    /// iç dolgudan ÖNCE yerleşir; bant planı onları engel sayar (InteriorBandSpec.Obstacles), bu yüzden çakışma olmaz.
    /// <para>
    /// Şaft, en üst kapının AboveMeters üstünden aşağı SlotMeters'lık dilimlere bölünür. Her dilim kendi hash'iyle bir aday
    /// çeker (olasılık, ölçü, merkezinin dilimdeki yüksekliği, dönüş, varyasyon, yatay konum). Aday rampanın iç kenarına,
    /// bağlantı köprülerine ve hub'lara (yalnızca bant özetinden, plan gerekmez) uzaksa geçer. Yakın dilimlerin (küp boyu +
    /// SpacingMeters içindekiler) iki adayı SpacingMeters'tan yakınsa hash'i küçük olan düşer; öteki düşse bile (karar
    /// yalnızca iki adaya bakar). Böylece kalan iki küp hiç yakın olmaz ve sonuç üretim sırasından bağımsızdır. Bütün kararlar tamsayı (1/16 m); bant çerçevesine dönüş StructureUnits.EdgeNormalQ16.
    /// </para>
    /// </summary>
    public static class HangingPlanner
    {
        // Her karar kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private const int DrawSlot = 300000;
        private const int DrawChance = 1;
        private const int DrawSize = 2;
        private const int DrawHeight = 3;
        private const int DrawTurns = 4;
        private const int DrawVariant = 5;
        private const int DrawPlace = 10;

        /// <summary>Bant parçalarının bant sınırının dışına taşabileceği pay (korkuluk, plaka altı): 4 m.</summary>
        public const int BandOverhang = 64;

        /// <summary>Dönüş yuvarlaması için ek pay (1/16 m).</summary>
        private const int RotationSlack = 2;

        /// <param name="shaftHash">Şaftın iç dolgu hash'i (ShaftInterior).</param>
        /// <param name="topDoorY">En üst kapının (sahanlığın) yüksekliği; bantlar da buradan başlar.</param>
        /// <param name="lowestDoorY">En alt kapının (sahanlığın) yüksekliği.</param>
        public static HangingSite[] Plan(HangingRule rule, ulong shaftHash, ShaftSpec spec, int topDoorY, int lowestDoorY,
            IReadOnlyList<InteriorBandSpec> bands, int bandHeight)
        {
            if (rule == null || !rule.Enabled) return new HangingSite[0];

            int rangeTop = topDoorY + rule.AboveMeters * StructureUnits.PerMeter;
            int rangeBottom = lowestDoorY - rule.BelowMeters * StructureUnits.PerMeter;
            int slot = rule.SlotMeters * StructureUnits.PerMeter;
            int count = Math.Max(0, (rangeTop - rangeBottom + slot - 1) / slot);
            var candidates = new HangingSite?[count];
            var priority = new ulong[count];
            int largest = 0;
            for (int j = 0; j < count; j++)
            {
                ulong h = SiteRandom.Draw(shaftHash, DrawSlot + j);
                priority[j] = h;
                candidates[j] = TryCandidate(rule, h, j, spec, Math.Max(rangeBottom, rangeTop - (j + 1) * slot), rangeTop - j * slot,
                    rangeBottom, rangeTop, topDoorY, bands, bandHeight);
                if (candidates[j] != null) largest = Math.Max(largest, candidates[j].Value.Size);
            }

            // Merkezleri dilimlerindedir: bu kadar dilim ötedeki iki küp hiç yakın olamaz.
            long spacing = (long)rule.SpacingMeters * StructureUnits.PerMeter;
            int reach = (int)((largest + spacing + slot - 1) / slot) + 1;
            var result = new List<HangingSite>();
            for (int j = 0; j < count; j++)
            {
                if (candidates[j] == null) continue;

                HangingSite site = candidates[j].Value;
                bool keep = true;
                for (int n = Math.Max(0, j - reach); n <= Math.Min(count - 1, j + reach) && keep; n++)
                {
                    if (n == j || candidates[n] == null) continue;
                    if (GapSquared(site, candidates[n].Value) >= spacing * spacing) continue;

                    // Yakın iki adaydan hash'i büyük olan kalır (eşitse üstteki).
                    keep = priority[j] > priority[n] || (priority[j] == priority[n] && j < n);
                }

                if (keep) result.Add(site);
            }

            return result.ToArray();
        }

        /// <summary>İki küp arasındaki en kısa uzaklığın karesi (eksenlere hizalı kutular, 1/16 m).</summary>
        public static long GapSquared(in HangingSite a, in HangingSite b)
        {
            long dx = Math.Max(0L, Math.Abs((long)a.X - b.X) - a.Half - b.Half);
            long dz = Math.Max(0L, Math.Abs((long)a.Z - b.Z) - a.Half - b.Half);
            long dy = Math.Max(0L, Math.Max((long)a.Y - b.Top, (long)b.Y - a.Top));
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>Küp, bant çerçevesinde pay kadar büyütülmüş kutu olarak (dönmüş karenin sınır kutusu).</summary>
        public static InteriorObstacle ToBandFrame(in HangingSite site, in InteriorBandSpec band, int clearance)
        {
            long c = band.GetAxisCosQ16(), s = band.GetAxisSinQ16();
            int x = (int)((site.X * c + site.Z * s) >> 16);
            int z = (int)((-site.X * s + site.Z * c) >> 16);
            int half = (int)((site.Half * (Math.Abs(c) + Math.Abs(s)) + 65535) >> 16) + RotationSlack + clearance;
            return new InteriorObstacle(x - half, x + half, z - half, z + half, site.Y - clearance, site.Top + clearance);
        }

        /// <summary>Bandın parçalarının (taşma payıyla) dikey aralığı küpe (payıyla) değiyor mu?</summary>
        public static bool TouchesBand(in HangingSite site, in InteriorBandSpec band, int clearance) =>
            site.Y - clearance < band.Top + BandOverhang && band.Bottom - BandOverhang < site.Top + clearance;

        // Dilimin adayı: olasılık bandın dolgusuna bakar; ölçü, yükseklik, dönüş ve yatay konum hash'ten. Rampaya, bağlantı
        // köprülerine ve hub'lara uzak değilse (Attempts denemede) dilim boş.
        private static HangingSite? TryCandidate(HangingRule rule, ulong h, int j, ShaftSpec spec, int bottom, int top, int rangeBottom,
            int rangeTop, int topDoorY, IReadOnlyList<InteriorBandSpec> bands, int bandHeight)
        {
            int middle = (bottom + top) / 2;
            int band = WorldMath.FloorDiv(topDoorY - middle, bandHeight);
            bool full = band >= 0 && band < bands.Count && bands[band].HasConnector && bands[band].GetLevel() >= rule.FullLevel;
            int chance = full ? rule.FullChancePercent : rule.SparseChancePercent;
            if (SiteRandom.Pick(h, DrawChance, 100) >= chance) return null;

            int grid = Math.Max(1, rule.GridUnits);
            int diameter = spec.Form == ShaftForm.Polygon ? 2 * spec.Radius : 2 * Math.Min(spec.HalfWidth, spec.HalfDepth);
            long baseSize = (long)diameter * rule.SizePerMille / 1000;
            int variation = SiteRandom.Pick(h, DrawSize, 2 * rule.VariationPercent + 1) - rule.VariationPercent;
            int size = (int)(baseSize * (100 + variation) / 100 / grid * grid);
            if (size < grid) return null;

            // Merkez dilimin içinde; küp bütünüyle izinli aralıkta kalır.
            int half = size / 2;
            int low = Math.Max(bottom, rangeBottom + half), high = Math.Min(top - 1, rangeTop - size + half);
            low = -WorldMath.FloorDiv(-low, grid) * grid;
            if (high < low) return null;

            int y = low + grid * SiteRandom.Pick(h, DrawHeight, (high - low) / grid + 1) - half;
            int turns = SiteRandom.Pick(h, DrawTurns, 4);
            int variant = SiteRandom.Pick(h, DrawVariant, Math.Max(1, rule.Variants));
            int ramp = spec.RampWidth + rule.RampClearanceMeters * StructureUnits.PerMeter;
            int clearance = rule.CatwalkClearanceMeters * StructureUnits.PerMeter;
            bool round = spec.Form == ShaftForm.Polygon;
            long radius = round ? (((long)spec.Radius * StructureUnits.CosQ16(spec.Sides)) >> 16) - ramp : 0;
            int limitX = round ? (int)radius - half : spec.HalfWidth - ramp - half;
            int limitZ = round ? (int)radius - half : spec.HalfDepth - ramp - half;
            if (limitX < 0 || limitZ < 0) return null;

            for (int k = 0; k < rule.Attempts; k++)
            {
                ulong place = SiteRandom.Draw(h, DrawPlace + k);
                int x = -limitX / grid * grid + grid * SiteRandom.Pick(place, 1, 2 * (limitX / grid) + 1);
                int z = -limitZ / grid * grid + grid * SiteRandom.Pick(place, 2, 2 * (limitZ / grid) + 1);
                if (round)
                {
                    long cx = Math.Abs((long)x) + half, cz = Math.Abs((long)z) + half;
                    if (cx * cx + cz * cz > radius * radius) continue;
                }

                var site = new HangingSite(j, x, y, z, size, turns, variant);
                if (ClearOfWalkways(site, bands, topDoorY, bandHeight, clearance)) return site;
            }

            return null;
        }

        // Bağlantı köprüsü, hub ve kule (bant özetinden, plansız) küpün payına girmiyor mu?
        private static bool ClearOfWalkways(in HangingSite site, IReadOnlyList<InteriorBandSpec> bands, int topDoorY, int bandHeight, int clearance)
        {
            int first = Math.Max(0, WorldMath.FloorDiv(topDoorY - (site.Top + clearance + BandOverhang), bandHeight));
            int last = Math.Min(bands.Count - 1, WorldMath.FloorDiv(topDoorY - (site.Y - clearance - BandOverhang), bandHeight));
            for (int b = first; b <= last; b++)
            {
                InteriorBandSpec band = bands[b];
                if (!band.HasContent || !TouchesBand(site, band, clearance)) continue;

                InteriorObstacle box = ToBandFrame(site, band, clearance);
                if (band.TowerHalf > 0)
                {
                    int t = band.TowerHalf;
                    if (box.Blocks(new InteriorPiece(InteriorPieceKind.Tower, -t, t, -t, t, band.TowerBottom, band.TowerTop, 0, -1))) return false;
                }

                if (!band.HasConnector) continue;

                int outer = InteriorPlanner.HubOuter(band);
                int y = band.LandingY;
                int half = InteriorPlanner.ConnectorWidth / 2;
                if (box.Blocks(new InteriorPiece(InteriorPieceKind.Connector, outer, band.LandingX, -half, half, y, y, 2, -1))) return false;
                if (box.Blocks(new InteriorPiece(InteriorPieceKind.Deck, outer - InteriorPlanner.HubDepth, outer,
                        -InteriorPlanner.HubHalf, InteriorPlanner.HubHalf, y, y, 2, 0))) return false;
            }

            return true;
        }
    }
}
