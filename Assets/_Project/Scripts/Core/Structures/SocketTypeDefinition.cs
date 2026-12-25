using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Soket türü (veri): geçiş ve görüş izni, kapağı var mı, varsayılan ölçü (cm). Yeni türler
    /// SocketTypeCatalog'a kayıt edilir; kod değişmez.
    /// </summary>
    public sealed class SocketTypeDefinition
    {
        /// <summary>Kararlı kimlik (ör. "door", "vent").</summary>
        public string Id { get; }

        /// <summary>İçinden geçilebilir mi (yürüme grafı)?</summary>
        public bool Passable { get; }

        /// <summary>Açıkken (ya da hep) görüş geçirir mi?</summary>
        public bool SeeThrough { get; }

        /// <summary>Açılıp kapanan kapağı (kapı kanadı, vent ızgarası, kapak) var mı?</summary>
        public bool HasCover { get; }

        /// <summary>Duvarda mı, zeminde/tavanda mı durur?</summary>
        public bool IsHorizontal { get; }

        public int DefaultWidth { get; }
        public int DefaultHeight { get; }

        /// <summary>Geometride hangi kenar durumuyla kesilir (Door, Window ya da Open).</summary>
        public EdgeState Cut { get; }

        /// <summary>Kapağın biçimi (kayar çift kanat, tek kapak ya da yok); ölçüleri CoverStandard'da.</summary>
        public CoverStyle Cover { get; }

        public SocketTypeDefinition(
            string id, bool passable, bool seeThrough, bool hasCover, bool isHorizontal, int defaultWidth, int defaultHeight,
            EdgeState cut, CoverStyle cover = CoverStyle.None)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Soket türünün kimliği boş olamaz.", nameof(id));
            if (cut == EdgeState.Solid) throw new ArgumentException("Soket türü duvarı kesmeli (Door, Window ya da Open).", nameof(cut));

            Id = id;
            Passable = passable;
            SeeThrough = seeThrough;
            HasCover = hasCover;
            IsHorizontal = isHorizontal;
            DefaultWidth = defaultWidth;
            DefaultHeight = defaultHeight;
            Cut = cut;
            Cover = hasCover ? (cover == CoverStyle.None ? CoverStyle.SlidingSingle : cover) : CoverStyle.None;
        }

        public override string ToString() => Id;
    }
}
