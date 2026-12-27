using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kurallara sorulan bağlam. Yalnızca kapının konumundan, kapının rolünden ve kapıya giden YOLDAN türer (dünyadaki
    /// toplam sayılardan değil): derinlik, soket türü, ebeveynin etiketi, iskeletten uzaklık, yolun son parçaları;
    /// tesiste ayrıca kapının alanı ve ebeveyninin alanı (erişimleriyle), kapının rolü, kat ve sektörün oda sayısı.
    /// </summary>
    public readonly struct GrowthQuery
    {
        private static readonly IGrowthTemplate[] NoPath = new IGrowthTemplate[0];

        /// <summary>Kapının y = 0'ın altındaki derinliği (metre, aşağı yuvarlanmış; yüzeyin üstünde 0).</summary>
        public int DepthMeters { get; }

        /// <summary>Ebeveynin etiketi: iskelette "shaft", "trunk", "spawn"; parçada şablonun etiketi.</summary>
        public string ParentTag { get; }

        public string SocketType { get; }

        /// <summary>İskeletten kaç parça uzakta (iskeletin kapısı 0, ilk parçanın kapısı 1).</summary>
        public int SkeletonDistance { get; }

        /// <summary>Yolun parçaları, en yakından (ebeveyn) geriye; en çok GrowthEngine.MaxPathLength.</summary>
        public IReadOnlyList<IGrowthTemplate> Path { get; }

        /// <summary>Tesiste kapının arkasının alanı (yoksa null).</summary>
        public string AreaId { get; }
        public int Access { get; }

        /// <summary>Kapının bulunduğu (ebeveynin) alanı (yoksa null).</summary>
        public string ParentAreaId { get; }
        public int ParentAccess { get; }

        /// <summary>Kapının rolü, tek harf (Facility.DoorRole); rolsüzse boş.</summary>
        public string Role { get; }

        public int Floor { get; }

        /// <summary>Kapının arkasındaki sektörün oda sayısı (ihtiyaç listesi); yoksa 0.</summary>
        public int SectorRooms { get; }

        public GrowthQuery(int depthMeters, string parentTag, string socketType)
            : this(depthMeters, parentTag, socketType, 0, null)
        {
        }

        public GrowthQuery(int depthMeters, string parentTag, string socketType, int skeletonDistance, IReadOnlyList<IGrowthTemplate> path,
            string areaId = null, int access = 0, string parentAreaId = null, int parentAccess = 0, string role = null, int floor = 0,
            int sectorRooms = 0)
        {
            DepthMeters = depthMeters;
            ParentTag = parentTag;
            SocketType = socketType;
            SkeletonDistance = skeletonDistance;
            Path = path ?? NoPath;
            AreaId = areaId;
            Access = access;
            ParentAreaId = parentAreaId;
            ParentAccess = parentAccess;
            Role = role ?? string.Empty;
            Floor = floor;
            SectorRooms = sectorRooms;
        }

        public bool HasArea => AreaId != null;

        /// <summary>Alan değişiyor mu (ebeveynin alanından farklı bir alana açılıyor)?</summary>
        public bool AreaChanges => AreaId != null && ParentAreaId != null && AreaId != ParentAreaId;

        /// <summary>Erişim artıyor mu?</summary>
        public bool AccessIncreases => AreaId != null && ParentAreaId != null && Access > ParentAccess;

        public override string ToString() => HasArea ? $"{AreaId} ({Role}), kat {Floor}" : $"{DepthMeters} m, {ParentTag}, {SocketType}";
    }
}
