using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>Bir kat-chunk'ı ilgilendiren en fazla iki rampa: aşağı inen ve üst kattan gelen.</summary>
    public readonly struct ChunkConnectors
    {
        /// <summary>Bu kattan aşağı inen rampa; zemin plakasında delik açar.</summary>
        public Ramp? Down { get; }

        /// <summary>Üst kattan bu kata inen rampa; tavanda delik açar.</summary>
        public Ramp? FromAbove { get; }

        public ChunkConnectors(Ramp? down, Ramp? fromAbove)
        {
            Down = down;
            FromAbove = fromAbove;
        }

        /// <summary>
        /// Yan yana iki hücrenin arasındaki kenara rampa kuralı karışıyor mu? Karışıyorsa wall sonucu verir.
        /// Şeridin içi ve açık ucu duvarsız, kalan çevresi (korkuluk) zorunlu duvardır.
        /// </summary>
        internal bool TryGetForcedEdge(CellCoord a, CellCoord b, out bool wall)
        {
            if (Down.HasValue)
            {
                Ramp ramp = Down.Value;
                if (TryGetStripEdge(ramp, ramp.TopCell, ramp.EntryCell, a, b, out wall)) return true;
            }

            if (FromAbove.HasValue)
            {
                Ramp ramp = FromAbove.Value;
                if (TryGetStripEdge(ramp, ramp.BottomCell, ramp.ExitCell, a, b, out wall)) return true;

                // İniş alanına değen her kenar açıktır; rampadan inen oyuncu duvara çarpmaz.
                if (ramp.IsLandingCell(a) || ramp.IsLandingCell(b)) return true;
            }

            wall = false;
            return false;
        }

        private static bool TryGetStripEdge(
            Ramp ramp, CellCoord openEnd, CellCoord outside, CellCoord a, CellCoord b, out bool wall)
        {
            wall = false;
            bool aInside = ramp.ContainsCell(a);
            bool bInside = ramp.ContainsCell(b);
            if (!aInside && !bInside) return false;
            if (aInside && bInside) return true;

            bool isOpenEnd = (a == openEnd && b == outside) || (b == openEnd && a == outside);
            wall = !isOpenEnd;
            return true;
        }
    }
}
