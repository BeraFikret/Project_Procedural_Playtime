using System;

namespace ProjectProceduralPlaytime.Core.Lore
{
    /// <summary>
    /// Kural = veri satırı: kimlik, şartlar, etki, hedefler (şablon kimliği, "tag:etiket" ya da "*"), çarpan (binde;
    /// 3000 = x3, 100 = x0.1), öncelik ve tek cümle Türkçe gerekçe. Kodda departman ya da oda adıyla karar yoktur;
    /// her şey bu satırlardadır. Değişmez.
    /// </summary>
    public sealed class LoreRule
    {
        public const int PerMille = 1000;

        public string Id { get; }
        public LoreCondition Condition { get; }
        public LoreEffect Effect { get; }
        public string[] Targets { get; }
        public int FactorPerMille { get; }
        public int Priority { get; }

        /// <summary>Note etkisinde açıklamaya düşen işaret (ör. "kontrollü").</summary>
        public string Mark { get; }

        public string Reason { get; }

        public LoreRule(string id, LoreCondition condition, LoreEffect effect, string[] targets, string reason, int factorPerMille = PerMille,
            int priority = 0, string mark = null)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Kuralın kimliği boş.", nameof(id));
            if (factorPerMille < 0) throw new ArgumentException($"{id}: çarpan negatif olamaz.");
            if (effect != LoreEffect.Note && (targets == null || targets.Length == 0)) throw new ArgumentException($"{id}: kuralın hedefi yok.");

            Id = id;
            Condition = condition ?? LoreCondition.Always;
            Effect = effect;
            Targets = targets ?? new string[0];
            Reason = reason ?? string.Empty;
            FactorPerMille = factorPerMille;
            Priority = priority;
            Mark = mark;
        }

        public override string ToString() => $"{Id}: {Reason}";
    }
}
