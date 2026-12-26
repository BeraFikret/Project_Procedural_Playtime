namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Kuralların çıktısı: şablon kimliği ve ağırlığı (pozitif tamsayı).</summary>
    public readonly struct GrowthWeight
    {
        public string TemplateId { get; }
        public int Weight { get; }

        public GrowthWeight(string templateId, int weight)
        {
            TemplateId = templateId;
            Weight = weight;
        }

        public override string ToString() => $"{TemplateId} x{Weight}";
    }
}
