using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Lore;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kurallara sorulan bağlam. Yalnızca kapının konumundan ve kapıya giden YOLDAN türer (dünyadaki toplam
    /// sayılardan değil): derinlik, bölge (katman, grup, departman, erişim), soket türü, ebeveynin etiketi ve bölgesi,
    /// iskeletten uzaklık (parça sayısı) ve yolun son parçaları.
    /// </summary>
    public readonly struct GrowthQuery
    {
        private static readonly IGrowthTemplate[] NoPath = new IGrowthTemplate[0];

        /// <summary>Kapının y = 0'ın altındaki derinliği (metre, aşağı yuvarlanmış; yüzeyin üstünde 0).</summary>
        public int DepthMeters { get; }

        /// <summary>Ebeveynin etiketi: iskelette "shaft", "trunk", "spawn"; parçada şablonun etiketi.</summary>
        public string ParentTag { get; }

        public string SocketType { get; }

        /// <summary>Kapının bölgesi: dış yüzünün 4 m önündeki nokta. Lore verisi yoksa geçersiz (IsValid false).</summary>
        public RegionLabel Region { get; }

        /// <summary>Ebeveynin bölgesi: parçada büyüdüğü kapının bölgesi, iskelette kapının 4 m içi.</summary>
        public RegionLabel ParentRegion { get; }

        /// <summary>İskeletten kaç parça uzakta (iskeletin kapısı 0, ilk parçanın kapısı 1).</summary>
        public int SkeletonDistance { get; }

        /// <summary>Yolun parçaları, en yakından (ebeveyn) geriye; en çok GrowthPath.MaxLength.</summary>
        public IReadOnlyList<IGrowthTemplate> Path { get; }

        public GrowthQuery(int depthMeters, string parentTag, string socketType)
            : this(depthMeters, parentTag, socketType, default, default, 0, null)
        {
        }

        public GrowthQuery(int depthMeters, string parentTag, string socketType, RegionLabel region, RegionLabel parentRegion,
            int skeletonDistance, IReadOnlyList<IGrowthTemplate> path)
        {
            DepthMeters = depthMeters;
            ParentTag = parentTag;
            SocketType = socketType;
            Region = region;
            ParentRegion = parentRegion;
            SkeletonDistance = skeletonDistance;
            Path = path ?? NoPath;
        }

        /// <summary>Grup değişiyor mu (ebeveynin grubundan farklı bir gruba açılıyor)?</summary>
        public bool GroupChanges => Region.IsValid && ParentRegion.IsValid && Region.GroupIndex != ParentRegion.GroupIndex;

        /// <summary>Erişim artıyor mu?</summary>
        public bool AccessIncreases => Region.IsValid && ParentRegion.IsValid && Region.Access > ParentRegion.Access;

        public override string ToString() => $"{DepthMeters} m, {ParentTag}, {SocketType}, {Region}";
    }
}
