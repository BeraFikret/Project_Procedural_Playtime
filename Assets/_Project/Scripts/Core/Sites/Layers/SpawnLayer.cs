using System;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Kök sitede spawn kompleksi (TestComplex): şaftın üst bölümüne y = 0'da kapı, kutusu ayrılır, sabit
    /// hücreleri sitenin hücre listesinin başındadır. Diğer sitelerde bir şey yapmaz.
    /// </summary>
    public sealed class SpawnLayer : SiteLayer
    {
        // Spawn kompleksinin kutusu (site merkezine göre, 1/16 m): x -215..-125 m, z ±22 m, y -1..6 m.
        public const int SpawnBoxCenterX = -2720;
        public const int SpawnBoxHalfAlong = 720;
        public const int SpawnBoxHalfAcross = 352;
        public const int SpawnBoxBottom = -16;
        public const int SpawnBoxTop = 96;

        public override string Id => "spawn";

        public override int Order => 20;

        protected override void Plan(SiteContext context)
        {
            if (!context.Coord.IsRoot) return;

            context.SpawnPortal = context.Portals.Count;
            context.Portals.Add(new RampPortal(TestComplex.RootShaftDoorEdge, 0));
            context.Reserved.Add(ReservedShape.Box(
                SpawnBoxCenterX, 0, SpawnBoxHalfAlong, SpawnBoxHalfAcross, 0, SpawnBoxBottom, SpawnBoxTop));
        }

        protected override void Connect(SiteContext context)
        {
            if (!context.Coord.IsRoot) return;

            if (context.Shaft.PortalSlots[context.SpawnPortal] != TestComplex.RootShaftDoorEdge)
            {
                throw new InvalidOperationException("Spawn koridorunun kapısı kök şaftın üst bölümünde olmalı.");
            }

            context.ShaftLinks.Add(TestComplex.RootShaftLink);
        }

        // Sabit hücreler listenin başına: sorgu sırası bugünkü gibi (spawn, şaft, trunk'lar...).
        protected override void Build(SiteContext context)
        {
            if (context.Coord.IsRoot) context.Cells.InsertRange(0, TestComplex.FixedCells);
        }
    }
}
