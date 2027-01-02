using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Kopuğun çizim mesh'inde açtığı dikdörtgen delik (dünya, metre): Area'nın Axis yönünde kalınlığı yoktur (0: x, 1: y
    /// tavan, 2: z). Çarpışma, hacim ve kayıt değişmez; deliği krater parçası kenarına kadar kapatır.
    /// </summary>
    public readonly struct KitHole
    {
        public KitHole(Aabb area, int axis)
        {
            Area = area;
            Axis = axis;
        }

        public Aabb Area { get; }
        public int Axis { get; }

        public override string ToString() => $"delik {Area} eksen {Axis}";
    }
}
