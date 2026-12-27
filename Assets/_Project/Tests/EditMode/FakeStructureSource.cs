using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Elle kurulan hücre grafı: görünürlük ve sorgu testleri gerçek dünyaya bağlı kalmasın.</summary>
    internal sealed class FakeStructureSource : IStructureSource
    {
        private readonly List<StructureCell> cells = new List<StructureCell>();

        public int QueryCount { get; private set; }

        /// <summary>10 m arayla x boyunca dizilmiş 6 x 6 m odalar; kimlikler 1'den başlar.</summary>
        public FakeStructureSource(int count, params (int A, int EdgeA, int B, int EdgeB, EdgeState Kind, DoorState State)[] links)
        {
            var portalLinks = new PortalLink[links.Length];
            var rooms = new PrismRoom[count];
            for (int i = 0; i < count; i++) rooms[i] = PrismRoom.CreateRectangle((ulong)i + 1, i * 160, 0, 48, 48, 0, 0, 48);
            for (int i = 0; i < links.Length; i++)
            {
                (int a, int edgeA, int b, int edgeB, EdgeState kind, DoorState state) = links[i];
                portalLinks[i] = new PortalLink((ulong)a, edgeA, (ulong)b, edgeB, state);
                rooms[a - 1] = rooms[a - 1].WithEdge(edgeA, kind);
                rooms[b - 1] = rooms[b - 1].WithEdge(edgeB, kind);
            }

            foreach (PrismRoom room in rooms) cells.Add(new StructureCell(room.Id, CellKind.Room, room, null, portalLinks));
        }

        public FakeStructureSource(params StructureCell[] cells)
        {
            this.cells.AddRange(cells);
        }

        public StructureCell this[int id] => cells[id - 1];

        public void Query(int worldSeed, Aabb bounds, List<StructureCell> output)
        {
            QueryCount++;
            output.Clear();
            foreach (StructureCell cell in cells) if (cell.Bounds.TouchesRegion(bounds)) output.Add(cell);
        }

        public bool TryGetLinkedCell(int worldSeed, StructureCell from, int portalIndex, out StructureCell linked)
        {
            CellPortal portal = from.Portals[portalIndex];
            linked = portal.HasLink ? cells.Find(c => c.Id == portal.LinkedCellId) : null;
            return linked != null;
        }

        public StructureCell Current(int worldSeed, StructureCell cell) => cell;
    }
}
