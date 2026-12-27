namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kuralların çıktısı: şablon kimliği, ağırlığı (negatif olmayan tamsayı) ve "önce bunu dene" sırası (0 = yok;
    /// büyük olan önce). Önce denenenler ağırlıklı çekilişe girmez.
    /// </summary>
    public readonly struct GrowthWeight
    {
        public string TemplateId { get; }
        public int Weight { get; }
        public int Preferred { get; }

        public GrowthWeight(string templateId, int weight, int preferred = 0)
        {
            TemplateId = templateId;
            Weight = weight;
            Preferred = preferred;
        }

        public override string ToString() => Preferred > 0 ? $"{TemplateId} x{Weight} (önce {Preferred})" : $"{TemplateId} x{Weight}";
    }
}
