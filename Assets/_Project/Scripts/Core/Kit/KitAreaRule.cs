namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Alan tablosunun satırı: temel yıpranma (0-100), kablo tavası ve boru şansı (yüzde), ışık.</summary>
    public sealed class KitAreaRule
    {
        public KitAreaRule(string areaId, int wear, int trayPercent, int pipePercent, KitLighting lighting)
        {
            AreaId = areaId;
            Wear = wear;
            TrayPercent = trayPercent;
            PipePercent = pipePercent;
            Lighting = lighting;
        }

        public string AreaId { get; }
        public int Wear { get; }
        public int TrayPercent { get; }
        public int PipePercent { get; }
        public KitLighting Lighting { get; }
    }
}
