using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Modules
{
    /// <summary>
    /// Dünyaya yerleşmiş modül: hangi modül, Y çevresinde kaç çeyrek tur ((x, z) -> (-z, x)), pivotun konumu
    /// (1/16 m; X ve Z büyüme çerçevesine göre, Y dünyada), çerçevenin başlangıcı (metre) ve kutularının hücre
    /// kimlikleri. Görünüm (prefab içeriği) ve yapay zekâ buradan okur.
    /// </summary>
    public sealed class ModulePlacement
    {
        private readonly ulong[] cellIds;

        public ModuleDefinition Module { get; }
        public int QuarterTurns { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int OffsetZ { get; }

        /// <summary>Büyüme çerçevesinin başlangıcı (metre); OffsetX/OffsetZ buna eklenir.</summary>
        public double OriginXMeters { get; }
        public double OriginZMeters { get; }

        /// <summary>Kutu sırasıyla hücre kimlikleri.</summary>
        public IReadOnlyList<ulong> CellIds => cellIds;

        public ModulePlacement(
            ModuleDefinition module, int quarterTurns, int offsetX, int offsetY, int offsetZ, ulong[] cellIds,
            double originXMeters = 0.0, double originZMeters = 0.0)
        {
            OriginXMeters = originXMeters;
            OriginZMeters = originZMeters;
            Module = module;
            QuarterTurns = (quarterTurns % 4 + 4) % 4;
            OffsetX = offsetX;
            OffsetY = offsetY;
            OffsetZ = offsetZ;
            this.cellIds = (ulong[])cellIds.Clone();
        }

        /// <summary>Pivotun dünya konumu (metre).</summary>
        public Vec3 PivotMeters => new Vec3(OriginXMeters + StructureUnits.ToMeters(OffsetX), StructureUnits.ToMeters(OffsetY),
            OriginZMeters + StructureUnits.ToMeters(OffsetZ));

        public bool OwnsCell(ulong id)
        {
            foreach (ulong cellId in cellIds) if (cellId == id) return true;
            return false;
        }

        /// <summary>Yerel noktanın konumu (1/16 m; X ve Z çerçeveye göre).</summary>
        public void ToWorld(int x, int y, int z, out int wx, out int wy, out int wz)
        {
            SocketPiece.Rotate(x, z, QuarterTurns, out int rx, out int rz);
            wx = rx + OffsetX;
            wy = y + OffsetY;
            wz = rz + OffsetZ;
        }

        /// <summary>Yapay zekâ düğümünün dünya konumu (metre).</summary>
        public Vec3 AiNodeMeters(int index)
        {
            ModuleAiNode node = Module.AiNodes[index];
            ToWorld(node.X, node.Y, node.Z, out int x, out int y, out int z);
            return new Vec3(OriginXMeters + StructureUnits.ToMeters(x), StructureUnits.ToMeters(y), OriginZMeters + StructureUnits.ToMeters(z));
        }

        /// <summary>Mobilya yuvasının kutusu (1/16 m; X ve Z çerçeveye göre).</summary>
        public GridBox FurnitureBox(int index) => Module.FurnitureSlots[index].Box.Placed(QuarterTurns, OffsetX, OffsetY, OffsetZ);

        public override string ToString() => $"{Module.Id} @ {OffsetX},{OffsetY},{OffsetZ} x{QuarterTurns}";
    }
}
