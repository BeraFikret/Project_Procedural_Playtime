namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Alan tablosunun satırı: temel yıpranma (0-100), kablo tavası ve boru şansı (yüzde).</summary>
    public sealed class KitAreaRule
    {
        public KitAreaRule(string areaId, int wear, int trayPercent, int pipePercent)
        {
            AreaId = areaId;
            Wear = wear;
            TrayPercent = trayPercent;
            PipePercent = pipePercent;
        }

        public string AreaId { get; }
        public int Wear { get; }
        public int TrayPercent { get; }
        public int PipePercent { get; }
    }
}
