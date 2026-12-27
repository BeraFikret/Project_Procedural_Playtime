using System;
using ProjectProceduralPlaytime.Core.Lore;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te bir kural satırı (Inspector): şart, etki, gerekçe. Boş liste ve iki 0 "hepsi / şart yok" demektir.
    /// Core karşılığı LoreRule ve LoreCondition.
    /// </summary>
    [Serializable]
    public sealed class LoreRuleData
    {
        public string id;
        [UnityEngine.Tooltip("Tek cümle Türkçe gerekçe (HUD'da görünür).")]
        public string reason;
        public LoreEffect effect;
        [UnityEngine.Tooltip("Şablon kimliği, 'tag:etiket' ya da '*'.")]
        public string[] targets = new string[0];
        [UnityEngine.Tooltip("Çarpan (Multiply), binde: 3000 = x3, 100 = x0.1.")]
        public int factorPerMille = LoreRule.PerMille;
        public int priority;
        [UnityEngine.Tooltip("Note etkisinde açıklamaya düşen işaret.")]
        public string mark;

        [UnityEngine.Tooltip("Kapının arkasındaki alan (AreaAsset kimliği).")]
        public string[] areas = new string[0];
        public string[] parentAreas = new string[0];
        [UnityEngine.Tooltip("Kapı rolü harfi: R oda, T destekli oda, U destek, H merkez, E koridor ucu, K bağlantı …")]
        public string[] roles = new string[0];
        public string[] socketTypes = new string[0];
        public string[] parentTags = new string[0];
        [UnityEngine.Tooltip("Derinlik aralığı (metre); ikisi de 0 ise şart yok.")]
        public int minDepthMeters;
        public int maxDepthMeters;
        [UnityEngine.Tooltip("Kat aralığı; ikisi de 0 ise şart yok.")]
        public int minFloor;
        public int maxFloor;
        [UnityEngine.Tooltip("Sektördeki oda sayısı aralığı; ikisi de 0 ise şart yok.")]
        public int minSectorRooms;
        public int maxSectorRooms;
        [UnityEngine.Tooltip("-1 önemsiz, 0 hayır, 1 evet.")]
        public int areaChanges = -1;
        [UnityEngine.Tooltip("-1 önemsiz, 0 hayır, 1 evet.")]
        public int accessIncreases = -1;
        public string[] pathAny = new string[0];
        public int pathWindow;
        public string[] pathStreak = new string[0];
        public int streakLength;
        public int targetInPathWindow;

        public LoreRule ToRule()
        {
            var condition = new LoreCondition
            {
                Areas = areas ?? new string[0],
                ParentAreas = parentAreas ?? new string[0],
                Roles = roles ?? new string[0],
                SocketTypes = socketTypes ?? new string[0],
                ParentTags = parentTags ?? new string[0],
                AreaChanges = areaChanges < 0 ? (bool?)null : areaChanges > 0,
                AccessIncreases = accessIncreases < 0 ? (bool?)null : accessIncreases > 0,
                PathAny = pathAny ?? new string[0],
                PathWindow = pathWindow,
                PathStreak = pathStreak ?? new string[0],
                StreakLength = streakLength,
                TargetInPathWindow = targetInPathWindow,
            };
            if (minDepthMeters != 0 || maxDepthMeters != 0)
            {
                condition.MinDepthMeters = minDepthMeters;
                condition.MaxDepthMeters = maxDepthMeters;
            }

            if (minFloor != 0 || maxFloor != 0)
            {
                condition.MinFloor = minFloor;
                condition.MaxFloor = maxFloor;
            }

            if (minSectorRooms != 0 || maxSectorRooms != 0)
            {
                condition.MinSectorRooms = minSectorRooms;
                condition.MaxSectorRooms = maxSectorRooms;
            }

            return new LoreRule(id, condition, effect, targets, reason, factorPerMille, priority, string.IsNullOrEmpty(mark) ? null : mark);
        }

        public static LoreRuleData From(LoreRule rule)
        {
            LoreCondition c = rule.Condition;
            bool hasDepth = c.MinDepthMeters != int.MinValue || c.MaxDepthMeters != int.MaxValue;
            bool hasFloor = c.MinFloor != int.MinValue || c.MaxFloor != int.MaxValue;
            bool hasRooms = c.MinSectorRooms != int.MinValue || c.MaxSectorRooms != int.MaxValue;
            return new LoreRuleData
            {
                id = rule.Id, reason = rule.Reason, effect = rule.Effect, targets = rule.Targets, factorPerMille = rule.FactorPerMille,
                priority = rule.Priority, mark = rule.Mark, areas = c.Areas, parentAreas = c.ParentAreas, roles = c.Roles,
                socketTypes = c.SocketTypes, parentTags = c.ParentTags,
                minDepthMeters = hasDepth ? c.MinDepthMeters : 0, maxDepthMeters = hasDepth ? c.MaxDepthMeters : 0,
                minFloor = hasFloor ? c.MinFloor : 0, maxFloor = hasFloor ? c.MaxFloor : 0,
                minSectorRooms = hasRooms ? c.MinSectorRooms : 0, maxSectorRooms = hasRooms ? c.MaxSectorRooms : 0,
                areaChanges = c.AreaChanges.HasValue ? (c.AreaChanges.Value ? 1 : 0) : -1,
                accessIncreases = c.AccessIncreases.HasValue ? (c.AccessIncreases.Value ? 1 : 0) : -1,
                pathAny = c.PathAny, pathWindow = c.PathWindow, pathStreak = c.PathStreak, streakLength = c.StreakLength,
                targetInPathWindow = c.TargetInPathWindow,
            };
        }
    }
}
