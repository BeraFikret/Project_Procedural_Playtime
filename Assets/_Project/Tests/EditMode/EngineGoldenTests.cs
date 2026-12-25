using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Motor refactor'ünün (M7) altın değerleri: 3 seed'de [-3, 3]² sitenin tam çıktısı (hücreler, odalar, portallar,
    /// katılar, şaft rampası, iç dolgu bantları, bütün lab katları ve mobilya) tek bir 64 bit özete iner. Değerler
    /// refactor'den ÖNCE kaydedildi; değişirse dünya değişmiştir. Beklenen değeri asla güncelleme, kodu düzelt.
    /// </summary>
    public sealed class EngineGoldenTests
    {
        private const int Range = 3;

        // Şaft içi katılar yalnızca üstteki bu kadar metre için özetlenir (süre); bant tanımları bütün şaft için.
        private const double InteriorSolidDepthMeters = 150.0;

        private static readonly WorldSettings Settings = WorldSettings.Default;

        private static readonly (int Seed, ulong Digest)[] Golden =
        {
            (12345, 0x882457F03F648C24UL),
            (0, 0x801DC58079F257D8UL),
            (-7, 0xFA824C2D9801CDBBUL),
        };

        private static IEnumerable<int> Seeds()
        {
            foreach ((int seed, ulong _) in Golden) yield return seed;
        }

        [TestCaseSource(nameof(Seeds))]
        public void SiteOutput_MatchesTheGoldenDigest(int seed)
        {
            var text = new StringBuilder(1 << 20);
            ulong digest = Fnv.Offset;
            int cells = 0, floors = 0;
            for (int z = -Range; z <= Range; z++)
            {
                for (int x = -Range; x <= Range; x++)
                {
                    Site site = SiteGenerator.Generate(seed, Settings, new SiteCoord(x, z));
                    text.Clear();
                    DescribeSite(site, text, ref cells, ref floors);
                    digest = Fnv.Add(digest, text);
                }
            }

            ulong expected = Array.Find(Golden, g => g.Seed == seed).Digest;
            TestContext.Out.WriteLine($"seed {seed}: özet 0x{digest:X16}UL, {cells} hücre, {floors} lab katı");
            Assert.That(digest, Is.EqualTo(expected), $"seed {seed}: site çıktısı altın değerden farklı");
        }

        private static void DescribeSite(Site site, StringBuilder text, ref int cells, ref int floors)
        {
            text.Append("site ").Append(site.Coord.X).Append(',').Append(site.Coord.Z);
            Props(site.Shape, text);
            text.Append(" parent ").Append(site.HasParent).Append((int)site.ParentDirection);
            foreach (SiteLink link in site.Links) Props(link, text);
            text.Append(" chambers ").Append(site.Chambers.Count).Append(" stairwells ").Append(site.Stairwells.Count);
            text.Append(" trunks ").Append(site.Trunks.Count).Append(" labs ").Append(site.LabEntrances.Count);
            Props(site.LabStats, text);
            text.Append('\n');

            foreach (int slot in site.Shaft.PortalSlots) text.Append(slot).Append(',');
            foreach (RampSegment segment in site.Shaft.Segments) Props(segment, text);
            text.Append('\n');

            foreach (StructureCell cell in site.Cells)
            {
                cells++;
                DescribeCell(cell, text);
            }

            var interior = site.Interior;
            Props(interior, text);
            for (int band = 0; band < interior.BandCount; band++) Props(interior.GetBandSpec(band), text);
            Aabb box = site.ShaftCell.Bounds;
            var region = new Aabb(new Vec3(box.Min.X, box.Max.Y - InteriorSolidDepthMeters, box.Min.Z), box.Max);
            var solids = new List<ConvexSolid>();
            interior.AddSolids(region, solids);
            foreach (ConvexSolid solid in solids) DescribeSolid(solid, text);
            text.Append('\n');

            foreach (LabBlock block in site.LabBlocks)
            {
                text.Append("block ").Append(block).Append('\n');
                for (int f = 0; f < block.FloorCount; f++)
                {
                    floors++;
                    LabFloor floor = block.GetFloor(f);
                    foreach (StructureCell cell in floor.Cells) DescribeCell(cell, text);
                    foreach (FurnitureSlot slot in floor.Furniture) Props(slot, text);
                    text.Append('\n');
                }
            }
        }

        private static void DescribeCell(StructureCell cell, StringBuilder text)
        {
            text.Append("cell ").Append(cell.Id.ToString("X")).Append((int)cell.Kind);
            Box(cell.Bounds, text);
            foreach (PrismRoom room in cell.Rooms)
            {
                Props(room, text);
                for (int edge = 0; edge < room.SideCount; edge++) text.Append((int)room.GetEdge(edge));
            }

            foreach (CellPortal portal in cell.Portals) Props(portal, text);
            foreach (ConvexSolid solid in cell.Solids) DescribeSolid(solid, text);
            text.Append('\n');
        }

        private static void DescribeSolid(ConvexSolid solid, StringBuilder text)
        {
            text.Append('s').Append(solid.Faces.Count).Append((int)solid.Role).Append(solid.IsWalkable).Append(solid.IsDetail);
            Box(solid.Bounds, text);
        }

        private static void Box(Aabb box, StringBuilder text)
        {
            Bits(box.Min.X, text);
            Bits(box.Min.Y, text);
            Bits(box.Min.Z, text);
            Bits(box.Max.X, text);
            Bits(box.Max.Y, text);
            Bits(box.Max.Z, text);
        }

        // Bütün public sayı, mantık ve enum özellikleri (double'lar bit bit).
        private static void Props(object value, StringBuilder text)
        {
            text.Append('{');
            foreach (PropertyInfo property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;

                Type type = property.PropertyType;
                if (!type.IsPrimitive && !type.IsEnum && type != typeof(Vec3)) continue;

                object v = property.GetValue(value);
                text.Append(property.Name).Append('=');
                if (v is double d) Bits(d, text);
                else if (v is float f) Bits(f, text);
                else if (v is Vec3 p)
                {
                    Bits(p.X, text);
                    Bits(p.Y, text);
                    Bits(p.Z, text);
                }
                else if (type.IsEnum) text.Append(Convert.ToInt64(v));
                else text.Append(v);
                text.Append(';');
            }

            text.Append('}');
        }

        private static void Bits(double value, StringBuilder text) =>
            text.Append(BitConverter.DoubleToInt64Bits(value).ToString("X")).Append(' ');

        private static class Fnv
        {
            public const ulong Offset = 14695981039346656037UL;
            private const ulong Prime = 1099511628211UL;

            public static ulong Add(ulong hash, StringBuilder text)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    hash = (hash ^ (byte)c) * Prime;
                    hash = (hash ^ (byte)(c >> 8)) * Prime;
                }

                return hash;
            }
        }
    }
}
