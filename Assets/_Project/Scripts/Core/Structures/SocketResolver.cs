using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Soketleri sabit ve deterministik bir sırayla çözer. Kuyruk: önce sabit parçaların soketleri (verildikleri
    /// sırayla), sonra her yeni parçanınkiler. Her açık soket için:
    /// 1) hizası, yönü, türü ve ölçüsü TAM tutan boş bir sokete bağlan;
    /// 2) olmazsa uyumlu, çakışmayan yeni bir parça yerleştir (derinlik ve sayı sınırlı; şablon sırası
    ///    hash'ten, ağırlıklı);
    /// 3) olmazsa kapaklı türde Locked, kapaksızda Sealed işaretle ve nedenini yaz.
    /// Saf fonksiyondur: (hash, sabit parçalar, şablonlar, dünya) aynıysa sonuç aynıdır.
    /// </summary>
    public sealed class SocketResolver
    {
        private readonly SocketTypeCatalog catalog;

        public int MaxDepth { get; }
        public int MaxPieces { get; }

        public SocketResolver(int maxDepth, int maxPieces, SocketTypeCatalog catalog = null)
        {
            if (maxDepth < 0) throw new ArgumentOutOfRangeException(nameof(maxDepth));
            if (maxPieces < 0) throw new ArgumentOutOfRangeException(nameof(maxPieces));

            MaxDepth = maxDepth;
            MaxPieces = maxPieces;
            this.catalog = catalog ?? SocketTypeCatalog.Default;
        }

        public SocketResolution Resolve(
            ulong hash, IReadOnlyList<SocketPiece> fixedPieces, IReadOnlyList<SocketTemplate> templates, ISocketSpace space = null)
        {
            var result = new SocketResolution();
            Resolve(hash, fixedPieces, templates, space, result);
            return result;
        }

        public void Resolve(
            ulong hash, IReadOnlyList<SocketPiece> fixedPieces, IReadOnlyList<SocketTemplate> templates, ISocketSpace space,
            SocketResolution result)
        {
            if (fixedPieces == null) throw new ArgumentNullException(nameof(fixedPieces));
            if (templates == null) throw new ArgumentNullException(nameof(templates));
            if (result == null) throw new ArgumentNullException(nameof(result));

            result.Clear();
            var ids = new HashSet<ulong>();
            foreach (SocketTemplate template in templates)
            {
                if (!ids.Add(template.IdHash)) throw new ArgumentException($"Şablon kimliği tekrar ediyor: {template.Id}", nameof(templates));
            }

            foreach (SocketPiece piece in fixedPieces) Add(result, piece);
            result.FixedCount = fixedPieces.Count;

            var counts = new int[templates.Count];
            var queue = new List<(int piece, int socket)>();
            for (int p = 0; p < result.PieceList.Count; p++)
            {
                for (int s = 0; s < result.PieceList[p].Sockets.Count; s++) queue.Add((p, s));
            }

            var candidates = new int[templates.Count];
            for (int q = 0; q < queue.Count; q++)
            {
                (int p, int s) = queue[q];
                if (result.PartnerPiece[p][s] >= 0 || result.Final[p][s].Lock != SocketLock.None) continue;

                Socket open = result.Final[p][s];
                if (TryLinkExisting(result, p, s, open)) continue;

                string reason = TryPlace(hash, result, p, s, open, templates, space, counts, candidates, queue);
                if (reason == null) continue;

                bool hasCover = catalog.TryGet(open.Type, out SocketTypeDefinition type) && type.HasCover;
                result.Final[p][s] = open.WithLock(hasCover ? SocketLock.Locked : SocketLock.Sealed, reason);
            }
        }

        // 1) Boş ve tam eşleşen soket (parça sırası, soket sırası).
        private static bool TryLinkExisting(SocketResolution result, int p, int s, in Socket open)
        {
            List<SocketPiece> pieces = result.PieceList;
            for (int other = 0; other < pieces.Count; other++)
            {
                if (other == p) continue;

                for (int t = 0; t < pieces[other].Sockets.Count; t++)
                {
                    if (result.PartnerPiece[other][t] >= 0 || result.Final[other][t].Lock != SocketLock.None) continue;
                    if (!open.Matches(result.Final[other][t])) continue;

                    Link(result, p, s, other, t);
                    return true;
                }
            }

            return false;
        }

        // 2) Yeni parça. Bağlanamazsa nedeni döner.
        private string TryPlace(
            ulong hash, SocketResolution result, int p, int s, in Socket open, IReadOnlyList<SocketTemplate> templates,
            ISocketSpace space, int[] counts, int[] candidates, List<(int, int)> queue)
        {
            if (!open.IsOnGrid) return "soket ızgarada değil (eğik duvar)";

            int depth = result.PieceList[p].Depth + 1;
            if (depth > MaxDepth) return "derinlik sınırı";
            if (result.PieceList.Count - result.FixedCount >= MaxPieces) return "parça sınırı";

            int count = OrderTemplates(hash, open, templates, candidates);
            bool anyCompatible = false;
            for (int c = 0; c < count; c++)
            {
                int index = candidates[c];
                SocketTemplate template = templates[index];
                if (counts[index] >= template.MaxCount) continue;

                for (int t = 0; t < template.Sockets.Count; t++)
                {
                    Socket local = template.Sockets[t];
                    for (int turns = 0; turns < 4; turns++)
                    {
                        if (!Fits(open, local, turns)) continue;

                        anyCompatible = true;
                        SocketPiece.Rotate(local.X, local.Z, turns, out int rx, out int rz);
                        int dx = open.X - rx, dy = open.Y - local.Y, dz = open.Z - rz;
                        ulong id = WorldHash.Mix64(open.Id ^ template.IdHash);
                        SocketPiece piece = SocketPiece.Place(template, index, id, turns, dx, dy, dz, depth);
                        if (!IsFree(result, piece, space)) continue;

                        int added = Add(result, piece);
                        counts[index]++;
                        Link(result, p, s, added, t);
                        for (int k = 0; k < piece.Sockets.Count; k++) queue.Add((added, k));
                        return null;
                    }
                }
            }

            return anyCompatible ? "uyumlu parça sığmadı" : "eşleşen soket ya da uyumlu parça yok";
        }

        // Şablonlar hash'ten ağırlıklı sırayla: anahtar = rastgele / ağırlık (küçük önce); eşitlikte kimlik hash'i,
        // sonra liste sırası (Array.Sort kararsızdır, eşitlik açıkça çözülür).
        private static int OrderTemplates(ulong hash, in Socket open, IReadOnlyList<SocketTemplate> templates, int[] candidates)
        {
            int count = templates.Count;
            var keys = new ulong[count];
            for (int i = 0; i < count; i++)
            {
                candidates[i] = i;
                ulong draw = WorldHash.Mix64(hash ^ WorldHash.Mix64(open.Id ^ templates[i].IdHash));
                keys[i] = (draw >> 16) / (ulong)templates[i].Weight;
            }

            // Ekleme sıralaması: az şablon için yeterli, kararlı.
            for (int i = 1; i < count; i++)
            {
                ulong key = keys[i];
                int candidate = candidates[i];
                int j = i - 1;
                while (j >= 0 && Before(key, candidate, keys[j], candidates[j], templates))
                {
                    keys[j + 1] = keys[j];
                    candidates[j + 1] = candidates[j];
                    j--;
                }

                keys[j + 1] = key;
                candidates[j + 1] = candidate;
            }

            return count;
        }

        private static bool Before(ulong keyA, int a, ulong keyB, int b, IReadOnlyList<SocketTemplate> templates)
        {
            if (keyA != keyB) return keyA < keyB;
            ulong idA = templates[a].IdHash, idB = templates[b].IdHash;
            return idA != idB ? idA < idB : a < b;
        }

        // Yerel soket, çeyrek turdan sonra açık sokete tam karşı bakıyor mu (yön, tür, ölçü, etiket)?
        private static bool Fits(in Socket open, in Socket local, int turns)
        {
            SocketFacing facing = Socket.Rotate(local.Facing, turns);
            if (facing != Socket.Opposite(open.Facing) || local.Type != open.Type) return false;

            bool swap = turns % 2 != 0 && (int)local.Facing > 3;
            int width = swap ? local.Height : local.Width, height = swap ? local.Width : local.Height;
            return width == open.Width && height == open.Height && open.TagsCompatible(local);
        }

        private static bool IsFree(SocketResolution result, SocketPiece piece, ISocketSpace space)
        {
            foreach (GridBox box in piece.Boxes)
            {
                if (space != null && !space.IsFree(box)) return false;

                foreach (SocketPiece other in result.PieceList)
                {
                    foreach (GridBox placed in other.Boxes)
                    {
                        if (box.Overlaps(placed)) return false;
                    }
                }
            }

            return true;
        }

        private static int Add(SocketResolution result, SocketPiece piece)
        {
            result.PieceList.Add(piece);
            int n = piece.Sockets.Count;
            var partnerPiece = new int[n];
            var partnerSocket = new int[n];
            var final = new Socket[n];
            for (int i = 0; i < n; i++)
            {
                partnerPiece[i] = -1;
                partnerSocket[i] = -1;
                final[i] = piece.Sockets[i];
            }

            result.PartnerPiece.Add(partnerPiece);
            result.PartnerSocket.Add(partnerSocket);
            result.Final.Add(final);
            return result.PieceList.Count - 1;
        }

        private static void Link(SocketResolution result, int pa, int sa, int pb, int sb)
        {
            result.PartnerPiece[pa][sa] = pb;
            result.PartnerSocket[pa][sa] = sb;
            result.PartnerPiece[pb][sb] = pa;
            result.PartnerSocket[pb][sb] = sa;
            result.LinkList.Add(new SocketLink(pa, sa, pb, sb));
        }
    }
}
