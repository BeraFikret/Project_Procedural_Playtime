using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bir bandın yürüme ağını planlar: saf fonksiyon (InteriorBandSpec). Ağ, duvar rampasının bir düz
    /// sahanlığından başlayan bir ağaçtır: bağlantı köprüsü → ilk sahanlık (hub) → köprüler ve merdiven +
    /// sahanlık çiftleri. Her parça eklenmeden önce tamsayı kurallarla denetlenir; sığmayan parça (ve ona
    /// bağlanacak olanlar) hiç eklenmez, bu yüzden ada ya da havada asılı parça olmaz.
    /// <para>
    /// Kurallar: parça iç bölgededir (rampanın iç kenarından 1 m içeride; yalnızca bağlantı köprüsü sahanlığa
    /// uzanır); yürünen yüzeyler bant sınırlarından 3 m uzaktır; ayak izleri çakışan iki parça arasında en az
    /// 2.5 m boşluk vardır; bağlı olmayan parçalar arasında yanlardan da en az 1 m vardır. Bantta engel (asılı küp,
    /// InteriorBandSpec.Obstacles) varsa ona giren parça konmaz; bağlantı köprüsü ve hub'ı küpler zaten kapatmaz.
    /// </para>
    /// </summary>
    public static class InteriorPlanner
    {
        /// <summary>Plaka ve basamak altı kalınlığı: 0.3125 m.</summary>
        public const int SlabThickness = 5;

        /// <summary>Korkuluk yüksekliği (denetimde 1.125 m'ye yuvarlanır; çizilen 1.1 m).</summary>
        public const int RailUnits = 18;
        public const double RailHeightMeters = 1.1;

        /// <summary>Her yürünen yüzeyin üstünde en az 2.5 m boşluk.</summary>
        public const int Headroom = 40;

        /// <summary>Parçalar rampanın iç kenarından en az 1 m içeride kalır.</summary>
        public const int WallMargin = 16;

        /// <summary>Bağlantı köprüsünün genişliği: Shaft.ConnectorWidthMeters (3 m).</summary>
        public const int ConnectorWidth = 48;

        /// <summary>Bağlantı köprüsü sahanlığın 0.5 m içine girer (dikiş kalmasın).</summary>
        public const int ConnectorOverlap = 8;

        /// <summary>Bağlı olmayan iki parça arasında yanlardan en az 1 m.</summary>
        public const int Gap = 16;

        /// <summary>Yürünen yüzeyler bant sınırından en az 3 m uzak: komşu bantlar arasında da 2.5 m kalır.</summary>
        public const int BandClearance = 48;

        public const int HubHalf = 40;
        public const int HubDepth = 80;
        public const int RingWidth = 48;
        public const int Grid = 8;

        /// <summary>Merdiven eğimi 30 derece: koşu = yükselti × 1.732 (yukarı yuvarlanmış).</summary>
        public static int StairRun(int rise) => (Math.Abs(rise) * 1732 + 999) / 1000;

        /// <summary>Basamak sayısı: yükselti / 0.18 m, en yakın tamsayı.</summary>
        public static int StepCount(int rise) => Math.Max(1, (Math.Abs(rise) * 100 + 144) / 288);

        /// <summary>Eğim en çok 32 derece mi (tan 32° = 0.6249)?</summary>
        public static bool IsSlopeAllowed(int rise, int run) => (long)Math.Abs(rise) * 10000 <= (long)run * 6248;

        // Her karar kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private const int DrawParent = 1;
        private const int DrawSide = 2;
        private const int DrawKind = 3;
        private const int DrawWidth = 4;
        private const int DrawOffset = 5;
        private const int DrawLength = 6;
        private const int DrawRise = 7;
        private const int DrawUp = 8;
        private const int DrawLanding = 9;
        private const int DrawAcross = 10;
        private const int DrawGrowth = 1000;

        /// <summary>Hub'ın dış kenarının X'i (bağlantı köprüsünün iç ucu).</summary>
        public static int HubOuter(in InteriorBandSpec spec) => spec.IsRound
            ? (int)StructureUnits.SquareRoot((long)spec.Radius * spec.Radius - (long)HubHalf * HubHalf)
            : spec.HalfX;

        /// <summary>Hub iç bölgeye sığıyor mu? Bağlantı sahanlığı seçilmeden önce de bakılır (korkuluk açıklığı).</summary>
        public static bool HubFits(in InteriorBandSpec spec)
        {
            int outer = HubOuter(spec);
            return Inside(spec, new InteriorPiece(InteriorPieceKind.Deck, outer - HubDepth, outer, -HubHalf, HubHalf, 0, 0, 0, 0));
        }

        public static InteriorBand Plan(in InteriorBandSpec spec)
        {
            var pieces = new List<InteriorPiece>();
            var openings = new List<InteriorOpening>();
            var usedSides = new List<int>();
            int connector = -1;

            if (spec.TowerHalf > 0)
            {
                int t = spec.TowerHalf;
                Add(pieces, usedSides, new InteriorPiece(
                    InteriorPieceKind.Tower, -t, t, -t, t, spec.TowerBottom, spec.TowerTop, 0, -1));
            }

            if (spec.HasConnector && HubFits(spec))
            {
                int y = spec.LandingY;
                int outer = HubOuter(spec);
                int half = ConnectorWidth / 2;
                connector = Add(pieces, usedSides, new InteriorPiece(
                    InteriorPieceKind.Connector, outer, spec.LandingX, -half, half, y, y, 2, -1));
                int hub = Add(pieces, usedSides, new InteriorPiece(
                    InteriorPieceKind.Deck, outer - HubDepth, outer, -HubHalf, HubHalf, y, y, 2, connector));
                usedSides[hub] |= 1;
                openings.Add(new InteriorOpening(hub, 0, -half, half));

                if (spec.TowerHalf > 0) TryAddRing(spec, pieces, openings, usedSides, hub);
                Grow(spec, pieces, openings, usedSides);
            }

            return new InteriorBand(spec, pieces.ToArray(), openings.ToArray(), connector);
        }

        // Kule çevresinde hub yüksekliğinde dört plakalı halka ve hub'dan halkaya radyal köprü; hepsi ya da hiçbiri.
        private static void TryAddRing(
            in InteriorBandSpec spec, List<InteriorPiece> pieces, List<InteriorOpening> openings, List<int> usedSides,
            int hub)
        {
            int t = spec.TowerHalf;
            int r = t + RingWidth;
            int y = pieces[hub].YStart;
            InteriorPiece hubPiece = pieces[hub];
            int tower = 0;
            int first = pieces.Count;
            var ring = new[]
            {
                new InteriorPiece(InteriorPieceKind.Deck, t, r, -r, r, y, y, 0, tower),   // doğu
                new InteriorPiece(InteriorPieceKind.Deck, -t, t, t, r, y, y, 1, tower),   // kuzey
                new InteriorPiece(InteriorPieceKind.Deck, -r, -t, -r, r, y, y, 2, tower), // batı
                new InteriorPiece(InteriorPieceKind.Deck, -t, t, -r, -t, y, y, 3, tower), // güney
            };

            int bridgeWidth = ConnectorWidth;
            var bridge = new InteriorPiece(
                InteriorPieceKind.Deck, r, hubPiece.X0, -bridgeWidth / 2, bridgeWidth / 2, y, y, 2, hub);
            if (bridge.X1 - bridge.X0 < Grid) return;

            var connected = new List<int> { tower, first, first + 1, first + 2, first + 3, first + 4 };
            for (int i = 0; i < ring.Length; i++)
            {
                if (!Fits(spec, pieces, ring[i], connected)) return;
            }

            connected.Add(hub);
            if (!Fits(spec, pieces, bridge, connected)) return;

            for (int i = 0; i < ring.Length; i++) Add(pieces, usedSides, ring[i]);
            int bridgeIndex = Add(pieces, usedSides, bridge);

            // Halkanın kuleye bakan ve birbirine değen kenarları açıktır; dış kenarlarda korkuluk var.
            openings.Add(new InteriorOpening(first, 2, -r, r));
            openings.Add(new InteriorOpening(first + 2, 0, -r, r));
            openings.Add(new InteriorOpening(first + 1, 0, t, r));
            openings.Add(new InteriorOpening(first + 1, 2, t, r));
            openings.Add(new InteriorOpening(first + 1, 3, -t, t));
            openings.Add(new InteriorOpening(first + 3, 0, -r, -t));
            openings.Add(new InteriorOpening(first + 3, 2, -r, -t));
            openings.Add(new InteriorOpening(first + 3, 1, -t, t));
            usedSides[first] |= 1 << 2;
            usedSides[first + 2] |= 1;
            usedSides[first + 1] |= (1 << 0) | (1 << 2) | (1 << 3);
            usedSides[first + 3] |= (1 << 0) | (1 << 2) | (1 << 1);

            // Radyal köprü: hub'ın -X kenarından halkanın doğu plakasının +X kenarına.
            openings.Add(new InteriorOpening(hub, 2, bridge.Z0, bridge.Z1));
            openings.Add(new InteriorOpening(first, 0, bridge.Z0, bridge.Z1));
            openings.Add(new InteriorOpening(bridgeIndex, 0, bridge.Z0, bridge.Z1));
            openings.Add(new InteriorOpening(bridgeIndex, 2, bridge.Z0, bridge.Z1));
            usedSides[hub] |= 1 << 2;
            usedSides[first] |= 1;
            usedSides[bridgeIndex] |= 1 | (1 << 2);
        }

        // Rastgele ağaç büyütme: bir plaka ve boş bir kenarı seçilir, oraya köprü ya da merdiven + sahanlık denenir.
        private static void Grow(
            in InteriorBandSpec spec, List<InteriorPiece> pieces, List<InteriorOpening> openings, List<int> usedSides)
        {
            InteriorStyle style = InteriorStyle.For(spec.Layout);
            int budget = spec.Budget;
            int attempts = budget * 8 + 8;
            var decks = new List<int>();
            var connected = new List<int>(2);
            for (int draw = 0; budget > 0 && draw < attempts; draw++)
            {
                ulong h = SiteRandom.Draw(spec.Hash, DrawGrowth + draw);
                decks.Clear();
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i].Kind == InteriorPieceKind.Deck && usedSides[i] != 15) decks.Add(i);
                }

                if (decks.Count == 0) return;

                int parent = decks[SiteRandom.Pick(h, DrawParent, decks.Count)];
                int side = SiteRandom.Pick(h, DrawSide, 4);
                if ((usedSides[parent] & (1 << side)) != 0) continue;

                bool isStair = SiteRandom.Pick(h, DrawKind, 100) < style.StairPercent;
                bool added = isStair
                    ? TryAddStair(spec, style, h, pieces, openings, usedSides, connected, parent, side)
                    : TryAddBridge(spec, style, h, pieces, openings, usedSides, connected, parent, side);
                if (added) budget--;
            }
        }

        private static bool TryAddBridge(
            in InteriorBandSpec spec, in InteriorStyle style, ulong h, List<InteriorPiece> pieces,
            List<InteriorOpening> openings, List<int> usedSides, List<int> connected, int parent, int side)
        {
            InteriorPiece from = pieces[parent];
            int width = Range(h, DrawWidth, style.BridgeWidthMin, style.BridgeWidthMax);
            if (!TryPlaceOnSide(from, side, width, h, out int lo, out int hi)) return false;

            int length = Range(h, DrawLength, style.BridgeLengthMin, style.BridgeLengthMax);
            connected.Clear();
            connected.Add(parent);
            for (int k = 0; k < 4; k++)
            {
                // Sığmazsa kısalır: istenen, 3/4, 1/2, 1/4 (en az BridgeLengthMin).
                int tryLength = Math.Max(style.BridgeLengthMin, length * (4 - k) / 4 / Grid * Grid);
                InteriorPiece bridge = Extend(from, side, lo, hi, tryLength, from.YEnd, from.YEnd, InteriorPieceKind.Deck, parent);
                if (!Fits(spec, pieces, bridge, connected)) continue;

                int index = Add(pieces, usedSides, bridge);
                Attach(openings, usedSides, parent, side, index, lo, hi);
                return true;
            }

            return false;
        }

        private static bool TryAddStair(
            in InteriorBandSpec spec, in InteriorStyle style, ulong h, List<InteriorPiece> pieces,
            List<InteriorOpening> openings, List<int> usedSides, List<int> connected, int parent, int side)
        {
            InteriorPiece from = pieces[parent];
            int width = Range(h, DrawWidth, style.StairWidthMin, style.StairWidthMax);
            if (!TryPlaceOnSide(from, side, width, h, out int lo, out int hi)) return false;

            int rise = Range(h, DrawRise, style.RiseMin, style.RiseMax);
            if (SiteRandom.Pick(h, DrawUp, 2) == 0) rise = -rise;
            int run = StairRun(rise);
            int y = from.YEnd;
            InteriorPiece stair = Extend(from, side, lo, hi, run, y, y + rise, InteriorPieceKind.Stair, parent);

            // Sahanlık merdivenin devamında, merdivenden en az onun genişliği kadar geniş, ortası aynı çizgide.
            int depth = Range(h, DrawLanding, style.LandingMin, style.LandingMax);
            int across = width + Grid * 2 * SiteRandom.Pick(h, DrawAcross, 4);
            int center = (lo + hi) / 2;
            int landingLo = center - across / 2;
            int landingHi = landingLo + across;
            int stairIndex = pieces.Count;
            InteriorPiece landing = Extend(
                stair, side, landingLo, landingHi, depth, y + rise, y + rise, InteriorPieceKind.Deck, stairIndex);

            connected.Clear();
            connected.Add(parent);
            if (!Fits(spec, pieces, stair, connected)) return false;

            connected.Clear();
            connected.Add(stairIndex);
            pieces.Add(stair); // landing'in denetimi merdivenle birlikte; sığmazsa geri alınır.
            bool fits = Fits(spec, pieces, landing, connected);
            pieces.RemoveAt(pieces.Count - 1);
            if (!fits) return false;

            Add(pieces, usedSides, stair);
            int landingIndex = Add(pieces, usedSides, landing);
            openings.Add(new InteriorOpening(parent, side, lo, hi));
            usedSides[parent] |= 1 << side;
            usedSides[stairIndex] = 15;
            int back = (side + 2) % 4;
            openings.Add(new InteriorOpening(landingIndex, back, lo, hi));
            usedSides[landingIndex] |= 1 << back;
            return true;
        }

        // Kenara width genişliğinde, Grid'e oturan bir aralık; kenar dar ise false.
        private static bool TryPlaceOnSide(in InteriorPiece piece, int side, int width, ulong h, out int lo, out int hi)
        {
            piece.GetSide(side, out int from, out int to);
            int slack = to - from - width;
            lo = hi = 0;
            if (slack < 0) return false;

            lo = from + Grid * SiteRandom.Pick(h, DrawOffset, slack / Grid + 1);
            hi = lo + width;
            return true;
        }

        // Parçanın side kenarından dışarı doğru length uzunluğunda, [lo, hi] aralığında yeni parça.
        private static InteriorPiece Extend(
            in InteriorPiece from, int side, int lo, int hi, int length, int yStart, int yEnd, InteriorPieceKind kind,
            int parent)
        {
            switch (side)
            {
                case 0: return new InteriorPiece(kind, from.X1, from.X1 + length, lo, hi, yStart, yEnd, side, parent);
                case 1: return new InteriorPiece(kind, lo, hi, from.Z1, from.Z1 + length, yStart, yEnd, side, parent);
                case 2: return new InteriorPiece(kind, from.X0 - length, from.X0, lo, hi, yStart, yEnd, side, parent);
                default: return new InteriorPiece(kind, lo, hi, from.Z0 - length, from.Z0, yStart, yEnd, side, parent);
            }
        }

        private static void Attach(
            List<InteriorOpening> openings, List<int> usedSides, int parent, int side, int child, int lo, int hi)
        {
            int back = (side + 2) % 4;
            openings.Add(new InteriorOpening(parent, side, lo, hi));
            openings.Add(new InteriorOpening(child, back, lo, hi));
            usedSides[parent] |= 1 << side;
            usedSides[child] |= 1 << back;
        }

        private static int Add(List<InteriorPiece> pieces, List<int> usedSides, in InteriorPiece piece)
        {
            pieces.Add(piece);
            usedSides.Add(0);
            return pieces.Count - 1;
        }

        /// <summary>Parça bant planına eklenebilir mi? connected: değmesine izin verilen (bağlı) parçalar.</summary>
        public static bool Fits(in InteriorBandSpec spec, IReadOnlyList<InteriorPiece> pieces, in InteriorPiece piece,
            IReadOnlyList<int> connected)
        {
            if (piece.Kind != InteriorPieceKind.Connector && !Inside(spec, piece)) return false;
            if (piece.Kind == InteriorPieceKind.Stair && !IsSlopeAllowed(piece.Rise, Length(piece))) return false;
            if (piece.IsWalkable &&
                (piece.SurfaceLow < spec.Bottom + BandClearance || piece.SurfaceHigh > spec.Top - BandClearance))
            {
                return false;
            }

            InteriorObstacle[] obstacles = spec.Obstacles;
            if (obstacles != null)
            {
                for (int i = 0; i < obstacles.Length; i++)
                {
                    if (obstacles[i].Blocks(piece)) return false;
                }
            }

            for (int i = 0; i < pieces.Count; i++)
            {
                bool isConnected = false;
                for (int k = 0; k < connected.Count; k++) isConnected |= connected[k] == i;
                if (!AreSeparated(piece, pieces[i], isConnected ? 0 : Gap)) return false;
            }

            return true;
        }

        /// <summary>
        /// İki parça arasında yeterli boşluk var mı? Ayak izleri (gap kadar büyütülüp) çakışıyorsa biri ötekinin
        /// en az Headroom üstünde olmalıdır (altı, ötekinin en yüksek yüzeyinin ve korkuluğunun üstünde).
        /// </summary>
        public static bool AreSeparated(in InteriorPiece a, in InteriorPiece b, int gap)
        {
            if (!a.FootprintOverlaps(b, gap)) return true;

            return (a.Underside >= b.SurfaceHigh + Headroom && a.Underside >= b.Top)
                   || (b.Underside >= a.SurfaceHigh + Headroom && b.Underside >= a.Top);
        }

        /// <summary>Parçanın yön boyunca uzunluğu (merdivende koşu).</summary>
        public static int Length(in InteriorPiece piece) =>
            piece.Direction % 2 == 0 ? piece.X1 - piece.X0 : piece.Z1 - piece.Z0;

        /// <summary>Parça iç bölgede mi (çokgende dört köşesi dairenin içinde)?</summary>
        public static bool Inside(in InteriorBandSpec spec, in InteriorPiece piece)
        {
            if (piece.X1 <= piece.X0 || piece.Z1 <= piece.Z0) return false;

            if (!spec.IsRound)
            {
                return piece.X0 >= -spec.HalfX && piece.X1 <= spec.HalfX && piece.Z0 >= -spec.HalfZ && piece.Z1 <= spec.HalfZ;
            }

            long x = Math.Max(Math.Abs((long)piece.X0), Math.Abs((long)piece.X1));
            long z = Math.Max(Math.Abs((long)piece.Z0), Math.Abs((long)piece.Z1));
            return x * x + z * z <= (long)spec.Radius * spec.Radius;
        }

        // [min, max] aralığında Grid adımlı değer.
        private static int Range(ulong h, int draw, int min, int max) =>
            min + Grid * SiteRandom.Pick(h, draw, (max - min) / Grid + 1);
    }
}
