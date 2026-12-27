using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Çevre kuralı (veri satırı): tür, sınırlar (oda sayısı ya da doluluk binde), etkiler (binde; 1000 = x1) ve
    /// gerekçe. Areas: kuralın baktığı alanlar (boş = hepsi). Kodda alan adıyla karar yoktur. Değişmez.
    /// </summary>
    public sealed class FacilityContextRule
    {
        private readonly string[] areas;

        public FacilityContextRule(string id, FacilityContextRuleKind kind, int min, int max, int factorPerMille, int otherFactorPerMille,
            IReadOnlyList<string> areas, string reason)
        {
            Id = id ?? string.Empty;
            Kind = kind;
            Min = min;
            Max = max;
            FactorPerMille = factorPerMille;
            OtherFactorPerMille = otherFactorPerMille;
            Reason = reason ?? string.Empty;
            this.areas = areas != null ? new List<string>(areas).ToArray() : new string[0];
        }

        public string Id { get; }
        public FacilityContextRuleKind Kind { get; }
        public int Min { get; }
        public int Max { get; }
        public int FactorPerMille { get; }
        public int OtherFactorPerMille { get; }
        public IReadOnlyList<string> Areas => areas;
        public string Reason { get; }

        public bool AppliesTo(string areaId) => areas.Length == 0 || System.Array.IndexOf(areas, areaId) >= 0;

        public bool InRange(int value) => value >= Min && value <= Max;

        public override string ToString() => $"{Id}: {Kind} [{Min}, {Max}] x{FactorPerMille / 1000.0:0.###} ({Reason})";
    }
}
