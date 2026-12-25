using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Lab'ın veri tablosu: bölümler (kademe kademe), oda tipleri, mobilya parçaları, galeri odası, koridor
    /// genişlikleri ve iskelet adları. Üretim enum/switch yerine buradan okur; varsayılan tablo DefaultLabCatalog'dadır.
    /// Değişmez; thread-safe'tir.
    /// </summary>
    public sealed class LabCatalog
    {
        public const int TierCount = 3;

        private readonly LabDepartmentType[] departments;
        private readonly LabDepartmentType[][] byTier;
        private readonly int[] corridorWidths;
        private readonly string[] skeletonNames;
        private readonly Dictionary<string, FurniturePiece> furniture = new Dictionary<string, FurniturePiece>();
        private readonly Dictionary<string, LabRoomType> roomTypes = new Dictionary<string, LabRoomType>();
        private readonly string[] furnitureNames;

        /// <summary>Oyunun varsayılan tablosu (M6b'deki içerik, birebir).</summary>
        public static LabCatalog Default { get; } = DefaultLabCatalog.Create();

        public IReadOnlyList<LabDepartmentType> Departments => departments;

        /// <summary>İki katlı salona bakan galeri odasının tipi.</summary>
        public LabRoomType GalleryRoom { get; }

        /// <summary>Bütün mobilya adları (model eşleme tablosu için; yayımlanan ad değişmez).</summary>
        public IReadOnlyList<string> FurnitureNames => furnitureNames;

        /// <param name="departments">Bölümler; her kademede en az bir tane. Kademe içindeki sıra seçimde kullanılır.</param>
        /// <param name="corridorWidths">Kademe başına koridor genişliği (metre).</param>
        /// <param name="skeletonNames">LabSkeletonKind sırasıyla Türkçe adlar.</param>
        public LabCatalog(
            IReadOnlyList<LabDepartmentType> departments, LabRoomType galleryRoom, IReadOnlyList<int> corridorWidths,
            IReadOnlyList<string> skeletonNames, IReadOnlyList<FurniturePiece> furniturePieces)
        {
            if (departments == null || departments.Count == 0) throw new ArgumentException("En az bir bölüm gerekir.", nameof(departments));
            if (corridorWidths == null || corridorWidths.Count != TierCount) throw new ArgumentException("Her kademeye bir koridor genişliği.", nameof(corridorWidths));
            if (skeletonNames == null || skeletonNames.Count != 3) throw new ArgumentException("Üç iskelet adı gerekir.", nameof(skeletonNames));

            this.departments = new LabDepartmentType[departments.Count];
            var tiers = new List<LabDepartmentType>[TierCount];
            for (int t = 0; t < TierCount; t++) tiers[t] = new List<LabDepartmentType>();
            var ids = new HashSet<string>();
            for (int i = 0; i < departments.Count; i++)
            {
                LabDepartmentType department = departments[i];
                if (!ids.Add(department.Id)) throw new ArgumentException($"Bölüm kimliği tekrar ediyor: {department.Id}", nameof(departments));

                this.departments[i] = department;
                tiers[department.Tier].Add(department);
                AddRoom(department.TallRoom);
                foreach (LabRoomType room in department.Rooms) AddRoom(room);
            }

            byTier = new LabDepartmentType[TierCount][];
            for (int t = 0; t < TierCount; t++)
            {
                if (tiers[t].Count == 0) throw new ArgumentException($"{t}. kademede bölüm yok.", nameof(departments));
                byTier[t] = tiers[t].ToArray();
            }

            GalleryRoom = galleryRoom ?? throw new ArgumentNullException(nameof(galleryRoom));
            AddRoom(galleryRoom);
            this.corridorWidths = new int[TierCount];
            for (int t = 0; t < TierCount; t++) this.corridorWidths[t] = corridorWidths[t];
            this.skeletonNames = new string[3];
            for (int i = 0; i < 3; i++) this.skeletonNames[i] = skeletonNames[i];

            var names = new List<string>();
            foreach (FurniturePiece piece in furniturePieces ?? new FurniturePiece[0])
            {
                if (furniture.ContainsKey(piece.Name)) throw new ArgumentException($"Mobilya adı tekrar ediyor: {piece.Name}", nameof(furniturePieces));
                furniture.Add(piece.Name, piece);
                names.Add(piece.Name);
            }

            foreach (LabRoomType room in roomTypes.Values) RequireFurniture(room);
            furnitureNames = names.ToArray();
        }

        /// <summary>Kademedeki bölüm sayısı.</summary>
        public int DepartmentCountInTier(int tier) => byTier[tier].Length;

        /// <summary>Kademedeki bölüm (index 0'dan).</summary>
        public LabDepartmentType InTier(int tier, int index) => byTier[tier][index];

        /// <summary>Bloğun koridor genişliği (metre).</summary>
        public int CorridorWidthMeters(int tier) => corridorWidths[tier];

        public string SkeletonName(LabSkeletonKind skeleton) => skeletonNames[(int)skeleton];

        public bool TryGetRoomType(string id, out LabRoomType type) => roomTypes.TryGetValue(id ?? string.Empty, out type);

        public bool TryGetFurniture(string name, out FurniturePiece piece) => furniture.TryGetValue(name ?? string.Empty, out piece);

        private void AddRoom(LabRoomType room)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (roomTypes.TryGetValue(room.Id, out LabRoomType existing))
            {
                if (!ReferenceEquals(existing, room)) throw new ArgumentException($"Oda tipi kimliği iki farklı tipte: {room.Id}");
                return;
            }

            roomTypes.Add(room.Id, room);
        }

        // Odaların kullandığı her parça tabloda olmalı (model eşlemesi adla yapılır).
        private void RequireFurniture(LabRoomType room)
        {
            foreach (FurniturePiece piece in room.BackRow) Require(room, piece);
            if (room.SideRow.HasValue) Require(room, room.SideRow.Value);
            if (room.CenterPiece.HasValue) Require(room, room.CenterPiece.Value);
        }

        private void Require(LabRoomType room, FurniturePiece piece)
        {
            if (!furniture.ContainsKey(piece.Name)) throw new ArgumentException($"{room.Id}: mobilya tabloda yok: {piece.Name}");
        }
    }
}
