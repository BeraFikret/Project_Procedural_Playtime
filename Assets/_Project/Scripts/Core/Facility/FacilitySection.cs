using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesisin yandan kesiti (DESIGN.md bölüm 18, docs/hedef/hedef_kesit.png biçiminde): beyaz zemin, her parça alanının
    /// renginde çerçeve ve açık, yarı saydam dolgu (üst üste binenler koyulaşır), merdiven ve şaftlar koyu dolgu,
    /// açılmamış bağlantı kapıları siyah nokta; taşıyıcı ayak açık gri, koyu çerçeveli ve rampa zikzaklı (DESIGN.md bölüm 19),
    /// büyük galeriler kalın çerçeveli. Güneyden bakışta yatay eksen doğu (X), batıdan bakışta güney (-Z);
    /// dikey eksen yükseklik. Yalnızca pikseller (satır 0 = üst); PNG'ye Editor ya da araç çevirir.
    /// </summary>
    public static class FacilitySection
    {
        private const int Margin = 30;
        private const int LegendHeight = 120;
        private const int MaxPixels = 4000;
        private const int Background = 0xFFFFFF;
        private const int Ink = 0x000000;
        private const int LegFill = 0xE0E0E0;
        private const int LegFrame = 0x404040;
        private const int LegLine = 0x808080;

        /// <summary>Kesit (south: güneyden, değilse batıdan bakış).</summary>
        public static FacilityMapImage Render(WorldLedger ledger, string title, bool south, double metersPerPixel = 0.3)
        {
            FacilityState state = ledger.Facility;
            var order = new List<GrowthPiece>();
            double minH = double.MaxValue, maxH = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!state.TryGetPiece(piece.Index, out _)) continue;

                order.Add(piece);
                Aabb b = piece.Bounds;
                minH = Math.Min(minH, H(b.Min, b.Max, south, true));
                maxH = Math.Max(maxH, H(b.Min, b.Max, south, false));
                minY = Math.Min(minY, b.Min.Y);
                maxY = Math.Max(maxY, b.Max.Y);
            }

            if (order.Count == 0) return new FacilityMapImage(64, 64, 0.0, 0);

            // Uzaktan yakına (yakındakinin çerçevesi üstte kalır).
            order.Sort((a, b) =>
            {
                double da = south ? a.Bounds.Max.Z : a.Bounds.Max.X, db = south ? b.Bounds.Max.Z : b.Bounds.Max.X;
                return da != db ? db.CompareTo(da) : a.Index.CompareTo(b.Index);
            });

            double scale = metersPerPixel;
            while ((maxH - minH) / scale > MaxPixels || (maxY - minY) / scale > MaxPixels) scale *= 1.5;

            int width = (int)Math.Ceiling((maxH - minH) / scale) + 2 * Margin;
            int height = (int)Math.Ceiling((maxY - minY) / scale) + 2 * Margin + LegendHeight;
            var image = new FacilityMapImage(Math.Max(width, 1300), height, minY, order.Count);
            image.Fill(0, 0, image.Width, image.Height, Background);
            int Px(double h) => Margin + (int)Math.Floor((h - minH) / scale);
            int Py(double y) => LegendHeight + Margin + (int)Math.Floor((maxY - y) / scale);
            int line = scale <= 0.35 ? 2 : 1;

            foreach (GrowthPiece piece in order)
            {
                state.TryGetPiece(piece.Index, out FacilityPieceInfo info);
                state.TryGetSector(info.Sector, out FacilitySector sector);
                int color = sector?.Area?.ColorRgb ?? 0x808080;
                bool shaft = info.Kind == FacilityPieceKind.Stair;
                if (info.Kind == FacilityPieceKind.SupportShaft && piece.Shape is FacilitySupportShape leg)
                {
                    DrawLeg(image, piece.Boxes[0], leg.Layout, south, line, Px, Py);
                    continue;
                }

                int frame = info.Kind == FacilityPieceKind.Gallery ? line + 1 : line;
                foreach (Aabb box in piece.Boxes)
                {
                    int x0 = Px(H(box.Min, box.Max, south, true)), x1 = Px(H(box.Min, box.Max, south, false));
                    int y0 = Py(box.Max.Y), y1 = Py(box.Min.Y);
                    image.Blend(x0, y0, x1, y1, color, shaft ? 450 : 160);
                    image.Frame(x0, y0, x1, y1, color, frame);
                }
            }

            // Açılmamış bağlantı kapıları (sektör bağlantısı, dikey bağlantı, sektör girişi).
            int dots = 0;
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                for (int s = 0; s < piece.Sockets.Length; s++)
                {
                    if (s == piece.Entry.EntrySocket) continue;

                    GrowthSocket socket = piece.Sockets[s];
                    if (ledger.TryGetEntry(socket.Id, out _) || !state.TryGetDoor(socket.Id, out FacilityDoor door)) continue;
                    if (door.Role != DoorRole.SectorLink && door.Role != DoorRole.LinkStair && door.Role != DoorRole.SectorEntrance &&
                        door.Role != DoorRole.SupportDoor)
                    {
                        continue;
                    }

                    double y = StructureUnits.ToMeters(socket.Y) + 1.0;
                    var p = new Vec3(socket.X, y, socket.Z);
                    image.Disc(Px(H(p, p, south, true)), Py(y), line + 2, Ink);
                    dots++;
                }
            }

            // Açıklama: alanlar, başlık, ölçek.
            int lx = 14, ly = 12;
            image.Fill(lx, ly, lx + 16, ly + 14, LegFrame);
            image.Text(lx + 24, ly, "TASIYICI AYAK", 0x202020, 2);
            ly += 18;
            foreach (FacilityArea area in state.Catalog.Areas)
            {
                image.Fill(lx, ly, lx + 16, ly + 14, area.ColorRgb);
                image.Text(lx + 24, ly, area.Name.ToUpperInvariant(), 0x202020, 2);
                ly += 18;
            }

            int tx = 360;
            image.Text(tx, 12, title, 0x202020, 2);
            image.Text(tx, 32, $"{(south ? "GUNEYDEN" : "BATIDAN")} KESIT, {order.Count} PARCA, {dots} ACILMAMIS BAGLANTI KAPISI", 0x202020, 2);
            int bar = (int)Math.Round(50.0 / scale);
            image.Fill(tx, 60, tx + bar, 64, 0x202020);
            image.Text(tx, 70, $"50 M (1 PIKSEL = {scale:0.##} M), KATLAR 8 M", 0x202020, 2);
            return image;
        }

        // Taşıyıcı ayak: açık gri dolgu, koyu çerçeve; rampanın yandan görünüşü yarım aralıkta bir yatay geçen zikzak.
        private static void DrawLeg(FacilityMapImage image, in Aabb box, FacilitySupportLayout layout, bool south, int line,
            Func<double, int> px, Func<double, int> py)
        {
            int x0 = px(H(box.Min, box.Max, south, true)), x1 = px(H(box.Min, box.Max, south, false));
            int y0 = py(box.Max.Y), y1 = py(box.Min.Y);
            image.Fill(x0, y0, x1, y1, LegFill);
            image.Frame(x0, y0, x1, y1, LegFrame, line + 1);
            double step = layout.IntervalMeters / 2.0;
            int inset = Math.Max(3, (x1 - x0) / 60);
            bool right = true;
            for (double y = box.Max.Y - 1.0; y - step > box.Min.Y; y -= step)
            {
                int a = py(y), b = py(y - step);
                image.Line(right ? x0 + inset : x1 - inset, a, right ? x1 - inset : x0 + inset, b, LegLine);
                if (line > 1) image.Line(right ? x0 + inset : x1 - inset, a + 1, right ? x1 - inset : x0 + inset, b + 1, LegLine);
                right = !right;
            }
        }

        // Yatay eksen: güneyden X, batıdan -Z (sağ taraf güney).
        private static double H(in Vec3 min, in Vec3 max, bool south, bool low) =>
            south ? (low ? min.X : max.X) : (low ? -max.Z : -min.Z);
    }
}
