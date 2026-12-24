using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Testlerin uğrak noktaları (eski F5 turu; F5 yerini noclip'e bıraktı): zemin noktaları. Sıra: spawn, kök şaftın üst platformu, kökün ilk trunk'ının
    /// ortası, o trunk'ın öbür ucundaki şaftın üst platformu, bir oda, köke en yakın başka çaplı şaftın üst
    /// platformu (komşu şaft hariç). Seed'e göre değişir ama her zaman aynı seed için aynıdır.
    /// </summary>
    public static class SiteTour
    {
        public const int Spawn = 0;
        public const int RootShaftTop = 1;
        public const int TrunkMiddle = 2;
        public const int NeighborShaftTop = 3;
        public const int Room = 4;
        public const int OtherShaftTop = 5;

        /// <summary>Başka çaplı şaft bu kadar tier içinde aranır.</summary>
        private const int SearchTiers = 8;

        public static Vec3[] Build(SiteStructureSource source, int worldSeed)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var stops = new Vec3[6];
            PrismRoom spawn = TestComplex.Spawn.Rooms[0];
            stops[Spawn] = new Vec3(spawn.CenterXMeters, spawn.FloorYMeters, spawn.CenterZMeters);

            Site root = source.GetSite(worldSeed, SiteCoord.Root);
            stops[RootShaftTop] = root.Shaft.GetLandingCenter(0);

            // Kökün dört komşusu da çocuğudur; ilk bağlantı (doğu, kuzey, batı, güney sırasıyla) yeter.
            SiteLink link = root.Links[0];
            SiteCoord neighbor = SiteCoord.Root.Step(link.Direction);
            Site neighborSite = source.GetSite(worldSeed, neighbor);
            Site owner = link.IsOwned ? root : neighborSite;
            if (!owner.TryGetCell(link.TrunkId, out StructureCell trunk))
            {
                throw new InvalidOperationException($"Kökün trunk'ı {link.TrunkId:X} sahibinde yok.");
            }

            PrismRoom corridor = trunk.Rooms[0];
            stops[TrunkMiddle] = new Vec3(corridor.CenterXMeters, corridor.FloorYMeters, corridor.CenterZMeters);
            stops[NeighborShaftTop] = neighborSite.Shaft.GetLandingCenter(0);
            stops[Room] = FirstRoom(source, worldSeed, neighborSite, root);
            stops[OtherShaftTop] = OtherShaft(source, worldSeed, ShapeKey(root.Shape), neighbor);
            return stops;
        }

        private static Vec3 FirstRoom(SiteStructureSource source, int worldSeed, Site first, Site second)
        {
            foreach (Site site in new[] { first, second })
            {
                if (site.Chambers.Count == 0) continue;

                PrismRoom room = site.Chambers[0].Room;
                return new Vec3(room.CenterXMeters, room.FloorYMeters, room.CenterZMeters);
            }

            // Çok nadir: iki sitede de kol yok; köke yakın ilk kollu site.
            for (int tier = 2; tier <= SearchTiers; tier++)
            {
                foreach (SiteCoord coord in Ring(tier))
                {
                    Site site = source.GetSite(worldSeed, coord);
                    if (site.Chambers.Count == 0) continue;

                    PrismRoom room = site.Chambers[0].Room;
                    return new Vec3(room.CenterXMeters, room.FloorYMeters, room.CenterZMeters);
                }
            }

            throw new InvalidOperationException("Köke yakın oda bulunamadı.");
        }

        /// <summary>Şaftın biçimi ve ölçüsü ("Polygon Ø256" gibi); iki şaftın aynı türden olup olmadığını söyler.</summary>
        public static string ShapeKey(in ShaftShape shape) => $"{shape.Form} {shape.DescribeSize()}";

        // Komşu şaft zaten bir durak olduğu için atlanır.
        private static Vec3 OtherShaft(SiteStructureSource source, int worldSeed, string key, SiteCoord skip)
        {
            for (int tier = 1; tier <= SearchTiers; tier++)
            {
                foreach (SiteCoord coord in Ring(tier))
                {
                    if (coord == skip) continue;

                    Site site = source.GetSite(worldSeed, coord);
                    if (ShapeKey(site.Shape) != key) return site.Shaft.GetLandingCenter(0);
                }
            }

            throw new InvalidOperationException("Köke yakın başka biçim ya da ölçüde şaft bulunamadı.");
        }

        // Kökten tam tier uzaklıktaki siteler, sabit sırayla (doğudan başlayıp saat yönünün tersine).
        private static IEnumerable<SiteCoord> Ring(int tier)
        {
            for (int i = 0; i < 4 * tier; i++)
            {
                int side = i / tier, step = i % tier;
                switch (side)
                {
                    case 0: yield return new SiteCoord(tier - step, step); break;
                    case 1: yield return new SiteCoord(-step, tier - step); break;
                    case 2: yield return new SiteCoord(-tier + step, -step); break;
                    default: yield return new SiteCoord(step, -tier + step); break;
                }
            }
        }
    }
}
