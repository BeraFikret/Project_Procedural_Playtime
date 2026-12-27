using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Kuralın şartları: verilen her alan sağlanmalıdır (VE). Boş liste / varsayılan değer "hepsi" demektir. Alanlar
    /// yalnızca GrowthQuery'den okunur (konum, kapının rolü, alan ve yol). Yol öğeleri şablon kimliği ya da
    /// "tag:etiket"tir. Kurulduktan sonra (katalog oluşunca) değiştirilmez.
    /// </summary>
    public sealed class LoreCondition
    {
        private static readonly string[] None = new string[0];

        /// <summary>Kapının arkasının alanı (tesis alanı kimliği).</summary>
        public string[] Areas { get; set; } = None;

        /// <summary>Kapının bulunduğu (ebeveynin) alanı.</summary>
        public string[] ParentAreas { get; set; } = None;

        /// <summary>Kapının rolü (tek harf, Facility.DoorRole: "R" oda, "T" destekli oda, "H" merkez...).</summary>
        public string[] Roles { get; set; } = None;

        public string[] SocketTypes { get; set; } = None;
        public string[] ParentTags { get; set; } = None;

        public int MinDepthMeters { get; set; } = int.MinValue;
        public int MaxDepthMeters { get; set; } = int.MaxValue;
        public int MinAccess { get; set; } = int.MinValue;
        public int MaxAccess { get; set; } = int.MaxValue;
        public int MinFloor { get; set; } = int.MinValue;
        public int MaxFloor { get; set; } = int.MaxValue;
        public int MinSectorRooms { get; set; } = int.MinValue;
        public int MaxSectorRooms { get; set; } = int.MaxValue;
        public int MinSkeletonDistance { get; set; } = int.MinValue;
        public int MaxSkeletonDistance { get; set; } = int.MaxValue;

        /// <summary>null: önemsiz; true/false: alan değişmeli / değişmemeli.</summary>
        public bool? AreaChanges { get; set; }

        /// <summary>null: önemsiz; true/false: erişim artmalı / artmamalı.</summary>
        public bool? AccessIncreases { get; set; }

        /// <summary>Yolun son PathWindow parçasından en az biri bunlardan biri.</summary>
        public string[] PathAny { get; set; } = None;
        public int PathWindow { get; set; }

        /// <summary>Yolun son StreakLength parçasının hepsi bunlardan (art arda).</summary>
        public string[] PathStreak { get; set; } = None;
        public int StreakLength { get; set; }

        /// <summary>&gt; 0 ise kural yalnızca yolun son N parçasında bulunan hedeflere uygulanır.</summary>
        public int TargetInPathWindow { get; set; }

        public static LoreCondition Always => new LoreCondition();

        public bool Matches(in GrowthQuery query)
        {
            if (query.DepthMeters < MinDepthMeters || query.DepthMeters > MaxDepthMeters) return false;
            if (!Contains(SocketTypes, query.SocketType) || !Contains(ParentTags, query.ParentTag)) return false;
            if (query.SkeletonDistance < MinSkeletonDistance || query.SkeletonDistance > MaxSkeletonDistance) return false;

            bool needsArea = Areas.Length > 0 || MinAccess != int.MinValue || MaxAccess != int.MaxValue;
            if (needsArea)
            {
                if (!query.HasArea || !Contains(Areas, query.AreaId)) return false;
                if (query.Access < MinAccess || query.Access > MaxAccess) return false;
            }

            if (ParentAreas.Length > 0 && (query.ParentAreaId == null || !Contains(ParentAreas, query.ParentAreaId))) return false;
            if (Roles.Length > 0 && !Contains(Roles, query.Role)) return false;
            if (query.Floor < MinFloor || query.Floor > MaxFloor) return false;
            if (query.SectorRooms < MinSectorRooms || query.SectorRooms > MaxSectorRooms) return false;
            if (AreaChanges.HasValue && query.AreaChanges != AreaChanges.Value) return false;
            if (AccessIncreases.HasValue && query.AccessIncreases != AccessIncreases.Value) return false;

            IReadOnlyList<IGrowthTemplate> path = query.Path;
            if (PathWindow > 0 && PathAny.Length > 0)
            {
                bool found = false;
                for (int i = 0; i < path.Count && i < PathWindow && !found; i++) found = MatchesAny(PathAny, path[i]);
                if (!found) return false;
            }

            if (StreakLength > 0 && PathStreak.Length > 0)
            {
                if (path.Count < StreakLength) return false;
                for (int i = 0; i < StreakLength; i++)
                {
                    if (!MatchesAny(PathStreak, path[i])) return false;
                }
            }

            return true;
        }

        /// <summary>Hedef şablon yolun son TargetInPathWindow parçasında mı (şart yoksa her zaman true)?</summary>
        public bool AppliesToTarget(in GrowthQuery query, IGrowthTemplate target)
        {
            if (TargetInPathWindow <= 0) return true;

            IReadOnlyList<IGrowthTemplate> path = query.Path;
            for (int i = 0; i < path.Count && i < TargetInPathWindow; i++)
            {
                if (path[i].Id == target.Id) return true;
            }

            return false;
        }

        /// <summary>Şablon kimlik ya da "tag:etiket" listesinden birine uyuyor mu ("*" her şey)?</summary>
        public static bool MatchesAny(string[] items, IGrowthTemplate template)
        {
            foreach (string item in items)
            {
                if (item == GrowthRule.Any) return true;
                if (item.StartsWith(GrowthRule.TagPrefix, StringComparison.Ordinal))
                {
                    int length = item.Length - GrowthRule.TagPrefix.Length;
                    if (length == template.Tag.Length &&
                        string.CompareOrdinal(item, GrowthRule.TagPrefix.Length, template.Tag, 0, length) == 0)
                    {
                        return true;
                    }
                }
                else if (item == template.Id)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Contains(string[] list, string value) => list.Length == 0 || Array.IndexOf(list, value) >= 0;
    }
}
