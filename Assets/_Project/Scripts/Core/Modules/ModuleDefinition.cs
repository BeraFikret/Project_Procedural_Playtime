using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>
    /// Hazır oda (prefab) modülünün motor verisi. Birimler 1/16 m, yerel çerçeve pivottandır: pivot odanın iç
    /// zemininde, +Y yukarı. Her kutu bir odadır ve dış sınırıdır (duvar 0.25 m, döşeme 0.5 m, tavan 0.25 m
    /// dahil); kutu yüzleri 0.25 m ızgarasındadır. Soketler kutu yüzünde, dışarı bakar (konum dış yüz; duvarda Y
    /// açıklığın alt kenarı). İki kutunun değen yüzündeki eş soketler modül içi geçittir.
    /// <para>Değişmez. Doğrulama Validate'te; ModuleCatalog yalnızca geçerli modül kabul eder.</para>
    /// </summary>
    public sealed class ModuleDefinition
    {
        public const int WallUnits = 4;
        public const int WallCentimeters = 25;
        public const int FloorUnits = 8;
        public const int CeilingUnits = 4;
        public const int MinInteriorHalf = 16;

        private readonly GridBox[] boxes;
        private readonly Socket[] sockets;
        private readonly string[] socketNames;
        private readonly string[] tags;
        private readonly ModuleAiNode[] aiNodes;
        private readonly ModuleAiLink[] aiLinks;
        private readonly ModuleFurnitureSlot[] furniture;

        // Analyze'ın sonucu: her soketin kutusu ve (iç geçitse) eşi.
        private int[] socketBox;
        private int[] partner;
        private int[] external;

        public string Id { get; }
        public IReadOnlyList<GridBox> Boxes => boxes;
        public IReadOnlyList<Socket> Sockets => sockets;
        public IReadOnlyList<string> SocketNames => socketNames;
        public IReadOnlyList<string> Tags => tags;
        public ModuleDepthCurve DepthCurve { get; }

        /// <summary>Bir sitede en çok kaç kez yerleşir.</summary>
        public int MaxPerSite { get; }

        public IReadOnlyList<ModuleAiNode> AiNodes => aiNodes;
        public IReadOnlyList<ModuleAiLink> AiLinks => aiLinks;
        public IReadOnlyList<ModuleFurnitureSlot> FurnitureSlots => furniture;

        public ModuleDefinition(
            string id, IReadOnlyList<GridBox> boxes, IReadOnlyList<Socket> sockets, IReadOnlyList<string> socketNames = null,
            IReadOnlyList<string> tags = null, ModuleDepthCurve depthCurve = null, int maxPerSite = 1,
            IReadOnlyList<ModuleAiNode> aiNodes = null, IReadOnlyList<ModuleAiLink> aiLinks = null,
            IReadOnlyList<ModuleFurnitureSlot> furnitureSlots = null)
        {
            Id = id ?? string.Empty;
            this.boxes = Copy(boxes);
            this.sockets = Copy(sockets);
            this.socketNames = new string[this.sockets.Length];
            for (int i = 0; i < this.socketNames.Length; i++)
            {
                this.socketNames[i] = socketNames != null && i < socketNames.Count && !string.IsNullOrEmpty(socketNames[i])
                    ? socketNames[i]
                    : $"soket {i}";
            }

            this.tags = Copy(tags);
            DepthCurve = depthCurve ?? ModuleDepthCurve.Constant;
            MaxPerSite = maxPerSite;
            this.aiNodes = Copy(aiNodes);
            this.aiLinks = Copy(aiLinks);
            furniture = Copy(furnitureSlots);
        }

        public bool HasTag(string tag) => Array.IndexOf(tags, tag) >= 0;

        /// <summary>Kutunun sırası (soket i hangi odada).</summary>
        public int BoxOf(int socket)
        {
            RequireAnalyzed();
            return socketBox[socket];
        }

        /// <summary>Modül içi geçidin eşi; dış soketse -1.</summary>
        public int PartnerOf(int socket)
        {
            RequireAnalyzed();
            return partner[socket];
        }

        /// <summary>Dışa açılan soketlerin sırası (SocketTemplate'in soketleri bu sırayladır).</summary>
        public IReadOnlyList<int> ExternalSockets
        {
            get
            {
                RequireAnalyzed();
                return external;
            }
        }

        /// <summary>
        /// Modülü denetler; Türkçe hata listesi döner (boşsa geçerli). Hata yoksa soketlerin kutuları ve iç eşleri
        /// hesaplanmış olur.
        /// </summary>
        public List<string> Validate(SocketTypeCatalog catalog = null)
        {
            catalog = catalog ?? SocketTypeCatalog.Default;
            var errors = new List<string>();
            string who = string.IsNullOrEmpty(Id) ? "(adsız modül)" : Id;
            if (string.IsNullOrEmpty(Id)) errors.Add("Modülün kimliği (Module Id) boş.");
            if (boxes.Length == 0) errors.Add($"{who}: hacim yok; en az bir kutu gerekir.");
            if (MaxPerSite <= 0) errors.Add($"{who}: site başına sınır (Max Per Site) en az 1 olmalı.");

            for (int b = 0; b < boxes.Length; b++) CheckBox(who, b, errors);
            for (int a = 0; a < boxes.Length; a++)
            {
                for (int b = a + 1; b < boxes.Length; b++)
                {
                    if (boxes[a].Overlaps(boxes[b])) errors.Add($"{who}: {a}. ve {b}. kutu iç içe geçiyor; kutular yalnızca yüzleriyle değebilir.");
                }
            }

            if (errors.Count > 0) return errors;

            var boxOf = new int[sockets.Length];
            var partnerOf = new int[sockets.Length];
            for (int i = 0; i < sockets.Length; i++)
            {
                boxOf[i] = -1;
                partnerOf[i] = -1;
                CheckSocket(who, i, catalog, boxOf, errors);
            }

            if (errors.Count == 0) FindPartners(who, boxOf, partnerOf, errors);
            if (errors.Count == 0)
            {
                socketBox = boxOf;
                partner = partnerOf;
                var list = new List<int>();
                for (int i = 0; i < sockets.Length; i++) if (partner[i] < 0) list.Add(i);
                external = list.ToArray();
                if (external.Length == 0) errors.Add($"{who}: dışa açılan soket yok; modül dünyaya bağlanamaz.");

                // Açıklıklar odaya sığıyor mu (köşe payı, kapı kanatlarının kayma payı, delik payı)?
                if (errors.Count == 0)
                {
                    BuildRooms(boxes, sockets, null, null, catalog, errors);
                }
            }

            CheckAi(who, errors);
            CheckFurniture(who, errors);
            if (errors.Count > 0)
            {
                socketBox = null;
                partner = null;
                external = null;
            }

            return errors;
        }

        /// <summary>Doğrulanmış mı (Validate hatasız döndü mü)?</summary>
        public bool IsAnalyzed => socketBox != null;

        /// <summary>
        /// Kutuların odaları; açıklıklar soket sırasıyla eklenir. finalSockets null değilse kilit durumu oradan gelir
        /// (Sealed soket açıklık olmaz). openingIndex: soketin kendi odasındaki açıklık sırası (yoksa -1).
        /// </summary>
        internal PrismRoom[] BuildRooms(
            IReadOnlyList<GridBox> placedBoxes, IReadOnlyList<Socket> placedSockets, ulong[] ids, Socket[] finalSockets,
            SocketTypeCatalog catalog, List<string> errors, int[] openingIndex = null)
        {
            var rooms = new PrismRoom[placedBoxes.Count];
            for (int b = 0; b < rooms.Length; b++)
            {
                GridBox box = placedBoxes[b];
                rooms[b] = PrismRoom.CreateRectangle(
                    ids != null ? ids[b] : (ulong)b, (box.MinX + box.MaxX) / 2, (box.MinZ + box.MaxZ) / 2,
                    (box.MaxX - box.MinX) / 2 - WallUnits, (box.MaxZ - box.MinZ) / 2 - WallUnits, 0, box.MinY + FloorUnits,
                    box.MaxY - box.MinY - FloorUnits - CeilingUnits, wallCentimeters: WallCentimeters);
            }

            var counts = new int[rooms.Length];
            for (int i = 0; i < placedSockets.Count; i++)
            {
                if (openingIndex != null) openingIndex[i] = -1;
                Socket socket = finalSockets != null ? finalSockets[i] : placedSockets[i];
                if (socket.Lock == SocketLock.Sealed) continue;

                int b = socketBox[i];
                RoomOpening opening = ToOpening(placedSockets[i], placedBoxes[b]);
                if (socket.Lock == SocketLock.Locked) opening = opening.Locked(socket.LockReason ?? "kilitli");
                string problem = rooms[b].WhyNotOpening(opening, catalog);
                if (problem != null)
                {
                    string message = $"{Id}: '{socketNames[i]}' soketi odaya sığmıyor: {problem}.";
                    if (errors == null) throw new InvalidOperationException(message);
                    errors.Add(message);
                    continue;
                }

                rooms[b] = rooms[b].WithOpening(opening, catalog);
                if (openingIndex != null) openingIndex[i] = counts[b];
                counts[b]++;
            }

            return rooms;
        }

        /// <summary>Soketi Y çevresinde çeyrek tur döndürüp öteler (SocketPiece ile aynı kural).</summary>
        public static Socket Place(in Socket local, ulong id, int quarterTurns, int dx, int dy, int dz, int index)
        {
            SocketPiece.Rotate(local.X, local.Z, quarterTurns, out int x, out int z);
            bool swap = quarterTurns % 2 != 0 && (int)local.Facing > 3;
            return new Socket(
                id, local.Type, x + dx, local.Y + dy, z + dz, Socket.Rotate(local.Facing, quarterTurns),
                swap ? local.Height : local.Width, swap ? local.Width : local.Height, local.Tags, openingIndex: index);
        }

        // Soketten açıklık: yaw 0 dikdörtgen; kenarlar 0 güney, 1 doğu, 2 kuzey, 3 batı; kayma kenar yönünde.
        private static RoomOpening ToOpening(in Socket socket, in GridBox box)
        {
            int cx = (box.MinX + box.MaxX) / 2, cz = (box.MinZ + box.MaxZ) / 2;
            int sill = socket.Y - (box.MinY + FloorUnits);
            switch (socket.Facing)
            {
                case SocketFacing.East: return RoomOpening.InWall(socket.Type, 1, socket.Z - cz, sill, socket.Width, socket.Height);
                case SocketFacing.North: return RoomOpening.InWall(socket.Type, 2, cx - socket.X, sill, socket.Width, socket.Height);
                case SocketFacing.West: return RoomOpening.InWall(socket.Type, 3, cz - socket.Z, sill, socket.Width, socket.Height);
                case SocketFacing.South: return RoomOpening.InWall(socket.Type, 0, socket.X - cx, sill, socket.Width, socket.Height);
                case SocketFacing.Down: return RoomOpening.InFloor(socket.Type, socket.X - cx, socket.Z - cz, socket.Width, socket.Height);
                default: return RoomOpening.InCeiling(socket.Type, socket.X - cx, socket.Z - cz, socket.Width, socket.Height);
            }
        }

        private void CheckBox(string who, int b, List<string> errors)
        {
            GridBox box = boxes[b];
            if (box.MinX % Socket.Grid != 0 || box.MinY % Socket.Grid != 0 || box.MinZ % Socket.Grid != 0 ||
                box.MaxX % Socket.Grid != 0 || box.MaxY % Socket.Grid != 0 || box.MaxZ % Socket.Grid != 0)
            {
                errors.Add($"{who}: {b}. kutu 0.25 m ızgarasında değil ({Meters(box)}); kutu yüzleri 0.25 m'nin katı olmalı.");
                return;
            }

            if ((box.MaxX - box.MinX) / 2 - WallUnits < MinInteriorHalf || (box.MaxZ - box.MinZ) / 2 - WallUnits < MinInteriorHalf)
            {
                errors.Add($"{who}: {b}. kutu çok dar ({Meters(box)}); iç ölçü en az 2 x 2 m olmalı (duvarlarla 2.5 m).");
            }

            int height = box.MaxY - box.MinY - FloorUnits - CeilingUnits;
            if (height < PrismRoom.MinHeight || height > PrismRoom.MaxHeight)
            {
                errors.Add($"{who}: {b}. kutunun iç yüksekliği {height / 16.0:F2} m; 2.5 ile 40 m arasında olmalı (kutu = iç + 0.5 m döşeme + 0.25 m tavan).");
            }

            if (box.MinY != -FloorUnits)
            {
                errors.Add($"{who}: {b}. kutunun altı {box.MinY / 16.0:F2} m; pivot iç zeminde olmalı, kutunun altı -0.5 m (döşeme).");
            }
        }

        private void CheckSocket(string who, int i, SocketTypeCatalog catalog, int[] boxOf, List<string> errors)
        {
            Socket s = sockets[i];
            string name = $"{who}: '{socketNames[i]}' soketi";
            if (!catalog.TryGet(s.Type, out SocketTypeDefinition type))
            {
                errors.Add($"{name}: bilinmeyen soket türü '{s.Type}'.");
                return;
            }

            if (s.Facing == SocketFacing.Angled)
            {
                errors.Add($"{name}: yönü eksenlere hizalı değil; soket ileri yönü (mavi ok) duvara dik, dışarı bakmalı.");
                return;
            }

            if (!s.IsOnGrid)
            {
                errors.Add($"{name}: 0.25 m ızgarasında değil (konum {s.X / 16.0:F3}, {s.Y / 16.0:F3}, {s.Z / 16.0:F3} m).");
                return;
            }

            bool horizontal = s.Facing == SocketFacing.Up || s.Facing == SocketFacing.Down;
            if (horizontal != type.IsHorizontal)
            {
                errors.Add(type.IsHorizontal
                    ? $"{name}: '{s.Type}' zemin ya da tavana konur; ileri yönü aşağı ya da yukarı bakmalı."
                    : $"{name}: '{s.Type}' duvara konur; ileri yönü yatay ve dışarı bakmalı.");
                return;
            }

            bool onPlane = false;
            for (int b = 0; b < boxes.Length; b++)
            {
                if (OnFace(boxes[b], s, out bool facesOut))
                {
                    if (facesOut)
                    {
                        boxOf[i] = b;
                        return;
                    }

                    onPlane = true;
                }
            }

            errors.Add(onPlane
                ? $"{name}: duvara bakmıyor; ileri yönü (mavi ok) odanın dışına bakmalı."
                : $"{name}: hacmin dışında; soket bir kutunun dış yüzünde (duvar, zemin ya da tavan yüzü) olmalı.");
        }

        // Soket kutunun bir yüzünde mi; o yüzün dış normaline mi bakıyor? Duvar soketinde Y iç yüksekliktedir.
        private static bool OnFace(in GridBox box, in Socket s, out bool facesOut)
        {
            facesOut = false;
            bool insideX = s.X > box.MinX && s.X < box.MaxX;
            bool insideZ = s.Z > box.MinZ && s.Z < box.MaxZ;
            bool wallY = s.Y >= box.MinY + FloorUnits && s.Y < box.MaxY - CeilingUnits;
            if ((s.X == box.MaxX || s.X == box.MinX) && insideZ && wallY)
            {
                facesOut = s.Facing == (s.X == box.MaxX ? SocketFacing.East : SocketFacing.West);
                return true;
            }

            if ((s.Z == box.MaxZ || s.Z == box.MinZ) && insideX && wallY)
            {
                facesOut = s.Facing == (s.Z == box.MaxZ ? SocketFacing.North : SocketFacing.South);
                return true;
            }

            if ((s.Y == box.MinY || s.Y == box.MaxY) && insideX && insideZ)
            {
                facesOut = s.Facing == (s.Y == box.MaxY ? SocketFacing.Up : SocketFacing.Down);
                return true;
            }

            return false;
        }

        // Değen yüzdeki soket iç geçittir; öbür kutuda tam eşi olmalı.
        private void FindPartners(string who, int[] boxOf, int[] partnerOf, List<string> errors)
        {
            for (int i = 0; i < sockets.Length; i++)
            {
                Socket s = sockets[i];
                Step(s.Facing, out int sx, out int sy, out int sz);
                int px = s.X + sx, py = s.Y + sy + (sy == 0 ? 1 : 0), pz = s.Z + sz;
                int inside = -1;
                for (int b = 0; b < boxes.Length; b++)
                {
                    if (b == boxOf[i]) continue;

                    GridBox box = boxes[b];
                    if (px >= box.MinX && px < box.MaxX && py >= box.MinY && py < box.MaxY && pz >= box.MinZ && pz < box.MaxZ) inside = b;
                }

                if (inside < 0) continue;

                for (int j = 0; j < sockets.Length; j++)
                {
                    if (j != i && boxOf[j] == inside && s.Matches(sockets[j])) partnerOf[i] = j;
                }

                if (partnerOf[i] < 0)
                {
                    errors.Add($"{who}: '{socketNames[i]}' soketi {inside}. kutuya açılıyor ama orada eşi yok; değen yüzde iki soket aynı yerde, zıt yönde, aynı tür ve ölçüde olmalı.");
                }
            }
        }

        private static void Step(SocketFacing facing, out int x, out int y, out int z)
        {
            x = facing == SocketFacing.East ? 1 : facing == SocketFacing.West ? -1 : 0;
            y = facing == SocketFacing.Up ? 1 : facing == SocketFacing.Down ? -1 : 0;
            z = facing == SocketFacing.North ? 1 : facing == SocketFacing.South ? -1 : 0;
        }

        private void CheckAi(string who, List<string> errors)
        {
            for (int i = 0; i < aiNodes.Length; i++)
            {
                ModuleAiNode node = aiNodes[i];
                if (!InsideInterior(node.X, node.Y, node.Z))
                {
                    errors.Add($"{who}: '{node.Name}' yapay zekâ düğümü odanın içinde değil ({node.X / 16.0:F2}, {node.Y / 16.0:F2}, {node.Z / 16.0:F2} m).");
                }
            }

            foreach (ModuleAiLink link in aiLinks)
            {
                if (link.From < 0 || link.From >= aiNodes.Length || link.To < 0 || link.To >= aiNodes.Length || link.From == link.To)
                {
                    errors.Add($"{who}: yapay zekâ bağı {link} geçersiz düğüme gidiyor.");
                }
            }
        }

        private void CheckFurniture(string who, List<string> errors)
        {
            foreach (ModuleFurnitureSlot slot in furniture)
            {
                GridBox f = slot.Box;
                if (!InsideInterior(f.MinX, f.MinY, f.MinZ) || !InsideInterior(f.MaxX - 1, f.MaxY - 1, f.MaxZ - 1))
                {
                    errors.Add($"{who}: '{slot.Name}' mobilya yuvası odanın içinde değil ({Meters(f)}).");
                }
            }
        }

        private bool InsideInterior(int x, int y, int z)
        {
            foreach (GridBox box in boxes)
            {
                if (x >= box.MinX + WallUnits && x <= box.MaxX - WallUnits && y >= box.MinY + FloorUnits &&
                    y <= box.MaxY - CeilingUnits && z >= box.MinZ + WallUnits && z <= box.MaxZ - WallUnits)
                {
                    return true;
                }
            }

            return false;
        }

        private void RequireAnalyzed()
        {
            if (socketBox == null) throw new InvalidOperationException($"{Id}: modül doğrulanmadı (önce Validate).");
        }

        private static string Meters(in GridBox box) =>
            $"x {box.MinX / 16.0:F2}..{box.MaxX / 16.0:F2}, y {box.MinY / 16.0:F2}..{box.MaxY / 16.0:F2}, z {box.MinZ / 16.0:F2}..{box.MaxZ / 16.0:F2} m";

        private static T[] Copy<T>(IReadOnlyList<T> source)
        {
            if (source == null) return new T[0];

            var copy = new T[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }

        public override string ToString() => Id;
    }
}
