using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>SocketResolver (M7 aşama 2): hizalı bağlantılar, çakışma yok, sınırlar, kilit nedenleri, determinizm.</summary>
    public sealed class SocketResolverTests
    {
        private const string Door = SocketTypeCatalog.Door;
        private const string Vent = SocketTypeCatalog.Vent;
        private const string Hatch = SocketTypeCatalog.Hatch;

        // Düz koridor: 2 m genişlik, 8 m boy, iki ucunda kapı (yerel X ekseni boyunca).
        private static SocketTemplate Corridor(int maxCount = int.MaxValue) => new SocketTemplate("corridor",
            new[] { new GridBox(0, 0, -16, 128, 48, 16) },
            new[]
            {
                new Socket(0, Door, 0, 0, 0, SocketFacing.West, 180, 240),
                new Socket(0, Door, 128, 0, 0, SocketFacing.East, 180, 240),
            }, maxCount);

        // Köşe oda: 6 × 6 m, batıda kapı, kuzeyde vent.
        private static SocketTemplate Corner() => new SocketTemplate("corner",
            new[] { new GridBox(0, 0, -48, 96, 48, 48) },
            new[]
            {
                new Socket(0, Door, 0, 0, 0, SocketFacing.West, 180, 240),
                new Socket(0, Vent, 48, 8, 48, SocketFacing.North, 100, 100),
            });

        // Zemininde kapak olan oda.
        private static SocketTemplate HatchRoom() => new SocketTemplate("hatch-room",
            new[] { new GridBox(-48, 0, -48, 48, 48, 48) },
            new[]
            {
                new Socket(0, Door, -48, 0, 0, SocketFacing.West, 180, 240),
                new Socket(0, Hatch, 16, -8, 0, SocketFacing.Down, 100, 150),
            });

        // Sabit merkez oda: 8 × 8 m, dört yanında kapı.
        private static SocketPiece Hub(ulong id, int x, int z) => new SocketPiece(id,
            new[] { new GridBox(x - 64, 0, z - 64, x + 64, 48, z + 64) },
            new[]
            {
                new Socket(id ^ 1, Door, x + 64, 0, z, SocketFacing.East, 180, 240),
                new Socket(id ^ 2, Door, x, 0, z + 64, SocketFacing.North, 180, 240),
                new Socket(id ^ 3, Door, x - 64, 0, z, SocketFacing.West, 180, 240),
                new Socket(id ^ 4, Door, x, 0, z - 64, SocketFacing.South, 180, 240),
            });

        private static void AssertValid(SocketResolution result, int maxDepth)
        {
            IReadOnlyList<SocketPiece> pieces = result.Pieces;
            foreach (SocketLink link in result.Links)
            {
                Socket a = result.GetSocket(link.PieceA, link.SocketA), b = result.GetSocket(link.PieceB, link.SocketB);
                Assert.That(a.Matches(b), $"bağlı soketler hizasız: {a} / {b}");
            }

            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.That(pieces[i].Depth, Is.LessThanOrEqualTo(maxDepth));
                for (int j = i + 1; j < pieces.Count; j++)
                {
                    foreach (GridBox x in pieces[i].Boxes)
                    {
                        foreach (GridBox y in pieces[j].Boxes) Assert.That(x.Overlaps(y), Is.False, $"{i} ile {j} çakışıyor");
                    }
                }

                for (int s = 0; s < pieces[i].Sockets.Count; s++)
                {
                    bool linked = result.TryGetPartner(i, s, out _, out _);
                    Socket socket = result.GetSocket(i, s);
                    Assert.That(linked ^ (socket.Lock != SocketLock.None), $"{i}.{s}: ya bağlı ya kilitli/mühürlü olmalı ({socket})");
                    if (!linked) Assert.That(socket.LockReason, Is.Not.Empty);
                }
            }
        }

        [Test]
        public void EverySocketEndsLinkedOrLocked_LinksAreAligned_NothingOverlaps()
        {
            var templates = new[] { Corridor(), Corner(), HatchRoom() };
            var resolver = new SocketResolver(3, 40);
            for (ulong seed = 0; seed < 20; seed++)
            {
                SocketResolution result = resolver.Resolve(seed * 7919, new[] { Hub(100, 0, 0), Hub(200, 512, 0) }, templates);
                AssertValid(result, 3);
                Assert.That(result.Pieces.Count, Is.GreaterThan(2), "hiç parça yerleşmedi");
            }
        }

        [Test]
        public void ExactNeighbours_LinkDirectly_WithoutNewPieces()
        {
            // İki oda tam yan yana: doğu kapısı ile batı kapısı aynı noktada.
            SocketResolution result = new SocketResolver(2, 10).Resolve(1, new[] { Hub(100, 0, 0), Hub(200, 128, 0) }, new SocketTemplate[0]);
            Assert.That(result.Links.Count, Is.EqualTo(1));
            Assert.That(result.Links[0].PieceA, Is.EqualTo(0));
            Assert.That(result.Links[0].PieceB, Is.EqualTo(1));
            Assert.That(result.Pieces.Count, Is.EqualTo(2));

            // Geri kalan kapılar kilitli: şablon yok.
            Assert.That(result.GetSocket(0, 1).Lock, Is.EqualTo(SocketLock.Locked));
            Assert.That(result.GetSocket(0, 1).LockReason, Does.Contain("uyumlu parça yok"));
        }

        [Test]
        public void Limits_AreRespected_AndLockReasonsAreWritten()
        {
            SocketResolution depth = new SocketResolver(1, 100).Resolve(5, new[] { Hub(1, 0, 0) }, new[] { Corridor() });
            AssertValid(depth, 1);
            Assert.That(depth.Pieces.Count, Is.EqualTo(5), "her kapıya bir koridor");
            Assert.That(depth.GetSocket(1, 1).LockReason, Is.EqualTo("derinlik sınırı"));

            SocketResolution count = new SocketResolver(5, 100).Resolve(5, new[] { Hub(1, 0, 0) }, new[] { Corridor(2) });
            Assert.That(count.Pieces.Count, Is.EqualTo(3), "şablon sınırı");

            SocketResolution total = new SocketResolver(5, 3).Resolve(5, new[] { Hub(1, 0, 0) }, new[] { Corridor() });
            Assert.That(total.Pieces.Count, Is.EqualTo(4));
            AssertValid(total, 5);

            // Kapaksız tür (open) mühürlenir.
            var open = new SocketPiece(9, new[] { new GridBox(0, 0, 0, 64, 48, 64) },
                new[] { new Socket(9, SocketTypeCatalog.Open, 64, 0, 32, SocketFacing.East, 400, 300) });
            SocketResolution sealedResult = new SocketResolver(2, 10).Resolve(1, new[] { open }, new SocketTemplate[0]);
            Assert.That(sealedResult.GetSocket(0, 0).Lock, Is.EqualTo(SocketLock.Sealed));
        }

        [Test]
        public void WorldSpace_BlocksPlacement()
        {
            SocketResolution result = new SocketResolver(3, 30).Resolve(3, new[] { Hub(1, 0, 0) }, new[] { Corridor() }, new BlockedEastSpace());
            AssertValid(result, 3);
            foreach (SocketPiece piece in result.Pieces)
            {
                foreach (GridBox box in piece.Boxes) Assert.That(box.MinX < 64 || piece.Template < 0, $"{box}");
            }

            Assert.That(result.GetSocket(0, 0).LockReason, Is.EqualTo("uyumlu parça sığmadı"));
        }

        [Test]
        public void Resolution_IsAPureFunction_OfItsInputs()
        {
            var templates = new[] { Corridor(), Corner(), HatchRoom() };
            var resolver = new SocketResolver(4, 60);
            SocketResolution first = resolver.Resolve(42, new[] { Hub(100, 0, 0) }, templates);

            // Araya başka çözümler ve kapı açıp kapama girse de aynı sonuç (çözüm kapı durumunu görmez).
            resolver.Resolve(7, new[] { Hub(300, 64, 64) }, templates);
            var store = new DoorStateStore();
            store.Set(new CellPortal(0, 0, EdgeState.Door, 1, DoorState.Closed, true, null), DoorState.Open);
            SocketResolution again = new SocketResolver(4, 60).Resolve(42, new[] { Hub(100, 0, 0) }, new[] { HatchRoom(), Corner(), Corridor() });

            Assert.That(Describe(again, true), Is.EqualTo(Describe(first, true)), "şablon listesinin sırası sonucu değiştirdi");
            Assert.That(Describe(resolver.Resolve(42, new[] { Hub(100, 0, 0) }, templates), false), Is.EqualTo(Describe(first, false)));
        }

        // Şablon sırası listeye göre değişebilir; kimliği karşılaştırılır.
        private static string Describe(SocketResolution result, bool byId)
        {
            var text = new System.Text.StringBuilder();
            foreach (SocketPiece piece in result.Pieces)
            {
                text.Append(piece.Id).Append(byId ? "" : piece.Template.ToString()).Append(' ').Append(piece.QuarterTurns)
                    .Append(' ').Append(piece.OffsetX).Append(' ').Append(piece.OffsetY).Append(' ').Append(piece.OffsetZ).Append('\n');
            }

            foreach (SocketLink link in result.Links) text.Append(link).Append('\n');
            for (int p = 0; p < result.Pieces.Count; p++)
            {
                for (int s = 0; s < result.Pieces[p].Sockets.Count; s++) text.Append(result.GetSocket(p, s)).Append('\n');
            }

            return text.ToString();
        }

        [Test]
        public void GridBox_RotatesLikeSockets()
        {
            var box = new GridBox(0, 0, -16, 128, 48, 16);
            GridBox turned = box.Placed(1, 10, 0, 20);
            Assert.That(turned.MinX, Is.EqualTo(-16 + 10));
            Assert.That(turned.MaxX, Is.EqualTo(16 + 10));
            Assert.That(turned.MinZ, Is.EqualTo(0 + 20));
            Assert.That(turned.MaxZ, Is.EqualTo(128 + 20));
            SocketPiece.Rotate(128, 0, 1, out int x, out int z);
            Assert.That((x, z), Is.EqualTo((0, 128)));
            Assert.That(box.Placed(4, 0, 0, 0).MinZ, Is.EqualTo(-16));
        }
    }
}
