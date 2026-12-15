using System.Runtime.InteropServices;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// Ekran kartına olduğu gibi kopyalanan köşe: konum, normal, UV (8 float).
    /// Alanların sırası World'deki vertex düzeniyle aynı olmalıdır.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct MeshVertex
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float NormalX;
        public readonly float NormalY;
        public readonly float NormalZ;
        public readonly float U;
        public readonly float V;

        public MeshVertex(float x, float y, float z, float normalX, float normalY, float normalZ, float u, float v)
        {
            X = x;
            Y = y;
            Z = z;
            NormalX = normalX;
            NormalY = normalY;
            NormalZ = normalZ;
            U = u;
            V = v;
        }
    }
}
