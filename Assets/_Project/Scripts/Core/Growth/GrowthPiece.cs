using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kayıttaki bir büyüme satırının kurulmuş hali (kayıttan her zaman yeniden kurulabilir): hücre kimlikleri,
    /// dünyadaki kutuları, soketleri ve hücreleri. Çıkışlarından biri bağlanınca hücreleri yeni bağlantıyla, ilk
    /// istendiklerinde yeniden kurulur (kapının karar karesinde değil; geometri aynı kalır, yalnızca bağlantı değişir).
    /// Thread-safe değildir.
    /// </summary>
    public sealed class GrowthPiece
    {
        private readonly List<PortalLink> links = new List<PortalLink>();
        private StructureCell[] cells;
        private bool stale;

        public int Index { get; }
        public LedgerEntry Entry { get; }
        public IGrowthTemplate Template { get; }
        public GrowthShape Shape { get; }
        public ulong[] CellIds { get; }

        /// <summary>Dış soketler (biçimin sırasıyla; girişin kimliği ebeveynin kapısıdır).</summary>
        public GrowthSocket[] Sockets { get; }

        /// <summary>Kutuların dünya sınırları (çarpışma).</summary>
        public Aabb[] Boxes { get; }

        public Aabb Bounds { get; }

        public StructureCell[] Cells
        {
            get
            {
                if (stale)
                {
                    stale = false;
                    Rebuild();
                }

                return cells;
            }
        }

        /// <summary>
        /// Hücreler beklemeden kurulur mu? Değilse ağır kurulum arka planda başlatılır (taşıyıcı ayak); akış o kare
        /// hücreyi atlar. Bağlantı değişince yeniden kurulum ucuzdur (ağır kısım önbellekte).
        /// </summary>
        public bool CellsReady
        {
            get
            {
                if (!stale) return true;

                LedgerEntry e = Entry;
                if (Shape.IsBuildReady(CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ)) return true;

                Shape.PrefetchBuild(CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
                return false;
            }
        }

        /// <summary>Hazır modülse yerleşimi (prefab içeriği buradan); değilse null.</summary>
        public Modules.ModulePlacement ModulePlacement { get; }

        public IReadOnlyList<PortalLink> Links => links;

        /// <summary>Yolda bir önceki parça (kapısının sahibi); iskeletten büyüdüyse null. Kayda girerken yazılır.</summary>
        public GrowthPiece Parent { get; private set; }

        /// <summary>İskeletten kaç parça uzakta (iskeletin kapısından büyüyen 1).</summary>
        public int SkeletonDistance { get; private set; } = 1;

        internal void SetParent(GrowthPiece parent)
        {
            Parent = parent;
            SkeletonDistance = parent != null ? parent.SkeletonDistance + 1 : 1;
        }

        /// <summary>Merdiven boşluğu parçasıysa yerleşmiş boşluk (her çağrıda yeniden kurulur); değilse null.</summary>
        public Interiors.Stairwell CreateStairwell() => Shape is StairwellGrowthShape stairs
            ? stairs.CreateWell(CellIds[0], Entry.Frame, Entry.QuarterTurns, Entry.OffsetX, Entry.OffsetY, Entry.OffsetZ)
            : null;

        public GrowthPiece(int index, LedgerEntry entry, IGrowthTemplate template)
        {
            Index = index;
            Entry = entry;
            Template = template;
            Shape = ShapeOf(entry, template);
            GrowthFrame frame = entry.Frame;
            int t = entry.QuarterTurns, dx = entry.OffsetX, dy = entry.OffsetY, dz = entry.OffsetZ;

            CellIds = new ulong[Shape.CellCount];
            for (int c = 0; c < CellIds.Length; c++) CellIds[c] = CellIdOf(entry.SocketId, c);

            IReadOnlyList<Socket> local = Shape.Sockets;
            Sockets = new GrowthSocket[local.Count];
            for (int i = 0; i < local.Count; i++)
            {
                Socket q = local[i];
                SocketPiece.Rotate(q.X, q.Z, t, out int x, out int z);
                ulong cell = CellIds[Shape.CellOf(i)];
                int slot = Shape.SlotOf(i);
                ulong id = i == entry.EntrySocket ? entry.SocketId : DoorId.Create(cell, slot);
                Sockets[i] = new GrowthSocket(id, cell, slot, q.Type, Socket.Rotate(q.Facing, t), q.Width, q.Height, frame,
                    x + dx, q.Y + dy, z + dz);
            }

            Boxes = new Aabb[Shape.Boxes.Count];
            for (int b = 0; b < Boxes.Length; b++)
            {
                Boxes[b] = WorldBox(frame, Shape.Boxes[b].Placed(t, dx, dy, dz));
                Bounds = b == 0 ? Boxes[b] : Aabb.Union(Bounds, Boxes[b]);
            }

            if (Shape is ModuleGrowthShape module && template.Tag == GrowthTemplates.ModuleTag)
            {
                ModulePlacement = new Modules.ModulePlacement(module.Module, t, dx, frame.OriginY + dy, dz, CellIds, frame.OriginX,
                    frame.OriginZ);
            }

            int e = entry.EntrySocket;
            links.Add(new PortalLink(entry.SocketCell, entry.SocketSlot, Sockets[e].CellId, Sockets[e].Slot));

            // Biçim hücrelerinin kurulabildiğini zaten denediyse hücreler ilk istendiğinde kurulur.
            if (Shape.CellsProvenAtCreation) stale = true;
            else Rebuild();
        }

        /// <summary>Satırın biçimi: yerleşim metni varsa ondan (ILayoutTemplate), yoksa şablonun sürümü.</summary>
        public static GrowthShape ShapeOf(LedgerEntry entry, IGrowthTemplate template) =>
            entry.Layout != null && template is ILayoutTemplate layout ? layout.Build(entry.Layout) : template.GetVersion(entry.Version);

        /// <summary>Parçanın e. hücresinin kimliği: giriş soketinden türer (açılma sırasından bağımsız).</summary>
        public static ulong CellIdOf(ulong entrySocketId, int cell) =>
            WorldHash.Mix64(entrySocketId ^ WorldHash.Mix64(0x47524F5754480000UL + (ulong)cell)) | (1UL << 62);

        /// <summary>Yerel kutunun dünya sınırları.</summary>
        public static Aabb WorldBox(in GrowthFrame frame, in GridBox box) => new Aabb(
            new Vec3(frame.WorldX(box.MinX), StructureUnits.ToMeters(frame.WorldY(box.MinY)), frame.WorldZ(box.MinZ)),
            new Vec3(frame.WorldX(box.MaxX), StructureUnits.ToMeters(frame.WorldY(box.MaxY)), frame.WorldZ(box.MaxZ)));

        internal void AddLink(in PortalLink link)
        {
            links.Add(link);
            stale = true;
        }

        private void Rebuild()
        {
            LedgerEntry e = Entry;
            cells = Shape.Build(CellIds, e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ, links);
        }

        public override string ToString() => $"{Template.Id} s{Entry.Version} @ {Bounds}";
    }
}
