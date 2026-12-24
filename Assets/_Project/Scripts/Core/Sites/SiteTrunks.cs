using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// İki komşu şaftı birleştiren trunk koridorunun yüksekliği ve kimliği. Saf fonksiyon (seed, kenar):
    /// kenarın sahibi batıdaki/güneydeki sitedir, iki uçtan sorulunca aynı sonuç çıkar.
    /// <para>
    /// y = -3.5 × k. k her zaman çifttir ve k mod 8 kenarın eksenine ve sahibinin tek/çiftliğine göre sabittir
    /// (doğu-batı: 0 ya da 4, kuzey-güney: 2 ya da 6). Böylece bir şaftın dört trunk'ı farklı sınıftadır,
    /// aralarında en az 7 m vardır ve tek sarmal rampa hepsine uğrayabilir.
    /// </para>
    /// </summary>
    public static class SiteTrunks
    {
        /// <summary>Yükseklik adımı: 3.5 m (1/16 m).</summary>
        public const int Step = 56;

        /// <summary>Köke bağlanan trunk'lar en az bu kadar adım aşağıdadır (7 m): spawn kapısı y = 0'dadır.</summary>
        public const int RootMinSteps = 2;

        /// <summary>Kökün batı trunk'ı spawn kompleksinin altından geçer (y ≤ -14 m).</summary>
        public const int RootWestMinSteps = 4;

        private const int ClassCount = 8;
        private const int DrawSteps = 1; // 1, 2, 3
        private const int DrawId = 4;

        /// <summary>Kenarın yükseklik sınıfı (k mod 8).</summary>
        public static int ClassOf(SiteCoord owner, bool eastWest) => eastWest
            ? (WorldMath.FloorMod(owner.X, 2) == 0 ? 0 : 4)
            : (WorldMath.FloorMod(owner.Z, 2) == 0 ? 2 : 6);

        /// <summary>Trunk'ın zemin yüksekliği (1/16 m). owner kenarın batı/güney ucudur.</summary>
        public static int TrunkY(int worldSeed, WorldSettings settings, SiteCoord owner, bool eastWest)
        {
            SiteCoord other = owner.Step(eastWest ? SiteDirection.East : SiteDirection.North);
            ShaftShape a = SiteShafts.ShapeOf(worldSeed, settings, owner);
            ShaftShape b = SiteShafts.ShapeOf(worldSeed, settings, other);

            // İki şaftın da kapı aralığında kalmalı.
            int minSteps = Math.Max(0, CeilDiv(-Math.Min(a.MaxPortalY, b.MaxPortalY), Step));
            int maxSteps = WorldMath.FloorDiv(-Math.Max(a.MinPortalY, b.MinPortalY), Step);
            if (owner.IsRoot || other.IsRoot) minSteps = Math.Max(minSteps, RootMinSteps);
            if (other.IsRoot && eastWest) minSteps = Math.Max(minSteps, RootWestMinSteps);

            int classOf = ClassOf(owner, eastWest);
            int first = CeilDiv(minSteps - classOf, ClassCount);
            int last = WorldMath.FloorDiv(maxSteps - classOf, ClassCount);
            if (last < first)
            {
                throw new InvalidOperationException($"{owner} {(eastWest ? "doğu" : "kuzey")} trunk'ı iki şafta sığmıyor.");
            }

            ulong hash = HashOf(worldSeed, owner, eastWest);
            int tier = Math.Max(owner.Tier, other.Tier);
            int t = first + SiteRandom.Biased(hash, DrawSteps, last - first + 1, ZoneParams.For(tier).DeepPercent);
            return -Step * (classOf + ClassCount * t);
        }

        /// <summary>Trunk hücresinin kimliği.</summary>
        public static ulong TrunkId(int worldSeed, SiteCoord owner, bool eastWest) =>
            SiteRandom.Draw(HashOf(worldSeed, owner, eastWest), DrawId) | (1UL << 63);

        private static ulong HashOf(int worldSeed, SiteCoord owner, bool eastWest) =>
            WorldHash.Hash(worldSeed, owner.X, owner.Z, eastWest ? HashChannel.TrunkEast : HashChannel.TrunkNorth);

        private static int CeilDiv(int a, int b) => -WorldMath.FloorDiv(-a, b);
    }
}
