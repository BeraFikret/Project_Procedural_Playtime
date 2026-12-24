using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Siteleri köke bağlayan ağaç ve ek (döngü yapan) bağlantılar. Saf fonksiyonlardır: her karar yalnızca
    /// (seed, site hücresi) ya da (seed, kenar) ile verilir, başka bir siteye bakmaz.
    /// <para>
    /// Kök dışındaki her site, köke Manhattan uzaklığını bir azaltan 4-komşularından birini ebeveyn seçer.
    /// Her adımda uzaklık tam 1 azaldığı için zincir tier adımda köke varır; döngü olamaz.
    /// </para>
    /// </summary>
    public static class SiteTree
    {
        /// <summary>Ebeveyne giden yön; kökte false.</summary>
        public static bool TryGetParent(int worldSeed, SiteCoord coord, out SiteDirection direction)
        {
            direction = SiteDirection.East;
            if (coord.IsRoot) return false;

            bool canStepX = coord.X != 0;
            bool canStepZ = coord.Z != 0;
            SiteDirection alongX = coord.X > 0 ? SiteDirection.West : SiteDirection.East;
            SiteDirection alongZ = coord.Z > 0 ? SiteDirection.South : SiteDirection.North;
            if (canStepX && canStepZ)
            {
                // İki aday: hash seçer.
                ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SiteParent);
                direction = SiteRandom.Pick(hash, 2) == 0 ? alongX : alongZ;
            }
            else
            {
                direction = canStepX ? alongX : alongZ;
            }

            return true;
        }

        /// <summary>coord ile direction yönündeki komşusu arasındaki kenar ağaçta mı?</summary>
        public static bool IsTreeEdge(int worldSeed, SiteCoord coord, SiteDirection direction)
        {
            if (TryGetParent(worldSeed, coord, out SiteDirection parent) && parent == direction) return true;
            return TryGetParent(worldSeed, coord.Step(direction), out SiteDirection back) &&
                   back == SiteMath.Opposite(direction);
        }

        /// <summary>
        /// Kenarın sahibi: batıdaki/güneydeki site. eastWest, kenar doğu-batı yönündeyse true. Kenar kimliği
        /// buradan gelir; iki uçtan sorulunca aynı çıkar.
        /// </summary>
        public static void Canonical(SiteCoord coord, SiteDirection direction, out SiteCoord owner, out bool eastWest)
        {
            eastWest = direction == SiteDirection.East || direction == SiteDirection.West;
            owner = direction == SiteDirection.West || direction == SiteDirection.South ? coord.Step(direction) : coord;
        }

        /// <summary>Ek bağlantı zarı (ağaç kenarı olup olmadığına bakmaz). Kenarın iki ucundan aynı çıkar.</summary>
        public static bool RollsExtraLink(int worldSeed, WorldSettings settings, SiteCoord coord, SiteDirection direction)
        {
            Canonical(coord, direction, out SiteCoord owner, out bool eastWest);
            ulong hash = WorldHash.Hash(
                worldSeed, owner.X, owner.Z, eastWest ? HashChannel.SiteLinkEast : HashChannel.SiteLinkNorth);
            return WorldHash.ToUnitDouble(hash) < settings.ExtraLinkProbability;
        }

        /// <summary>İki komşu şaft arasında trunk var mı? Ağaç kenarları her zaman vardır.</summary>
        public static bool HasLink(int worldSeed, WorldSettings settings, SiteCoord coord, SiteDirection direction) =>
            IsTreeEdge(worldSeed, coord, direction) || RollsExtraLink(worldSeed, settings, coord, direction);
    }
}
