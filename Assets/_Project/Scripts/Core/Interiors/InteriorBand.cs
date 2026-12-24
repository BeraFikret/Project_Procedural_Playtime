using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>Bir bandın planı: parçalar (0 kule ya da bağlantı köprüsü) ve korkuluk açıklıkları.</summary>
    public sealed class InteriorBand
    {
        private readonly InteriorPiece[] pieces;
        private readonly InteriorOpening[] openings;

        public InteriorBandSpec Spec { get; }
        public IReadOnlyList<InteriorPiece> Pieces => pieces;
        public IReadOnlyList<InteriorOpening> Openings => openings;

        /// <summary>Bağlantı köprüsünün parça numarası; yoksa -1.</summary>
        public int Connector { get; }

        internal InteriorBand(InteriorBandSpec spec, InteriorPiece[] pieces, InteriorOpening[] openings, int connector)
        {
            Spec = spec;
            this.pieces = pieces;
            this.openings = openings;
            Connector = connector;
        }
    }
}
