using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>LoreAsset'te bir çevre kuralı satırı (Inspector). Core karşılığı FacilityContextRule.</summary>
    [Serializable]
    public sealed class ContextRuleData
    {
        public string id;
        public FacilityContextRuleKind kind;
        [UnityEngine.Tooltip("Alt sınır (oda sayısı ya da doluluk binde).")]
        public int min;
        [UnityEngine.Tooltip("Üst sınır; -1 = sınır yok.")]
        public int max = -1;
        [UnityEngine.Tooltip("Etki (binde; 1000 = x1). Çıkmazda olasılık (binde), tıkanmamada bağlantı kapısı x1000.")]
        public int factorPerMille = 1000;
        [UnityEngine.Tooltip("Kendi alanı kuralında başka alana geçişin etkisi (binde).")]
        public int otherFactorPerMille = 1000;
        [UnityEngine.Tooltip("Kuralın baktığı alanlar; boşsa hepsi.")]
        public string[] areas = new string[0];
        public string reason;

        public FacilityContextRule ToRule() =>
            new FacilityContextRule(id, kind, min, max >= 0 ? max : int.MaxValue, factorPerMille, otherFactorPerMille,
                new List<string>(areas ?? new string[0]), reason);

        public static ContextRuleData From(FacilityContextRule r) => new ContextRuleData
        {
            id = r.Id, kind = r.Kind, min = r.Min, max = r.Max == int.MaxValue ? -1 : r.Max, factorPerMille = r.FactorPerMille,
            otherFactorPerMille = r.OtherFactorPerMille, areas = new List<string>(r.Areas).ToArray(), reason = r.Reason,
        };
    }
}
