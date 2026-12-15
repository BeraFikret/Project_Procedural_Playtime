using System;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// Yeniden kullanılan mesh verisi. Clear yalnızca sayaçları sıfırlar; diziler gerektikçe büyür ve
    /// elde tutulur, böylece ısınmadan sonra bellek ayrılmaz.
    /// </summary>
    public sealed class MeshBuffer
    {
        private const int InitialQuads = 256;
        private const int VerticesPerQuad = 4;
        private const int IndicesPerQuad = 6;

        private MeshVertex[] vertices = new MeshVertex[InitialQuads * VerticesPerQuad];
        private int[] indices = new int[InitialQuads * IndicesPerQuad];

        /// <summary>Yalnızca ilk VertexCount elemanı geçerlidir.</summary>
        public MeshVertex[] Vertices => vertices;

        /// <summary>Yalnızca ilk IndexCount elemanı geçerlidir.</summary>
        public int[] Indices => indices;

        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }

        internal void Clear()
        {
            VertexCount = 0;
            IndexCount = 0;
        }

        /// <summary>
        /// origin'den sideU ve sideV boyunca uzanan dörtgeni ekler. Görünen yüz normal yönündedir;
        /// üçgenlerin dönüş yönü buna göre seçilir (Unity'de ön yüz saat yönündedir).
        /// </summary>
        internal void AddQuad(
            Vec3 origin, Vec3 sideU, Vec3 sideV, Vec3 normal, double u0, double v0, double u1, double v1)
        {
            if (VertexCount + VerticesPerQuad > vertices.Length) Array.Resize(ref vertices, vertices.Length * 2);
            if (IndexCount + IndicesPerQuad > indices.Length) Array.Resize(ref indices, indices.Length * 2);

            int first = VertexCount;
            AddVertex(origin, normal, u0, v0);
            AddVertex(origin + sideV, normal, u0, v1);
            AddVertex(origin + sideU + sideV, normal, u1, v1);
            AddVertex(origin + sideU, normal, u1, v0);

            // sideV x sideU, (0, 1, 2) üçgeninin Unity'ye göre baktığı yöndür.
            double facing =
                (sideV.Y * sideU.Z - sideV.Z * sideU.Y) * normal.X +
                (sideV.Z * sideU.X - sideV.X * sideU.Z) * normal.Y +
                (sideV.X * sideU.Y - sideV.Y * sideU.X) * normal.Z;
            int second = facing > 0.0 ? 1 : 3;
            int fourth = facing > 0.0 ? 3 : 1;

            AddTriangle(first, first + second, first + 2);
            AddTriangle(first, first + 2, first + fourth);
        }

        private void AddVertex(Vec3 position, Vec3 normal, double u, double v)
        {
            vertices[VertexCount++] = new MeshVertex(
                (float)position.X, (float)position.Y, (float)position.Z,
                (float)normal.X, (float)normal.Y, (float)normal.Z,
                (float)u, (float)v);
        }

        private void AddTriangle(int a, int b, int c)
        {
            indices[IndexCount++] = a;
            indices[IndexCount++] = b;
            indices[IndexCount++] = c;
        }
    }
}
