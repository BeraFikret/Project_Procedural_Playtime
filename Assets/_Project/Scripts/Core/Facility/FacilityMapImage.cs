using System;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Haritanın bir katı: RGBA pikseller (satır 0 = üst = kuzey) ve çizim yardımcıları.</summary>
    public sealed class FacilityMapImage
    {
        public FacilityMapImage(int width, int height, double floorMeters, int pieceCount)
        {
            Width = width;
            Height = height;
            FloorMeters = floorMeters;
            PieceCount = pieceCount;
            Rgba = new byte[width * height * 4];
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>Katın zemini (metre, kök çerçeve).</summary>
        public double FloorMeters { get; }

        public int PieceCount { get; }
        public byte[] Rgba { get; }

        /// <summary>[x0, x1) × [y0, y1) dikdörtgeni doldurur (resim dışı kırpılır).</summary>
        public void Fill(int x0, int y0, int x1, int y1, int rgb)
        {
            x0 = Math.Max(0, x0);
            y0 = Math.Max(0, y0);
            x1 = Math.Min(Width, Math.Max(x1, x0 + 1));
            y1 = Math.Min(Height, Math.Max(y1, y0 + 1));
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++) Set(x, y, rgb);
            }
        }

        /// <summary>Dikdörtgenin 1 piksellik çerçevesi.</summary>
        public void Frame(int x0, int y0, int x1, int y1, int rgb)
        {
            Fill(x0, y0, x1, y0 + 1, rgb);
            Fill(x0, y1 - 1, x1, y1, rgb);
            Fill(x0, y0, x0 + 1, y1, rgb);
            Fill(x1 - 1, y0, x1, y1, rgb);
        }

        /// <summary>Çapraz çizgiler (iniş işareti).</summary>
        public void Stripes(int x0, int y0, int x1, int y1, int rgb)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
            {
                for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
                {
                    if ((x + y) % 6 == 0) Set(x, y, rgb);
                }
            }
        }

        public void Text(int x, int y, string text, int rgb)
        {
            for (int i = 0; i < text.Length; i++)
            {
                for (int gy = 0; gy < PixelFont.Height; gy++)
                {
                    for (int gx = 0; gx < PixelFont.Width; gx++)
                    {
                        if (PixelFont.Pixel(text[i], gx, gy)) Set(x + i * (PixelFont.Width + 1) + gx, y + gy, rgb);
                    }
                }
            }
        }

        private void Set(int x, int y, int rgb)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;

            int i = (y * Width + x) * 4;
            Rgba[i] = (byte)(rgb >> 16);
            Rgba[i + 1] = (byte)(rgb >> 8);
            Rgba[i + 2] = (byte)rgb;
            Rgba[i + 3] = 255;
        }
    }
}
