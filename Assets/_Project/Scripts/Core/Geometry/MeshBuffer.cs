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

        /// <summary>
        /// Dışbükey, düzlemsel çokgeni yelpaze (fan) biçiminde üçgenler. Konumlar origin'e göre yazılır.
        /// UV dünya metresidir: yatay yüzde (x, z), dik yüzde (yüz boyunca uzaklık, y).
        /// </summary>
        internal void AddPolygon(Vec3[] points, int count, Vec3 normal, Vec3 origin)
        {
            while (VertexCount + count > vertices.Length) Array.Resize(ref vertices, vertices.Length * 2);
            while (IndexCount + (count - 2) * 3 > indices.Length) Array.Resize(ref indices, indices.Length * 2);

            bool horizontal = Math.Abs(normal.Y) > 0.5;
            int first = VertexCount;
            Vec3 area = default;
            for (int i = 0; i < count; i++)
            {
                Vec3 p = points[i];
                double u = horizontal ? p.X : p.Z * normal.X - p.X * normal.Z;
                AddVertex(p - origin, normal, u, horizontal ? p.Z : p.Y);
                if (i >= 2) area += Vec3.Cross(points[i - 1] - points[0], p - points[0]);
            }

            // Unity'de ön yüz saat yönündedir; sol el düzeninde bu, çapraz çarpımın normal yönünde olmasıdır.
            bool facing = Vec3.Dot(area, normal) > 0.0;
            for (int i = 2; i < count; i++)
            {
                if (facing) AddTriangle(first, first + i - 1, first + i);
                else AddTriangle(first, first + i, first + i - 1);
            }
        }

        /// <summary>
        /// Eksenin (center, axis) çevresindeki yay yüzü: normaller eksenden hesaplanır (yumuşak). normal: yüzün düz normali
        /// (yönü belirler). UV: eksen boyunca ve yay boyunca metre.
        /// </summary>
        internal void AddSmoothPolygon(Vec3[] points, int count, Vec3 normal, Vec3 origin, Vec3 center, Vec3 axis)
        {
            int first = VertexCount;
            AddPolygon(points, count, normal, origin);
            bool vertical = Math.Abs(axis.Y) > 0.5;

            // Yayın düzlemi: dikey eksende (x, z), yatay eksende (yan, y). Açı, yüzün ortasına göre ölçülür (±π atlaması olmasın).
            double flat = vertical ? Math.Atan2(normal.Z, normal.X) : Math.Atan2(normal.Y, normal.X * axis.Z - normal.Z * axis.X);
            for (int i = 0; i < count; i++)
            {
                Vec3 d = points[i] - center;
                d -= axis * Vec3.Dot(d, axis);
                double radius = Math.Sqrt(Vec3.Dot(d, d));
                Vec3 n = d * ((Vec3.Dot(d, normal) >= 0.0 ? 1.0 : -1.0) / radius);
                double angle = vertical ? Math.Atan2(n.Z, n.X) : Math.Atan2(n.Y, n.X * axis.Z - n.Z * axis.X);
                while (angle - flat > Math.PI) angle -= 2.0 * Math.PI;
                while (angle - flat < -Math.PI) angle += 2.0 * Math.PI;
                double arc = angle * radius;
                MeshVertex v = vertices[first + i];
                vertices[first + i] = new MeshVertex(v.X, v.Y, v.Z, (float)n.X, (float)n.Y, (float)n.Z,
                    (float)(vertical ? arc : Vec3.Dot(points[i], axis)), (float)(vertical ? points[i].Y : arc));
            }
        }

        /// <summary>source'un bütün köşelerini sona ekler; eklenenlerin ilk sırasını döndürür.</summary>
        internal int AppendVertices(MeshBuffer source)
        {
            while (VertexCount + source.VertexCount > vertices.Length) Array.Resize(ref vertices, vertices.Length * 2);
            Array.Copy(source.vertices, 0, vertices, VertexCount, source.VertexCount);
            int first = VertexCount;
            VertexCount += source.VertexCount;
            return first;
        }

        /// <summary>source'un [start, start + count) indekslerini, köşe sırası first kadar kaydırarak ekler.</summary>
        internal void AppendIndices(MeshBuffer source, int start, int count, int first)
        {
            while (IndexCount + count > indices.Length) Array.Resize(ref indices, indices.Length * 2);
            for (int i = 0; i < count; i++) indices[IndexCount + i] = source.indices[start + i] + first;
            IndexCount += count;
        }

        /// <summary>İndekslerin [start, start + count) aralığını verilen listeyle değiştirir; sonrası kayar.</summary>
        internal void ReplaceIndices(int start, int count, System.Collections.Generic.List<int> with)
        {
            int tail = IndexCount - start - count, total = start + with.Count + tail;
            while (total > indices.Length) Array.Resize(ref indices, indices.Length * 2);
            Array.Copy(indices, start + count, indices, start + with.Count, tail);
            with.CopyTo(indices, start);
            IndexCount = total;
        }

        internal int AddVertex(in MeshVertex vertex)
        {
            if (VertexCount == vertices.Length) Array.Resize(ref vertices, vertices.Length * 2);
            vertices[VertexCount] = vertex;
            return VertexCount++;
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
