namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Alanın ışığı: lambanın rengi ve şiddeti, ortam ışığı, sönük ve titreyen lamba yüzdesi.</summary>
    public readonly struct KitLighting
    {
        public KitLighting(int kelvin, float intensity, float ambient, int darkPercent, int flickerPercent)
        {
            Kelvin = kelvin;
            Intensity = intensity;
            Ambient = ambient;
            DarkPercent = darkPercent;
            FlickerPercent = flickerPercent;
        }

        public int Kelvin { get; }
        public float Intensity { get; }
        public float Ambient { get; }
        public int DarkPercent { get; }
        public int FlickerPercent { get; }
    }
}
