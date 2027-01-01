using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesisin kat kat üstten haritası (DESIGN.md bölüm 18, "Yerleşim Haritası Çıkar"): alan rengiyle dolgu; koridor
    /// koyu, oda açık, iniş (hol, merdiven, şaft) çizgili, kontrol noktası kırmızı, sektörler arası bağlantı gri;
    /// sektör kutusu ince çerçeve; taşıyıcı ayak (DESIGN.md bölüm 19) kestiği her katta koyu gri daire. Ölçek çubuğu ve açıklama içerir. Yalnızca pikseller (RGBA, satır 0 = kuzey); PNG'ye
    /// Editor çevirir.
    /// </summary>
    public static class FacilityMap
    {
        private const int Margin = 24;
        private const int LegendWidth = 230;
        private const int MaxPixels = 3600;
        private const int Background = 0x1E1E1E;
        private const int LinkColor = 0x8A8A8A;
        private const int CheckpointColor = 0xE02828;
        private const int TextColor = 0xF0F0F0;
        private const int LegColor = 0x4A4A4A;
        private const int LegRamp = 0x8A8A8A;
        private const int LegFrame = 0x2A2A2A;

        /// <summary>Kayıttaki parçaları katlara ayırıp çizer (her kat bir resim, yukarıdan aşağı).</summary>
        public static List<FacilityMapImage> Render(WorldLedger ledger, string title, double metersPerPixel = 0.5)
        {
            FacilityState state = ledger.Facility;
            var levels = new SortedSet<int>();
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info) || Spans(info.Kind)) continue;

                levels.Add(LevelOf(piece));
            }

            var images = new List<FacilityMapImage>();
            var ordered = new List<int>(levels);
            ordered.Reverse();
            foreach (int level in ordered) images.Add(RenderLevel(ledger, title, level, metersPerPixel));
            return images;
        }

        // Kat: parçanın zemini (desimetre, kök çerçeve).
        private static int LevelOf(GrowthPiece piece) => (int)Math.Round((piece.Bounds.Min.Y + 0.5) * 10.0);

        private static bool OnLevel(GrowthPiece piece, FacilityPieceInfo info, int level)
        {
            if (!Spans(info.Kind)) return LevelOf(piece) == level;

            double y = level / 10.0 + 0.5;
            return piece.Bounds.Min.Y <= y && piece.Bounds.Max.Y >= y;
        }

        // Birden çok katı kesen parçalar (merdiven, taşıyıcı ayak) kesildikleri her katta çizilir.
        private static bool Spans(FacilityPieceKind kind) => kind == FacilityPieceKind.Stair || kind == FacilityPieceKind.SupportShaft;

        private static FacilityMapImage RenderLevel(WorldLedger ledger, string title, int level, double metersPerPixel)
        {
            FacilityState state = ledger.Facility;
            double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
            int count = 0;
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info) || !OnLevel(piece, info, level)) continue;

                minX = Math.Min(minX, piece.Bounds.Min.X);
                minZ = Math.Min(minZ, piece.Bounds.Min.Z);
                maxX = Math.Max(maxX, piece.Bounds.Max.X);
                maxZ = Math.Max(maxZ, piece.Bounds.Max.Z);
                count++;
            }

            double scale = metersPerPixel;
            while ((maxX - minX) / scale > MaxPixels || (maxZ - minZ) / scale > MaxPixels) scale *= 2.0;

            int mapW = (int)Math.Ceiling((maxX - minX) / scale) + 2 * Margin;
            int mapH = (int)Math.Ceiling((maxZ - minZ) / scale) + 2 * Margin;
            var image = new FacilityMapImage(mapW + LegendWidth, Math.Max(mapH, 360), level / 10.0, count);
            image.Fill(0, 0, image.Width, image.Height, Background);

            int Px(double x) => LegendWidth + Margin + (int)Math.Floor((x - minX) / scale);
            int Pz(double z) => Margin + (int)Math.Floor((maxZ - z) / scale);

            // Sektör kutuları (bu katı içerenler): ince çerçeve.
            double y = level / 10.0 + 0.5;
            foreach (FacilitySector sector in state.Sectors)
            {
                GridBox b = sector.Plan.Box;
                if (b.MinY / 16.0 > y || b.MaxY / 16.0 < y || sector.Area == null) continue;

                Aabb box = WorldBox(ledger, b);
                image.Frame(Px(box.Min.X), Pz(box.Max.Z), Px(box.Max.X), Pz(box.Min.Z), Shade(sector.Area.ColorRgb, 0.45));
            }

            // Önce koridorlar, sonra odalar (kapı yerleri okunur).
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (GrowthPiece piece in ledger.Pieces)
                {
                    if (!state.TryGetPiece(piece.Index, out FacilityPieceInfo info) || !OnLevel(piece, info, level)) continue;

                    bool corridor = IsCorridor(info.Kind);
                    if (corridor != (pass == 0)) continue;

                    // Taşıyıcı ayak: üstten daire (koyu gri, açık halka: rampanın yolu).
                    if (info.Kind == FacilityPieceKind.SupportShaft && piece.Shape is FacilitySupportShape leg)
                    {
                        Aabb b = piece.Boxes[0];
                        int cx = (Px(b.Min.X) + Px(b.Max.X)) / 2, cz = (Pz(b.Min.Z) + Pz(b.Max.Z)) / 2;
                        int r = (int)Math.Round(leg.Layout.DiameterMeters * 0.5 / scale);
                        image.Disc(cx, cz, r + 1, LegFrame);
                        image.Disc(cx, cz, r - 1, LegRamp);
                        image.Disc(cx, cz, Math.Max(1, r - (int)Math.Round(4.0 / scale)), LegColor);
                        continue;
                    }

                    state.TryGetSector(info.Sector, out FacilitySector sector);
                    int area = sector?.Area?.ColorRgb ?? 0xBBBBBB;
                    for (int i = 0; i < piece.Boxes.Length; i++)
                    {
                        Aabb box = piece.Boxes[i];
                        int x0 = Px(box.Min.X), z0 = Pz(box.Max.Z), x1 = Px(box.Max.X), z1 = Pz(box.Min.Z);
                        switch (info.Kind)
                        {
                            case FacilityPieceKind.Link:
                                image.Fill(x0, z0, x1, z1, info.Checkpoint && i == 0 ? CheckpointColor : LinkColor);
                                break;
                            case FacilityPieceKind.Hall:
                            case FacilityPieceKind.Stair:
                                image.Fill(x0, z0, x1, z1, area);
                                image.Stripes(x0, z0, x1, z1, 0x000000);
                                break;
                            default:
                                image.Fill(x0, z0, x1, z1, corridor ? Shade(area, 0.55) : area);
                                break;
                        }

                        image.Frame(x0, z0, x1, z1, corridor ? Shade(area, 0.35) : Shade(area, 0.6));
                    }
                }
            }

            DrawLegend(image, ledger, title, level, scale, mapH);
            return image;
        }

        private static void DrawLegend(FacilityMapImage image, WorldLedger ledger, string title, int level, double scale, int mapH)
        {
            int x = 10, y = 10;
            image.Text(x, y, title, TextColor);
            y += 12;
            image.Text(x, y, $"KAT {level / 10.0:0.#} M, {image.PieceCount} PARCA", TextColor);
            y += 18;
            var seen = new HashSet<string>();
            foreach (FacilitySector sector in ledger.Facility.Sectors)
            {
                if (sector.Area != null) seen.Add(sector.Area.Id);
            }

            foreach (FacilityArea area in ledger.Facility.Catalog.Areas)
            {
                bool present = seen.Contains(area.Id);
                image.Fill(x, y, x + 14, y + 9, present ? area.ColorRgb : Shade(area.ColorRgb, 0.35));
                image.Text(x + 20, y + 1, $"{area.Name} ({area.Access})", present ? TextColor : 0x808080);
                y += 13;
            }

            y += 8;
            const int Sample = 0xC8C8C8;
            image.Fill(x, y, x + 14, y + 9, Shade(Sample, 0.55));
            image.Text(x + 20, y + 1, "KORIDOR (KOYU)", TextColor);
            y += 13;
            image.Fill(x, y, x + 14, y + 9, Sample);
            image.Text(x + 20, y + 1, "ODA (ACIK)", TextColor);
            y += 13;
            image.Fill(x, y, x + 14, y + 9, Sample);
            image.Stripes(x, y, x + 14, y + 9, 0x000000);
            image.Text(x + 20, y + 1, "INIS (HOL, MERDIVEN)", TextColor);
            y += 13;
            image.Fill(x, y, x + 14, y + 9, CheckpointColor);
            image.Text(x + 20, y + 1, "KONTROL NOKTASI", TextColor);
            y += 13;
            image.Fill(x, y, x + 14, y + 9, LinkColor);
            image.Text(x + 20, y + 1, "SEKTOR BAGLANTISI", TextColor);
            y += 13;
            image.Frame(x, y, x + 14, y + 9, Shade(Sample, 0.45));
            image.Text(x + 20, y + 1, "SEKTOR KUTUSU", TextColor);
            y += 13;
            image.Disc(x + 7, y + 4, 5, LegRamp);
            image.Disc(x + 7, y + 4, 3, LegColor);
            image.Text(x + 20, y + 1, "TASIYICI AYAK", TextColor);
            y += 22;

            // Ölçek çubuğu: 50 m.
            int bar = (int)Math.Round(50.0 / scale);
            if (bar > LegendWidth - 30) bar = (int)Math.Round(20.0 / scale);
            int meters = (int)Math.Round(bar * scale);
            image.Fill(x, y, x + bar, y + 4, TextColor);
            image.Fill(x, y - 3, x + 1, y + 7, TextColor);
            image.Fill(x + bar - 1, y - 3, x + bar, y + 7, TextColor);
            image.Text(x, y + 10, $"{meters} M", TextColor);
            image.Text(x, y + 22, $"1 PIKSEL = {scale:0.##} M, KUZEY YUKARI", 0xA0A0A0);
        }

        private static bool IsCorridor(FacilityPieceKind kind) =>
            kind == FacilityPieceKind.MainCorridor || kind == FacilityPieceKind.SideCorridor || kind == FacilityPieceKind.Loop ||
            kind == FacilityPieceKind.Stub || kind == FacilityPieceKind.FloorCorridor || kind == FacilityPieceKind.Link || kind == FacilityPieceKind.Gallery || kind == FacilityPieceKind.SupportShaft;

        // Kök çerçevedeki ızgara kutusunun dünya kutusu (tesiste bütün parçalar aynı çerçevededir).
        private static Aabb WorldBox(WorldLedger ledger, in GridBox box) =>
            ledger.Pieces.Count > 0 ? GrowthPiece.WorldBox(ledger.Pieces[0].Entry.Frame, box) : new Aabb(new Vec3(0, 0, 0), new Vec3(0, 0, 0));

        private static int Shade(int rgb, double k)
        {
            int r = (int)(((rgb >> 16) & 255) * k), g = (int)(((rgb >> 8) & 255) * k), b = (int)((rgb & 255) * k);
            return (r << 16) | (g << 8) | b;
        }
    }
}
