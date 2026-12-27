using System;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Kapının hücresi ve portal numarası; parça hücresi kayıttan güncel haliyle okunur.</summary>
    internal readonly struct GrowthDoorRef
    {
        private readonly StructureCell skeleton;

        public ulong CellId { get; }
        public int Slot { get; }
        public bool IsPiece => skeleton == null;

        public GrowthDoorRef(StructureCell skeleton, ulong cellId, int slot)
        {
            this.skeleton = skeleton;
            CellId = cellId;
            Slot = slot;
        }

        public StructureCell Resolve(GrowthEngine engine)
        {
            if (skeleton != null) return skeleton;
            if (!engine.Ledger.TryGetCell(CellId, out StructureCell cell)) throw new InvalidOperationException($"{CellId:X} kayıtta yok");
            return cell;
        }

        public override string ToString() => $"{(IsPiece ? "parça" : "iskelet")} hücre {CellId:X} yuva {Slot}";
    }
}
