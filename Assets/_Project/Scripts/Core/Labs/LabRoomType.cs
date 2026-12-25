using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Lab odasının tipi (veri): kararlı kimlik, Türkçe ad, büyük salon eşiği ve mobilya şablonu (arka duvar sırası,
    /// yan duvar parçası, orta parça).
    /// </summary>
    public sealed class LabRoomType
    {
        private readonly FurniturePiece[] backRow;

        public string Id { get; }
        public string Name { get; }

        /// <summary>
        /// Tip bu eşikten küçük yuvada bölümün ilk tipine düşer. Eski kodla aynı karşılaştırma: yuvanın alanı
        /// (1/16 m)² biriminde bu sayıyla karşılaştırılır (bkz. DESIGN.md, bilinen sınır).
        /// </summary>
        public int MinArea { get; }

        /// <summary>Arka duvar boyunca dizilecek parçalar (sırayla, yer kalana kadar tekrar).</summary>
        public IReadOnlyList<FurniturePiece> BackRow => backRow;

        /// <summary>Yan duvarlar boyunca (açıklığı olmayan yanlarda) dizilecek parça; yoksa null.</summary>
        public FurniturePiece? SideRow { get; }

        /// <summary>Odanın ortasına tek parça (oda yeterince büyükse); yoksa null.</summary>
        public FurniturePiece? CenterPiece { get; }

        public LabRoomType(
            string id, string name, IReadOnlyList<FurniturePiece> backRow, FurniturePiece? sideRow = null,
            FurniturePiece? centerPiece = null, int minArea = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Oda tipinin kimliği boş olamaz.", nameof(id));
            if (backRow == null || backRow.Count == 0) throw new ArgumentException($"{id}: arka duvar sırası boş olamaz.", nameof(backRow));

            Id = id;
            Name = name ?? id;
            this.backRow = new FurniturePiece[backRow.Count];
            for (int i = 0; i < backRow.Count; i++) this.backRow[i] = backRow[i];
            SideRow = sideRow;
            CenterPiece = centerPiece;
            MinArea = minArea;
        }

        public override string ToString() => Id;
    }
}
