using System;
using ProjectProceduralPlaytime.Core.Lore;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te bir kural satırı (Inspector). Boş liste ve 0 "hepsi / şart yok" demektir. Core karşılığı LoreRule
    /// ve LoreCondition.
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

        public string[] layers = new string[0];
        public string[] groups = new string[0];
        public string[] departments = new string[0];
        public string[] socketTypes = new string[0];
        public string[] parentTags = new string[0];
        public string[] parentDepartments = new string[0];
        [UnityEngine.Tooltip("Derinlik aralığı (metre); ikisi de 0 ise şart yok.")]
        public int minDepthMeters;
        public int maxDepthMeters;
        [UnityEngine.Tooltip("-1 önemsiz, 0 hayır, 1 evet.")]
        public int groupChanges = -1;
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
                Layers = layers ?? new string[0],
                Groups = groups ?? new string[0],
                Departments = departments ?? new string[0],
                SocketTypes = socketTypes ?? new string[0],
                ParentTags = parentTags ?? new string[0],
                ParentDepartments = parentDepartments ?? new string[0],
                GroupChanges = groupChanges < 0 ? (bool?)null : groupChanges > 0,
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

            return new LoreRule(id, condition, effect, targets, reason, factorPerMille, priority, string.IsNullOrEmpty(mark) ? null : mark);
        }

        public static LoreRuleData From(LoreRule rule)
        {
            LoreCondition c = rule.Condition;
            bool hasDepth = c.MinDepthMeters != int.MinValue || c.MaxDepthMeters != int.MaxValue;
            return new LoreRuleData
            {
                id = rule.Id, reason = rule.Reason, effect = rule.Effect, targets = rule.Targets, factorPerMille = rule.FactorPerMille,
                priority = rule.Priority, mark = rule.Mark, layers = c.Layers, groups = c.Groups, departments = c.Departments,
                socketTypes = c.SocketTypes, parentTags = c.ParentTags, parentDepartments = c.ParentDepartments,
                minDepthMeters = hasDepth ? c.MinDepthMeters : 0, maxDepthMeters = hasDepth ? c.MaxDepthMeters : 0,
                groupChanges = c.GroupChanges.HasValue ? (c.GroupChanges.Value ? 1 : 0) : -1,
                accessIncreases = c.AccessIncreases.HasValue ? (c.AccessIncreases.Value ? 1 : 0) : -1,
                pathAny = c.PathAny, pathWindow = c.PathWindow, pathStreak = c.PathStreak, streakLength = c.StreakLength,
                targetInPathWindow = c.TargetInPathWindow,
            };
        }
    }
}
