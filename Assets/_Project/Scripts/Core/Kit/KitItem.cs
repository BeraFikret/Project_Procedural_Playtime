using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Yere konan eşyanın ölçüsü: modelin x, z sınırları ve yüksekliği (santimetre, dışa yuvarlanmış). Tamsayı: yer seçimi
    /// kayan noktaya bağlı değildir.
    /// </summary>
    internal readonly struct KitItem
    {
        public KitItem(KitPart part, int x0, int x1, int z0, int z1, int height, KitMount mount = KitMount.Upright, int lift = 0)
        {
            (Part, X0, X1, Z0, Z1, Height, Mount, Lift) = (part, x0, x1, z0, z1, height, mount, lift);
        }

        public readonly KitPart Part;
        public readonly int X0, X1, Z0, Z1, Height;
        public readonly KitMount Mount;

        /// <summary>Duruşta modelin başlangıç noktasının yerden yüksekliği (cm).</summary>
        public readonly int Lift;

        // Projektörün kablosuz gövdesi: çarpışma kutusuyla aynı. Yerden yükseklik bundan gelir, kablo zemine girebilir.
        private static readonly KitItem ProjectorBody = new KitItem(KitPart.Projektor, -21, 21, -23, 23, 43);

        /// <summary>Küçük moloz: yeri ayrılır ama oyuncuyu durdurmaz (çarpışma kutusu yoktur).</summary>
        public static bool IsRubble(KitPart part) => part == KitPart.Moloz_Yigin || part == KitPart.Moloz_Serpinti;

        /// <summary>Aynı eşya başka duruşta: sınırlar dönmüş, katı gövdesinin en alt noktası yerde.</summary>
        public KitItem Posed(KitMount mount)
        {
            KitItem body = Part == KitPart.Projektor ? ProjectorBody : this;
            switch (mount)
            {
                case KitMount.Ceiling: return new KitItem(Part, X0, X1, -Height, 0, Z1 - Z0, mount, -body.Z0);
                case KitMount.Back: return new KitItem(Part, X0, X1, 0, Height, Z1 - Z0, mount, body.Z1);
                case KitMount.Side: return new KitItem(Part, -Height, 0, Z0, Z1, X1 - X0, mount, -body.X0);
                case KitMount.Flipped: return new KitItem(Part, -X1, -X0, Z0, Z1, Height, mount, body.Height);
                default: return this;
            }
        }

        private static readonly KitMount[] AnyPose = { KitMount.Back, KitMount.Side, KitMount.Ceiling, KitMount.Flipped };
        private static readonly KitMount[] Lying = { KitMount.Back, KitMount.Side };
        private static readonly KitMount[] Over = { KitMount.Flipped };
        private static readonly KitMount[] ProjectorPoses = { KitMount.Back, KitMount.Side, KitMount.Flipped };

        /// <summary>Eşyanın devrik duruşları; olmayanın listesi boştur.</summary>
        public static KitMount[] PosesOf(KitPart part)
        {
            switch (part)
            {
                case KitPart.Koli:
                case KitPart.Koli_Acik:
                case KitPart.Sandalye:
                case KitPart.Kova:
                    return AnyPose;
                case KitPart.Varil:
                case KitPart.Gaz_Tupu:
                case KitPart.Serum_Askisi:
                case KitPart.Tekerlekli_Sandalye:
                case KitPart.Alet_Sehpasi:
                    return Lying;
                case KitPart.Beton_Parca:
                case KitPart.Palet:
                    return Over;
                case KitPart.Projektor:
                    return ProjectorPoses;
                default:
                    return Array.Empty<KitMount>();
            }
        }

        /// <summary>Oyuncu yaklaşınca fiziğe geçen eşya mı (DESIGN.md bölüm 23)?</summary>
        public static bool IsMovable(KitPart part) => PosesOf(part).Length > 0;

        /// <summary>Duruşun yönleri: modelin x, y, z eksenleri dünyada.</summary>
        public static void GetBasis(KitMount mount, Vec3 ax, Vec3 az, out Vec3 x, out Vec3 y, out Vec3 z)
        {
            var up = new Vec3(0, 1, 0);
            switch (mount)
            {
                case KitMount.Ceiling: (x, y, z) = (ax, az * -1.0, up); break;
                case KitMount.Back: (x, y, z) = (ax, az, up * -1.0); break;
                case KitMount.Side: (x, y, z) = (up, ax * -1.0, az); break;
                case KitMount.Flipped: (x, y, z) = (ax * -1.0, up * -1.0, az); break;
                default: (x, y, z) = (ax, up, az); break;
            }
        }

        /// <summary>
        /// Dönmüş parçanın koridor çerçevesindeki (t, s) sınırları, karar biriminde (KitPlanner.M); küçük açının payı dışa
        /// yuvarlanır. cos ve sin binde.
        /// </summary>
        public void Extent(bool alongX, int turns, int degrees, int cos, int sin, out int t0, out int t1, out int s0, out int s1)
        {
            const int Cm = KitPlanner.M / 100;
            int signed = degrees < 0 ? -sin : sin;
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            for (int i = 0; i < 4; i++)
            {
                int x = ((i & 1) == 0 ? X0 : X1) * Cm, z = ((i & 2) == 0 ? Z0 : Z1) * Cm;

                // Unity'nin +Y dönüşü: x' = x cos + z sin, z' = z cos - x sin.
                int rx = (x * cos + z * signed) / 1000, rz = (z * cos - x * signed) / 1000;
                x0 = Math.Min(x0, rx);
                x1 = Math.Max(x1, rx);
                z0 = Math.Min(z0, rz);
                z1 = Math.Max(z1, rz);
            }

            // Çeyrek tur: dünyada (x, z); sonra koridorun (t, s) eksenleri.
            int wx0, wx1, wz0, wz1;
            switch (turns & 3)
            {
                case 0: (wx0, wx1, wz0, wz1) = (x0, x1, z0, z1); break;
                case 1: (wx0, wx1, wz0, wz1) = (z0, z1, -x1, -x0); break;
                case 2: (wx0, wx1, wz0, wz1) = (-x1, -x0, -z1, -z0); break;
                default: (wx0, wx1, wz0, wz1) = (-z1, -z0, x0, x1); break;
            }

            (t0, t1, s0, s1) = alongX ? (wx0 - 1, wx1 + 1, wz0 - 1, wz1 + 1) : (wz0 - 1, wz1 + 1, wx0 - 1, wx1 + 1);
        }
    }
}
