using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Mesh'teki bir dörtgenin dünya uzayındaki sınırları, normali ve UV sınırları.</summary>
    internal sealed class Quad
    {
        public double MinX { get; private set; } = double.MaxValue;
        public double MinY { get; private set; } = double.MaxValue;
        public double MinZ { get; private set; } = double.MaxValue;
        public double MaxX { get; private set; } = double.MinValue;
        public double MaxY { get; private set; } = double.MinValue;
        public double MaxZ { get; private set; } = double.MinValue;
        public double MinU { get; private set; } = double.MaxValue;
        public double MinV { get; private set; } = double.MaxValue;
        public double NormalX { get; }
        public double NormalY { get; }
        public double NormalZ { get; }

        /// <summary>Dörtgenin gerçek alanı (metrekare).</summary>
        public double Area { get; }

        /// <summary>UV uzayındaki alanı.</summary>
        public double UvArea { get; }

        /// <summary>Eğik mi (rampa yüzeyi)?</summary>
        public bool IsSloped => Math.Abs(NormalY) > 0.01 && Math.Abs(NormalY) < 0.99;

        public Quad(MeshVertex[] vertices, int first, double offsetX, double offsetY, double offsetZ)
        {
            NormalX = vertices[first].NormalX;
            NormalY = vertices[first].NormalY;
            NormalZ = vertices[first].NormalZ;

            double maxU = double.MinValue;
            double maxV = double.MinValue;
            for (int i = first; i < first + 4; i++)
            {
                MeshVertex v = vertices[i];
                MinX = Math.Min(MinX, v.X + offsetX);
                MinY = Math.Min(MinY, v.Y + offsetY);
                MinZ = Math.Min(MinZ, v.Z + offsetZ);
                MaxX = Math.Max(MaxX, v.X + offsetX);
                MaxY = Math.Max(MaxY, v.Y + offsetY);
                MaxZ = Math.Max(MaxZ, v.Z + offsetZ);
                MinU = Math.Min(MinU, v.U);
                MinV = Math.Min(MinV, v.V);
                maxU = Math.Max(maxU, v.U);
                maxV = Math.Max(maxV, v.V);
            }

            UvArea = (maxU - MinU) * (maxV - MinV);
            Area = Distance(vertices[first], vertices[first + 1]) * Distance(vertices[first], vertices[first + 3]);
        }

        public override string ToString() =>
            $"x[{MinX:F2} {MaxX:F2}] y[{MinY:F2} {MaxY:F2}] z[{MinZ:F2} {MaxZ:F2}] n({NormalX:F0} {NormalY:F0} {NormalZ:F0})";

        private static double Distance(MeshVertex a, MeshVertex b)
        {
            double dx = a.X - b.X;
            double dy = a.Y - b.Y;
            double dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
