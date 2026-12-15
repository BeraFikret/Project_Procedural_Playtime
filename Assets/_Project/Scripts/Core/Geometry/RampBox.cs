namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// Rampanın eğik çarpışma kutusu. Döndürülmeden önce uzunluğu Z, genişliği X eksenindedir;
    /// önce PitchDegrees (X ekseni), sonra YawDegrees (Y ekseni) kadar döndürülür.
    /// </summary>
    public readonly struct RampBox
    {
        public Vec3 Center { get; }

        /// <summary>X = genişlik, Y = kalınlık, Z = eğim boyunca uzunluk.</summary>
        public Vec3 Size { get; }

        /// <summary>Eğim açısı; pozitif değer ileri ucu aşağı indirir.</summary>
        public double PitchDegrees { get; }

        /// <summary>İniş yönü: kuzey 0, doğu 90, güney 180, batı 270.</summary>
        public double YawDegrees { get; }

        public RampBox(Vec3 center, Vec3 size, double pitchDegrees, double yawDegrees)
        {
            Center = center;
            Size = size;
            PitchDegrees = pitchDegrees;
            YawDegrees = yawDegrees;
        }
    }
}
