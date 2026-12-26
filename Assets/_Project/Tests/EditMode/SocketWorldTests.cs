using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Soketlerin dünyadaki kabulü: bağlı kapının arkası dolu ve hizalı; bağlantısız kapı (M8) çözülmemiştir:
    /// arkasında hücre yok, kilitli değil.
    /// </summary>
    public sealed class SocketWorldTests
    {
        private const int Range = 2;

        [Test]
        public void LinkedDoors_HaveACellBehind_AndAreAligned_UnlinkedDoorsAreUnresolved()
        {
            var source = new SiteStructureSource();
            int doors = 0, unresolved = 0, linked = 0;
            double worstGap = 0.0;
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (StructureCell cell in site.Cells)
                {
                    for (int p = 0; p < cell.Portals.Count; p++)
                    {
                        CellPortal portal = cell.Portals[p];
                        if (portal.Kind != EdgeState.Door) continue;

                        doors++;
                        Assert.That(portal.IsLockedDoor(), Is.False, $"{cell} portal {p}: denenmemiş kapı kilitli");
                        if (!portal.HasLink)
                        {
                            Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, cell, p, out _), Is.False, $"{cell} portal {p}: çözülmemiş kapının arkasında hücre var");
                            unresolved++;
                            continue;
                        }

                        Assert.That(source.TryGetLinkedCell(SiteTestKit.Seed, cell, p, out StructureCell other), $"{cell} portal {p}: bağlı kapının arkası boş");
                        if (!portal.OwnsDoor) continue;

                        // Eski hizalama yolu: iki tarafın kapak yeri aynı nokta, yönler zıt (eğik şaft duvarları dahil).
                        int back = IndexOfDoor(other, portal.DoorId);
                        Assert.That(back, Is.GreaterThanOrEqualTo(0), $"{cell} portal {p}: karşı tarafta kapı yok");
                        DoorPlacement.Get(cell, portal, out Vec3 a, out Vec3 fa, out _, out _, out _);
                        DoorPlacement.Get(other, other.Portals[back], out Vec3 b, out Vec3 fb, out _, out _, out _);
                        Vec3 gap = a - b;
                        worstGap = System.Math.Max(worstGap, System.Math.Sqrt(Vec3.Dot(gap, gap)));
                        Assert.That(Vec3.Dot(fa, fb), Is.LessThan(-0.999), $"{cell} portal {p}: yönler zıt değil");
                        linked++;
                    }
                }
            }

            Assert.That(worstGap, Is.LessThan(1e-3), "bağlı kapılar hizasız");
            TestContext.WriteLine($"{doors} kapı, {linked} bağlı çift, {unresolved} çözülmemiş; en büyük kayma {worstGap:E2} m");
        }

        private static int IndexOfDoor(StructureCell cell, ulong doorId)
        {
            for (int i = 0; i < cell.Portals.Count; i++)
            {
                if (cell.Portals[i].DoorId == doorId && cell.Portals[i].Kind == EdgeState.Door) return i;
            }

            return -1;
        }

        [Test]
        public void GenerationOrder_AndDoorOpening_DoNotChangeSockets()
        {
            var forward = new SiteStructureSource(useCache: false);
            var backward = new SiteStructureSource(useCache: false);
            var coords = new List<SiteCoord>(SiteTestKit.Square(1));
            var store = new DoorStateStore();
            var first = new Dictionary<SiteCoord, Site>();
            foreach (SiteCoord coord in coords)
            {
                Site site = forward.GetSite(SiteTestKit.Seed, coord);
                first[coord] = site;

                // Oyuncu kapıları açıp kapatıyormuş gibi.
                foreach (StructureCell cell in site.Cells)
                {
                    foreach (CellPortal portal in cell.Portals) if (portal.Kind == EdgeState.Door) store.Set(portal, DoorState.Open);
                }
            }

            for (int i = coords.Count - 1; i >= 0; i--)
            {
                Site a = first[coords[i]], b = backward.GetSite(SiteTestKit.Seed, coords[i]);
                Assert.That(b.Cells.Count, Is.EqualTo(a.Cells.Count));
                for (int c = 0; c < a.Cells.Count; c++)
                {
                    Assert.That(b.Cells[c].Portals.Count, Is.EqualTo(a.Cells[c].Portals.Count));
                    for (int p = 0; p < a.Cells[c].Portals.Count; p++)
                    {
                        Socket x = a.Cells[c].Portals[p].Socket, y = b.Cells[c].Portals[p].Socket;
                        Assert.That(y.ToString(), Is.EqualTo(x.ToString()));
                        Assert.That(b.Cells[c].Portals[p].DefaultDoorState, Is.EqualTo(a.Cells[c].Portals[p].DefaultDoorState));
                    }
                }
            }
        }
    }
}
