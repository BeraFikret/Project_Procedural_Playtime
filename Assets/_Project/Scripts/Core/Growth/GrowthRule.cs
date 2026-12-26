namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kural tablosunun bir satırı: ebeveyn etiketi ve soket türü ("*" = hepsi), derinlik aralığı (metre, ikisi
    /// dahil) ve hedef. Hedef bir şablon kimliğidir ya da "tag:&lt;etiket&gt;" (o etiketli bütün şablonlar). Değişmez.
    /// </summary>
    public sealed class GrowthRule
    {
        public const string Any = "*";
        public const string TagPrefix = "tag:";

        public string ParentTag { get; }
        public string SocketType { get; }
        public int MinDepthMeters { get; }
        public int MaxDepthMeters { get; }
        public string Target { get; }
        public int Weight { get; }

        public GrowthRule(string parentTag, string socketType, string target, int weight, int minDepthMeters = 0,
            int maxDepthMeters = int.MaxValue)
        {
            ParentTag = parentTag ?? Any;
            SocketType = socketType ?? Any;
            Target = target ?? string.Empty;
            Weight = weight;
            MinDepthMeters = minDepthMeters;
            MaxDepthMeters = maxDepthMeters;
        }

        public bool Matches(in GrowthQuery query) =>
            (ParentTag == Any || ParentTag == query.ParentTag) && (SocketType == Any || SocketType == query.SocketType) &&
            query.DepthMeters >= MinDepthMeters && query.DepthMeters <= MaxDepthMeters;

        public override string ToString() => $"{ParentTag}/{SocketType} {MinDepthMeters}-{MaxDepthMeters} m → {Target} x{Weight}";
    }
}
